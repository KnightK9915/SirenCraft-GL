using System.Runtime.InteropServices;
using System.Text;
using SirenCraft.Core;
using SirenCraft.Memory;
using SirenCraft.Solver;

namespace SirenCraft.Signatures;

/// <summary>不开游戏的测试：把模拟的制作写进假内存，经读取和跟踪，和真实状态比；再试数据搬家、读到乱数据、特征码失效。</summary>
public static class Tests
{
    private const long Now0 = 1_000_000;
    private static int _bad;

    private static void Check(string name, bool ok, string more = "")
    {
        if (!ok) _bad++;
        Console.WriteLine($"{(ok ? "通过" : "失败")}  {name}{(more.Length > 0 ? "：" + more : "")}");
    }

    public static int Run(string data, string client)
    {
        var tables = new GameData(data);
        var service = SolveService.Load(data);
        var known = Layout.Known(Path.Combine(data, "client", "offsets.tsv"));
        var quests = MemoryReader.LoadQuests(Path.Combine(data, "manipulation_quests.tsv"));
        var image = new ClientImage(client);
        var clues = Clue.Load(Path.Combine(data, "client", "signatures.tsv"));

        Crafts(service, tables, known, quests);
        InARow(service, tables, known, quests);
        Moved(service, tables, known, quests);
        Garbage(tables, known, quests);
        Damaged(image, clues);
        Console.WriteLine(_bad == 0 ? "全部通过" : $"{_bad} 项失败");
        return _bad;
    }

    private static Layout Fresh(IReadOnlyDictionary<string, int> known)
    {
        var l = new Layout(new Dictionary<string, Located>(), known);
        foreach (var (k, v) in Fake.Globals) l[k] = v;
        return l;
    }

    private static readonly SolveRequest Hero = new() { Craftsmanship = 5853, Control = 5469, Cp = 664, Specialist = true };

    /// <summary>整局整局地打，每一步都要认对，建议也要和直接求解一致。</summary>
    private static void Crafts(SolveService service, GameData tables, IReadOnlyDictionary<string, int> known, int[] quests)
    {
        int games = 0, steps = 0, wrong = 0, unexplained = 0, different = 0;
        var all = new[] { 38253, 36227, 37985, 35781, 38246, 37742, 38199 }.Where(tables.Recipes.ContainsKey).SelectMany(id => Enumerable.Range(0, 12).Select(seed => (id, seed)));
        Parallel.ForEach(all, new ParallelOptions { MaxDegreeOfParallelism = 8 }, one =>
            {
                var (id, seed) = one;
                var recipe = tables.Recipes[id];
                var who = Hero with { Recipe = id };
                var spec = service.Prepare(who).Spec;
                var fake = new Fake(known) { Job = recipe.Job + 8, Recipe = id, Mission = recipe.MissionAction };
                var reader = new MemoryReader(fake, Fresh(known), tables, quests) { Specialist = SpecialistUse.Always };
                var live = new LiveCraft(service, background: false);
                var random = new Random(seed * 100 + id);
                // 一半的局里，每次读内存都有 1% 的机会失败
                if (seed % 2 == 1) fake.Unreliable = new(seed);
                var (st, time) = (Simulator.Initial(spec), Now0);
                void See(bool busy, int ms)
                {
                    fake.Show(st, spec, busy);
                    if (recipe.MissionAction != 0 && fake.Unreliable == null && reader.Read()?.MissionCharges != Math.Max(st.SteadyHandLeft, st.MaterialMiracleLeft)) Interlocked.Increment(ref wrong);
                    for (var t = 0; t < ms; t += 50) { time += 50; live.Update(reader.Read() is { } s ? s with { Time = time } : null); }
                }
                fake.Open = true;
                See(false, 1000);
                for (var n = 0; n < 200 && !Simulator.IsFinished(spec, st); n++)
                {
                    if (live.Advice is not { Ok: true } a) { Interlocked.Increment(ref wrong); break; }
                    var act = a.Action;
                    var expect = service.AdvisorFor(who, recipe, spec).Advise(live.Plan?.Own(live.State) ?? live.State, delineations: fake.Sheets).Action;
                    if (expect != act) Interlocked.Increment(ref different);
                    See(true, 200);
                    st = Simulator.Step(spec, st, act, random.NextDouble(), random.NextDouble(), out _);
                    if (act is CraftAction.CarefulObservation or CraftAction.HeartAndSoul or CraftAction.QuickInnovation) fake.Sheets--;
                    See(true, 300);
                    See(false, 1200);
                    Interlocked.Increment(ref steps);
                    if (CraftTracker.Visible(live.State) != CraftTracker.Visible(st)) Interlocked.Increment(ref wrong);
                }
                Interlocked.Add(ref unexplained, live.Unexplained);
                // 做完后界面关掉，“制作中”还亮着：不能当成读数有问题
                fake.CloseWindow();
                for (var i = 0; i < 300; i++) reader.Read();
                if (reader.Corrected.Count > 0 || reader.Problem != null) Interlocked.Increment(ref wrong);
                Interlocked.Increment(ref games);
            });
        Check("整局跟踪", wrong == 0 && unexplained == 0 && different == 0 && steps > 500, $"{games} 局 {steps} 步，认错 {wrong}，认不出 {unexplained}，建议不同 {different}");
    }

    /// <summary>蹲着连搓：两局之间“制作中”一直亮着，新一局的界面开在别的地方，旧界面那块内存还留着名字，数值清空或停在上一局。</summary>
    private static void InARow(SolveService service, GameData tables, IReadOnlyDictionary<string, int> known, int[] quests)
    {
        int missed = 0, wrong = 0, games = 0;
        foreach (var leftover in new[] { false, true })
            foreach (var (first, second) in new[] { (37730, 37730), (37742, 38253), (38253, 37742) })
            {
                Fake? fake = null;
                var reader = new MemoryReader(new Through(() => fake!), Fresh(known), tables, quests);
                var live = new LiveCraft(service, background: false);
                var time = Now0;
                void See(int ms) { for (var t = 0; t < ms; t += 50) { time += 50; live.Update(reader.Read() is { } s ? s with { Time = time } : null); } }
                for (var game = 0; game < 4; game++, games++)
                {
                    var id = game % 2 == 0 ? first : second;
                    var recipe = tables.Recipes[id];
                    var spec = service.Prepare(Hero with { Recipe = id }).Spec;
                    fake = new Fake(known) { Job = recipe.Job + 8, Recipe = id, Mission = recipe.MissionAction, Open = true, Slot = game % 2, Leftover = leftover, Quest = (recipe.Mission, recipe.Mission == 0 ? 0 : 700) };
                    var st = Simulator.Initial(spec);
                    fake.Show(st, spec, false);
                    See(1000);
                    if (reader.Read()?.Mission != (recipe.Mission == 0 ? null : new MissionProgress(recipe.Mission, 700)) || recipe.Mission != 0 && live.Plan?.Mission.Id != recipe.Mission) wrong++;
                    if (live.Recipe?.Id != id || !live.FromStart || live.Advice is not { Ok: true }) { missed++; continue; }
                    for (var n = 0; n < 5; n++)
                    {
                        st = Simulator.Step(spec, st, live.Advice!.Action, 0.1, 0.9, out _);
                        fake.Show(st, spec, false);
                        See(1200);
                        if (CraftTracker.Visible(live.State) != CraftTracker.Visible(st)) wrong++;
                    }
                    // 做完：界面从列表里拿掉，过几秒开下一局
                    fake.CloseWindow();
                    See(3000);
                }
                // 偶尔读不到时会先当作画面没变，过了那半秒就该认定界面关了
                Thread.Sleep(600);
                if (reader.Read() != null || reader.Problem != null) wrong++;
            }
        Check("蹲着连搓", missed == 0 && wrong == 0, $"{games} 局，没跟上 {missed}，认错 {wrong}");
    }

    /// <summary>读取器不变、游戏里的数据换了一份</summary>
    private sealed class Through(Func<Fake> now) : IMemory
    {
        public nint Base => now().Base;
        public bool Read(nint address, Span<byte> into) => now().Read(address, into);
    }

    /// <summary>游戏更新后数据挪了位置，而线索也没找到：要自己找回来，或者停用，不能读出错的。</summary>
    private static void Moved(SolveService service, GameData tables, IReadOnlyDictionary<string, int> known, int[] quests)
    {
        foreach (var (name, by) in new[] { ("PlayerState.Attributes", 0x18), ("PlayerState.Attributes", -0x10), ("Character.CraftingPoints", 0x10), ("BattleChara.StatusManager", 0x40), ("BattleChara.StatusManager", -0x120), ("AtkUnitBase.AtkValues", 0x10), ("AtkUnitManager.AllLoadedUnits", 0x40), ("RecipeNote.ActiveCraftRecipeId", 0x20) })
        {
            var real = known.ToDictionary();
            real[name] += by;
            var who = Hero with { Recipe = 38253 };
            var spec = service.Prepare(who).Spec;
            var fake = new Fake(real) { Job = tables.Recipes[38253].Job + 8, Recipe = 38253, Open = true };
            var st = Simulator.Initial(spec) with { InnerQuiet = 4, Innovation = 3, Progress = 1000, Quality = 2000, CP = 400, Step = 9 };
            fake.Show(st, spec, false);
            var reader = new MemoryReader(fake, Fresh(known), tables, quests);
            Sighting? s = null;
            for (var i = 0; i < 200 && s == null; i++) s = reader.Read();
            var right = s is { } x && x.State with { Condition = st.Condition } == CraftTrackerView(st) && x.Who.Recipe == 38253 && (x.Who.Craftsmanship, x.Who.Control, x.Who.Cp) == (5853, 5469, 664);
            Check($"{name} 挪了 {(by < 0 ? "-" : "+")}0x{Math.Abs(by):X}", right || s == null && reader.Problem != null, right ? "找回：" + string.Join("；", reader.Corrected) : s == null ? "停用：" + reader.Problem : $"读错 {s}");
        }
    }

    // 从画面上看得到的部分
    private static CraftState CraftTrackerView(CraftState s) => new() { Progress = s.Progress, Quality = s.Quality, Durability = s.Durability, Step = s.Step, Condition = s.Condition, CP = s.CP, InnerQuiet = s.InnerQuiet, Innovation = s.Innovation };

    /// <summary>乱数据：不能崩，也不能给出状态。</summary>
    private static void Garbage(GameData tables, IReadOnlyDictionary<string, int> known, int[] quests)
    {
        var (random, given) = (new Random(1), 0);
        for (var n = 0; n < 60; n++)
        {
            var fake = new Fake(known) { Job = 14, Recipe = 38253, Open = true };
            fake.Scramble(random);
            var reader = new MemoryReader(fake, Fresh(known), tables, quests);
            for (var i = 0; i < 70; i++) if (reader.Read() != null) given++;
            reader.Look();
        }
        Check("读到乱数据", given == 0, $"60 份，给出状态 {given} 次");
    }

    /// <summary>每条线索的精确部分都弄坏一处，只能靠上下文；再随机去掉一部分线索。</summary>
    private static void Damaged(ClientImage image, IReadOnlyList<Clue> clues)
    {
        var truth = Locator.Run(image, clues, 8).Where(l => l.Value.Found).ToDictionary(l => l.Key, l => l.Value.Value);
        foreach (var share in new[] { 0.5, 1.0 })
        {
            int found = 0, wrong = 0, total = 0;
            for (var round = 0; round < 6; round++)
            {
                var random = new Random(round);
                var broken = clues.Select(c =>
                {
                    if (random.NextDouble() >= share) return c;
                    var context = (short[])c.Context.Clone();
                    var fixedBytes = Enumerable.Range(c.ExactFrom, c.ExactLength).Where(i => context[i] >= 0).ToArray();
                    var i = fixedBytes[random.Next(fixedBytes.Length)];
                    context[i] = (short)(context[i] ^ (1 + random.Next(255)));
                    return c with { Context = context };
                }).ToArray();
                var got = Locator.Run(image, broken, 8);
                total += truth.Count;
                foreach (var (name, value) in truth)
                    if (got.GetValueOrDefault(name) is { Found: true } l) { if (l.Value == value) found++; else wrong++; }
            }
            Check($"弄坏 {share:P0} 的特征码", wrong == 0 && found >= total * 0.8, $"找回 {found}/{total}，认错 {wrong}");
        }
    }
}

/// <summary>按游戏的布局摆放数据的假内存。</summary>
internal sealed class Fake : IMemory
{
    private const int Heap = 0x100000, Player = Heap, Stage = Heap + 0x8000, Manager = Heap + 0x9000, Addon = Heap + 0x14000, Other = Heap + 0x15000, Values = Heap + 0x16000, Root = Heap + 0x17000, Boxes = Heap + 0x18000, Worn = Heap + 0x1A000, Bag = Heap + 0x1C000, Events = Heap + 0x1D000, List = Heap + 0x1E000, Director = Heap + 0x1F000, Addon2 = Heap + 0x20000, Values2 = Heap + 0x21000;
    public static readonly Dictionary<string, int> Globals = new() { ["AtkStage"] = 0x1000, ["LocalPlayer"] = 0x1010, ["Conditions"] = 0x1100, ["PlayerState"] = 0x2000, ["RecipeNote"] = 0x4000, ["InventoryManager"] = 0x6000, ["QuestManager"] = 0xA000, ["EventFramework"] = 0x1020, ["WKSManager"] = 0x1030 };
    private const int Cosmos = 0x130000;
    private readonly byte[] _all = new byte[0x140000];
    private readonly IReadOnlyDictionary<string, int> _at;

    public nint Base => unchecked((nint)0x140000000);
    public int Job { get; init; }
    public int Recipe { get; init; }
    public int Mission { get; init; }
    public bool Open { get; set; }
    /// <summary>正在做的宇宙探索任务编号和评价分</summary>
    public (int Id, int Score) Quest { get; set; }
    public int Sheets { get; set; } = 20;
    public Random? Unreliable { get; set; }
    /// <summary>制作界面开在哪一处；另一处是上一局留下的</summary>
    public int Slot { get; init; }
    /// <summary>上一局的数值还留着，没有清空</summary>
    public bool Leftover { get; init; }
    private int _list;

    /// <summary>制作界面关掉，数值清空，其余不变</summary>
    public void CloseWindow()
    {
        _all.AsSpan(Slot == 0 ? Values : Values2, 0x400).Clear();
        Put(_list + 0x808, (ushort)1);
    }

    public Fake(IReadOnlyDictionary<string, int> offsets) => _at = offsets;

    public bool Read(nint address, Span<byte> into)
    {
        var at = address - Base;
        if (Unreliable?.Next(100) == 0) return false;
        if (at < 0 || at + into.Length > _all.Length) return false;
        _all.AsSpan((int)at, into.Length).CopyTo(into);
        return true;
    }

    private void Put<T>(int at, T value) where T : unmanaged => MemoryMarshal.Write(_all.AsSpan(at), value);
    private void Link(int at, int to) => Put(at, Base + to);

    public void Show(in CraftState st, CraftSpec spec, bool busy)
    {
        _all.AsSpan().Clear();
        Put(Globals["Conditions"] + 5, (byte)(Open ? 1 : 0));
        Put(Globals["Conditions"] + 40, (byte)(busy ? 1 : 0));
        Link(Globals["LocalPlayer"], Player);
        Link(Globals["AtkStage"], Stage);
        Link(Stage + 0x20, Manager);

        var p = Globals["PlayerState"];
        Put(p, (byte)1);
        Put(p + _at["PlayerState.ClassJob"], (byte)Job);
        Put(p + _at["PlayerState.Level"], (short)100);
        foreach (var (i, v) in new[] { (11, spec.MaxCP), (70, 5853), (71, 5469), (1, 400), (2, 380) }) Put(p + _at["PlayerState.Attributes"] + i * 4, v);
        Put(Player + _at["Character.CraftingPoints"], (ushort)st.CP);
        Put(Player + _at["Character.CraftingPoints"] + 2, (ushort)spec.MaxCP);

        var status = Player + _at["BattleChara.StatusManager"];
        Link(status, Player);
        // 角色数据里还有别的指回自己的指针
        Link(Player + 0x1900, Player);
        Put(Player + 0x1908, 0xFFFFFFFFFFFFFFFF);
        var n = 0;
        void Has(int id, int param, float left = 0)
        {
            var at = status + 8 + n++ * 16;
            Put(at, (ushort)id); Put(at + 2, (ushort)param); Put(at + 4, left);
        }
        Has(48, 10, 1200); // 食物
        if (st.InnerQuiet > 0) Has(251, st.InnerQuiet);
        if (st.WasteNot > 0) Has(252, st.WasteNot);
        if (st.Manipulation > 0) Has(1164, st.Manipulation);
        if (st.GreatStrides > 0) Has(254, st.GreatStrides);
        if (st.Innovation > 0) Has(2189, st.Innovation);
        if (st.Veneration > 0) Has(2226, st.Veneration);
        if (st.MuscleMemory > 0) Has(2191, st.MuscleMemory);
        if (st.FinalAppraisal > 0) Has(2190, st.FinalAppraisal);
        if (st.SteadyHand > 0) Has(4839, st.SteadyHand);
        if (st.Expedience > 0) Has(3812, 0);
        if (st.HeartAndSoulActive) Has(2665, 0);
        if (st.TrainedPerfectionActive) Has(3813, 0);
        if (st.MaterialMiracleMs > 0) Has(4220, 0, st.MaterialMiracleMs / 1000f);

        var (addon, shown) = Slot == 0 ? (Addon, Values) : (Addon2, Values2);
        var (old, before) = Slot == 0 ? (Addon2, Values2) : (Addon, Values);
        var list = _list = Manager + _at["AtkUnitManager.AllLoadedUnits"];
        Link(list + 8, Other);
        Link(list + 16, addon);
        Put(list + 0x808, (ushort)2);
        "SynthesisSimple"u8.CopyTo(_all.AsSpan(Other + 8));
        "Synthesis"u8.CopyTo(_all.AsSpan(addon + 8));
        "Synthesis"u8.CopyTo(_all.AsSpan(old + 8));
        Link(old + _at["AtkUnitBase.AtkValues"], before);
        if (Leftover) foreach (var (i, v) in new[] { (5, 900), (6, 1000), (7, 5), (8, 60), (9, 4000), (15, 20), (17, 5000) }) Put(before + i * 16 + 8, v);
        Link(addon + _at["AtkUnitBase.AtkValues"], shown);
        Link(addon + 0xC8, Root);
        Put(addon + _at["AtkUnitBase.X"], (short)300);
        Put(addon + _at["AtkUnitBase.X"] + 2, (short)200);
        Put(addon + _at["AtkUnitBase.Scale"], 1f);
        Put(Root + 0xA0, (ushort)420);
        foreach (var (i, v) in new[] { (5, st.Progress), (6, spec.MaxProgress), (7, st.Durability), (8, spec.MaxDurability), (9, st.Quality), (12, (int)st.Condition), (15, st.Step), (17, spec.MaxQuality) }) Put(shown + i * 16 + 8, v);

        if (Mission != 0)
        {
            // 列表里第一个任务不带任务技能，第二个才是
            Link(Globals["EventFramework"], Events);
            Link(Events + _at["EventFramework.DirectorList"], List);
            Link(Events + _at["EventFramework.DirectorList"] + 8, List + 16);
            Link(List, Director);
            Link(List + 8, Director + 0x800);
            var d = Director + 0x800 + _at["ListedDirector.MissionActions"];
            Put(d + 1, (byte)1);
            Put(d + 0x20, Mission);
            Put(d + 0x9A, Math.Max(st.SteadyHandLeft, st.MaterialMiracleLeft));
        }

        if (Quest.Id != 0)
        {
            Link(Globals["WKSManager"], Cosmos);
            Put(Cosmos + _at["WKSManager.Mission"], (ushort)Quest.Id);
            Put(Cosmos + _at["WKSManager.Score"], Quest.Score);
        }
        Put(Globals["RecipeNote"] + _at["RecipeNote.ActiveCraftRecipeId"], (ushort)Recipe);
        Link(Globals["InventoryManager"] + _at["InventoryManager.Inventories"], Boxes);
        void Box(int i, int type, int items) { Link(Boxes + i * 0x20 + 8, items); Put(Boxes + i * 0x20 + 0x10, type); Put(Boxes + i * 0x20 + 0x14, 14); Put(Boxes + i * 0x20 + 0x18, (byte)1); }
        Box(0, 0, Bag);
        Box(1, 1000, Worn);
        Put(Bag + 3 * 0x48 + 0x10, 28724);
        Put(Bag + 3 * 0x48 + 0x14, Sheets);
        Put(Worn + 13 * 0x48 + 0x10, 10337);
        for (var i = 0; i < 751; i++) Put(Globals["QuestManager"] + _at["QuestManager.Completed"] + i, (byte)0xFF);
    }

    /// <summary>全部填上随机数，只留“正在制作”的标志。</summary>
    public void Scramble(Random random)
    {
        random.NextBytes(_all);
        Put(Globals["Conditions"] + 5, (byte)1);
        // 指针大多仍指得到地方，才会走到后面的检查
        if (random.Next(2) == 0) { Link(Globals["LocalPlayer"], Player); Link(Globals["AtkStage"], Stage); Link(Stage + 0x20, Manager); Put(Globals["PlayerState"] + _at["PlayerState.ClassJob"], (byte)Job); Put(Globals["PlayerState"] + _at["PlayerState.Level"], (short)100); }
    }
}
