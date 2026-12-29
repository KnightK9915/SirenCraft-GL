using System.Diagnostics;
using SirenCraft.Memory;
using SirenCraft.Signatures;

// 从客户端生成定位线索，并用旧版本客户端检验它们能活过多少次更新。
//   dotnet signatures.dll make <结构库目录> <客户端> <输出.tsv> [旧客户端…]
//   dotnet signatures.dll look <data 目录> [秒数] [局数]   只读运行中的游戏，核对读数；看完这么多局就结束，默认一局
//   dotnet signatures.dll test <data 目录> <客户端>   不开游戏的测试
//   dotnet signatures.dll hand <小模块.dll> <假游戏.exe>   执行技能的测试，对着假游戏
//   dotnet signatures.dll check <线索.tsv> <客户端…>
//   dotnet signatures.dll rehearse <结构库目录> <最新客户端> <旧客户端> [更旧的…]   用旧版生成，到最新版上找
Console.OutputEncoding = System.Text.Encoding.UTF8;
const int Keep = 10, Tried = 60;
return args switch
{
    ["make", var structs, var client, var output, .. var older] => Make(structs, client, output, older),
    ["check", var clues, .. var clients] => Check(Clue.Load(clues), clients),
    ["rehearse", var structs, var client, .. var older] => Rehearse(structs, client, older),
    ["look", var data, .. var rest] => Look(data, rest.Length > 0 ? int.Parse(rest[0]) : 0, rest.Length > 1 ? int.Parse(rest[1]) : 1),
    ["test", var data, var client] => Tests.Run(data, client),
    ["hand", var module, var fake] => HandTests.Run(module, fake),
    _ => Usage(),
};

static int Usage() { Console.WriteLine("make | check | rehearse | look | test | hand，参数见 Program.cs 开头"); return 1; }
static string Short(string path) => Path.GetFileNameWithoutExtension(path) is "ffxiv_dx11" ? new DirectoryInfo(Path.GetDirectoryName(Path.GetFullPath(path))!).Name is "game" ? "当前" : new DirectoryInfo(Path.GetDirectoryName(Path.GetFullPath(path))!).Name : Path.GetFileNameWithoutExtension(path).Replace("ffxiv_dx11_", "");

static ClientImage? Open(string path)
{
    try { return new(path); } catch (Exception e) when (e is InvalidDataException or BadImageFormatException) { Console.WriteLine($"{Short(path)}：{e.Message}"); return null; }
}

// 结构库里的已知答案
static Dictionary<string, (ClueKind Kind, int Value, string Type)> Truth(Structs s, ClientImage image)
{
    const string Ui = "Client.Game.UI.", Game = "Client.Game.", Gui = "Component.GUI.", Chara = "Client.Game.Character.";
    var t = new Dictionary<string, (ClueKind, int, string)>();
    void Address(string name, string type, string method = "Instance") => t[name] = (ClueKind.Address, s.Instance(image, type, method), type);
    void Field(string name, string type, string field) => t[name] = (ClueKind.Offset, s.Offset(type, field), type);
    Address("AtkStage", Gui + "AtkStage");
    Address("RecipeNote", Ui + "RecipeNote");
    Address("PlayerState", Ui + "PlayerState");
    Address("InventoryManager", Game + "InventoryManager");
    Address("Conditions", Game + "Conditions");
    Address("QuestManager", Game + "QuestManager");
    Address("EventFramework", Game + "Event.EventFramework");
    Address("WKSManager", Game + "WKS.WKSManager");
    Address("LocalPlayer", Game + "Control.Control", "GetLocalPlayer");
    // 执行技能要调用的函数
    Address("ActionManager", Game + "ActionManager");
    foreach (var f in new[] { "UseAction", "GetActionStatus" }) t[f] = (ClueKind.Address, s.Function(image, Game + "ActionManager", f), Game + "ActionManager");
    Field("AtkUnitManager.AllLoadedUnits", Gui + "AtkUnitManager", "AllLoadedUnitsList");
    Field("AtkUnitBase.AtkValues", Gui + "AtkUnitBase", "AtkValues");
    Field("AtkUnitBase.X", Gui + "AtkUnitBase", "X");
    Field("AtkUnitBase.Scale", Gui + "AtkUnitBase", "Scale");
    Field("RecipeNote.ActiveCraftRecipeId", Ui + "RecipeNote", "ActiveCraftRecipeId");
    Field("InventoryManager.Inventories", Game + "InventoryManager", "Inventories");
    Field("PlayerState.ClassJob", Ui + "PlayerState", "CurrentClassJobId");
    Field("PlayerState.Level", Ui + "PlayerState", "CurrentLevel");
    Field("PlayerState.Attributes", Ui + "PlayerState", "_attributes");
    Field("QuestManager.Completed", Game + "QuestManager", "_completedQuests");
    Field("WKSManager.Mission", Game + "WKS.WKSManager", "CurrentMissionUnitRowId");
    Field("WKSManager.Score", Game + "WKS.WKSManager", "CurrentScore");
    Field("Character.CraftingPoints", Chara + "Character", "CraftingPoints");
    Field("BattleChara.StatusManager", Chara + "BattleChara", "StatusManager");
    var (one, listed) = new Miner(image).MissionActions(s.Function(image, Game + "DutyActionManager", "GetInstanceIfReady"));
    foreach (var (name, value) in new[] { ("EventFramework.Director", one.At), ("Director.MissionActions", one.Data), ("EventFramework.DirectorList", listed.At), ("ListedDirector.MissionActions", listed.Data) }) t[name] = (ClueKind.Offset, value, Game + "DutyActionManager");
    return t;
}

// 指针类型相同或继承自它的，成员函数都算
static IEnumerable<int> Members(Structs s, ClientImage image, string type)
{
    string[] kin = type switch
    {
        "Component.GUI.AtkUnitManager" => [type, "Client.UI.RaptureAtkUnitManager"],
        "Client.Game.Character.BattleChara" or "Client.Game.Character.Character" => ["Client.Game.Character.BattleChara", "Client.Game.Character.Character"],
        _ => [type],
    };
    return kin.SelectMany(k => s.Members(image, k).Concat(s.Virtuals(image, k)));
}

// 每个目标的候选线索，每个函数只取一条，免得一处改动废掉好几条
static List<Clue> Candidates(Miner miner, Dictionary<string, (ClueKind Kind, int Value, string Type)> truth, Func<string, IEnumerable<int>> members)
{
    var addresses = truth.Where(t => t.Value.Kind == ClueKind.Address).ToDictionary(t => t.Key, t => t.Value.Value);
    // 直接引用“实例 + 字段”的地址
    var direct = truth.Where(t => t.Value.Kind == ClueKind.Offset && addresses.ContainsKey(t.Key[..t.Key.IndexOf('.')])).ToDictionary(t => t.Key, t => addresses[t.Key[..t.Key.IndexOf('.')]] + t.Value.Value);
    var (uses, callees) = miner.Addresses(addresses.Values.Concat(direct.Values).ToHashSet());
    var wanted = new List<(string Target, ClueKind Kind, int Function, int Ip)>();
    foreach (var (name, value) in addresses) wanted.AddRange(Pick(uses[value]).Select(u => (name, ClueKind.Address, u.Function, u.Ip)));
    foreach (var (name, value) in direct) wanted.AddRange(Pick(uses[value]).Select(u => (name, ClueKind.Direct, u.Function, u.Ip)));
    foreach (var g in truth.Where(t => t.Value.Kind == ClueKind.Offset).GroupBy(t => t.Value.Type))
    {
        var own = members(g.Key).ToHashSet();
        foreach (var (name, value) in addresses) if (truth[name].Type == g.Key) own.UnionWith(callees[value]);
        // 自己的角色是从全局变量里取出来的指针
        var pointer = g.Key.StartsWith("Client.Game.Character.") ? addresses.GetValueOrDefault("LocalPlayer") : 0;
        var fields = miner.Fields(own, pointer == 0 ? [] : uses[pointer].Select(u => u.Function), pointer, g.Select(t => t.Value.Value).ToHashSet());
        foreach (var t in g) wanted.AddRange(Pick(fields[t.Value.Value]).Select(u => (t.Key, ClueKind.Offset, u.Function, u.Ip)));
    }
    return [.. wanted.AsParallel().AsOrdered().WithDegreeOfParallelism(8).Select(w => miner.Make(w.Target, w.Kind, w.Function, w.Ip)).OfType<Clue>()];
}

static IEnumerable<(int Function, int Ip)> Pick(List<(int Function, int Ip)> uses)
{
    var one = uses.GroupBy(u => u.Function).Select(g => g.MinBy(u => u.Ip)).OrderBy(u => u.Function).ToArray();
    // 太多就均匀抽一些
    return one.Length <= Tried ? one : Enumerable.Range(0, Tried).Select(i => one[i * one.Length / Tried]);
}

// 每条线索在几个旧版本里仍能唯一命中，并且和大多数一致
static List<Clue> Best(List<Clue> all, IReadOnlyList<ClientImage> older)
{
    var lived = new int[all.Count];
    foreach (var image in older)
    {
        var got = all.AsParallel().AsOrdered().WithDegreeOfParallelism(8).Select(c => Locator.Exact(image, c)).ToArray();
        // 直接引用的先换算成偏移，才能和别的线索比
        var home = Enumerable.Range(0, all.Count).Where(i => all[i].Kind == ClueKind.Address && got[i] != null).GroupBy(i => all[i].Target).ToDictionary(g => g.Key, g => g.GroupBy(i => got[i]!.Value).MaxBy(v => v.Count())!.Key);
        for (var i = 0; i < got.Length; i++) if (all[i].Kind == ClueKind.Direct) got[i] = got[i] != null && home.TryGetValue(all[i].Target[..all[i].Target.IndexOf('.')], out var h) ? got[i] - h : null;
        foreach (var g in Enumerable.Range(0, all.Count).Where(i => got[i] != null).GroupBy(i => all[i].Target))
        {
            var top = g.GroupBy(i => got[i]!.Value).MaxBy(v => v.Count())!;
            if (top.Count() < 2) continue;
            foreach (var i in top) lived[i]++;
        }
    }
    return [.. Enumerable.Range(0, all.Count).GroupBy(i => all[i].Target).SelectMany(g => g.OrderByDescending(i => lived[i]).ThenBy(i => all[i].ExactLength).Take(Keep)).Select(i => all[i])];
}

static int Make(string structs, string client, string output, string[] older)
{
    using var s = new Structs(structs);
    var image = new ClientImage(client);
    var truth = Truth(s, image);
    var clock = Stopwatch.StartNew();
    var all = Candidates(new(image), truth, t => Members(s, image, t));
    Console.WriteLine($"候选 {all.Count} 条，{clock.Elapsed.TotalSeconds:0.0} 秒");
    var best = Best(all, [.. older.Select(Open).OfType<ClientImage>()]);
    var located = Locator.Run(image, best, 8);
    var wrong = 0;
    foreach (var (name, t) in truth)
    {
        var l = located.GetValueOrDefault(name);
        var ok = l is { Found: true } && l.Value == t.Value;
        // 偏移线索不够可以靠运行时验证，地址不行
        if (l is { Found: true } ? !ok : t.Kind == ClueKind.Address) wrong++;
        Console.WriteLine($"{(ok ? "对  " : l is { Found: true } ? "错  " : "不足")} {name,-32} 0x{t.Value:X}  线索 {l?.Clues ?? 0}  一致 {l?.Votes ?? 0}");
    }
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
    File.WriteAllText(output, string.Join('\n', best.Select(c => c.ToString()).Prepend(Clue.Header)) + "\n");
    // 上次确认的偏移：线索不够时先用着，读的时候再验证
    File.WriteAllText(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(output))!, "offsets.tsv"), "name\toffset\n" + string.Concat(truth.Where(t => t.Value.Kind == ClueKind.Offset).Select(t => $"{t.Key}\t{t.Value.Value:X}\n")));
    Console.WriteLine($"写入 {best.Count} 条到 {output}，{clock.Elapsed.TotalSeconds:0.0} 秒");
    return wrong;
}

static int Check(IReadOnlyList<Clue> clues, string[] clients)
{
    foreach (var path in clients)
    {
        if (Open(path) is not { } image) continue;
        var clock = Stopwatch.StartNew();
        var located = Locator.Run(image, clues, 8);
        Console.WriteLine($"{Short(path),-26} 找到 {located.Values.Count(l => l.Found)}/{located.Count}，{clock.ElapsedMilliseconds} ms；" + string.Join("，", located.Values.Where(l => !l.Found || l.Recovered > 0).Select(l => $"{l.Target} {(l.Found ? "找回" : "丢失")}{l.Votes}/{l.Voters}")));
    }
    return 0;
}

// 真实演习：只用旧版本能拿到的东西生成线索，再到最新版上找，和标准答案比
static int Rehearse(string structs, string client, string[] older)
{
    using var s = new Structs(structs);
    var latest = new ClientImage(client);
    var truth = Truth(s, latest);
    var forward = Candidates(new(latest), truth, t => Members(s, latest, t));
    var images = older.Select(o => (Path: o, Image: Open(o))).Where(o => o.Image != null).ToArray();
    var bad = 0;
    for (var i = 0; i < images.Length; i++)
    {
        var (path, old) = (images[i].Path, images[i].Image!);
        // 旧版本的答案由全部候选线索投票得出
        var there = Locator.Run(old, forward, 8).Where(l => l.Value is { Found: true, Votes: >= 3 }).ToDictionary(l => l.Key, l => (truth[l.Key].Kind, l.Value.Value, truth[l.Key].Type));
        var all = Candidates(new(old), there, t => Members(s, old, t));
        var best = Best(all, [.. images.Skip(i + 1).Take(4).Select(x => x.Image!)]);
        var exact = best.Count(c => Locator.Exact(latest, c) is { } v && v - (c.Kind == ClueKind.Direct ? truth[c.Target[..c.Target.IndexOf('.')]].Value : 0) == truth[c.Target].Value);
        var located = Locator.Run(latest, best, 8);
        var right = located.Values.Count(l => l.Found && l.Value == truth[l.Target].Value);
        var wrong = located.Values.Where(l => l.Found && l.Value != truth[l.Target].Value).ToArray();
        bad += wrong.Length;
        Console.WriteLine($"{Short(path),-12} → 当前：线索精确命中 {exact}/{best.Count}；目标找对 {right}/{located.Count}（其中靠上下文 {located.Values.Count(l => l.Found && l.Recovered > 0)}），认错 {wrong.Length}，没找到 {string.Join("、", located.Values.Where(l => !l.Found).Select(l => l.Target))}{(wrong.Length > 0 ? "；错：" + string.Join("、", wrong.Select(w => $"{w.Target} 0x{w.Value:X}≠0x{truth[w.Target].Value:X}")) : "")}{(there.Count < truth.Count ? $"；旧版本身缺 {string.Join("、", truth.Keys.Except(there.Keys))}" : "")}");
    }
    return bad;
}

// 只读运行中的游戏。不显示角色名
static int Look(string data, int seconds, int crafts)
{
    if (GameProcess.Running() is not [var id, ..]) { Console.WriteLine("游戏没有运行"); return 1; }
    using var game = new GameProcess(id);
    var clock = Stopwatch.StartNew();
    var layout = Layout.Find(new(game.Path), Path.Combine(data, "client"));
    Console.WriteLine($"定位 {layout.Located.Values.Count(l => l.Found)}/{layout.Located.Count}，{clock.ElapsedMilliseconds} ms；沿用旧偏移：{string.Join("、", layout.Assumed)}；缺：{string.Join("、", layout.Missing)}");
    if (layout.Missing.Count > 0) return 1;
    var tables = new SirenCraft.Core.GameData(data);
    var reader = new MemoryReader(game, layout, tables, MemoryReader.LoadQuests(Path.Combine(data, "manipulation_quests.tsv")));
    Console.WriteLine($"角色：{reader.Look()?.ToString() ?? "不是能工巧匠，或没登录"}");
    var last = "";
    var service = SirenCraft.Solver.SolveService.Load(data);
    var live = new SirenCraft.Solver.LiveCraft(service);
    var seen = 0;
    live.Ended += outcome =>
    {
        if (live.Steps.Count > 0) seen++;
        Console.WriteLine($"这一局：{outcome}，{live.Steps.Count} 步，从头看到 {live.FromStart}，认不出 {live.Unexplained} 步，配方数据对不上 {live.DataMismatch}；照建议按 {live.Steps.Count(s => s.Action == s.Suggested)} 步");
    };
    long reads = 0, ticks = 0;
    for (var end = Environment.TickCount64 + seconds * 1000; Environment.TickCount64 < end && seen < crafts; Thread.Sleep(15))
    {
        var t = Stopwatch.GetTimestamp();
        var s = reader.Read();
        ticks += Stopwatch.GetTimestamp() - t;
        reads++;
        live.Update(s);
        var line = s is { } x ? $"配方 {x.Who.Recipe} 上限 {x.Max} 忙 {x.Busy} 图纸 {x.Delineations} 任务技能剩 {x.MissionCharges?.ToString() ?? "—"} 任务 {x.Mission?.Id.ToString() ?? "—"} 得分 {x.Mission?.Score.ToString() ?? "—"} {SirenCraft.Solver.Labels.MissionOf(live.Plan, live.State)} 旁边 {reader.Beside}\n    {x.State}\n    建议 {live.Advice?.Name ?? "…"} {live.Notice}" : reader.Problem ?? "不在制作";
        if (line != last) Console.WriteLine($"{clock.Elapsed.TotalSeconds,7:0.00}  {line}");
        last = line;
    }
    if (reads > 0) Console.WriteLine($"读 {reads} 次，平均 {ticks * 1e3 / Stopwatch.Frequency / reads:0.000} ms；自动改正：{(reader.Corrected.Count == 0 ? "无" : string.Join("；", reader.Corrected))}");
    return 0;
}
