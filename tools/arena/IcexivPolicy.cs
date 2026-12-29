using System.Diagnostics;
using System.Text;
using System.Text.Json;
using SirenCraft.Arena;
using SirenCraft.Core;

namespace SirenCraft.ArenaTool;

/// <summary>
/// 对手 icexiv-craft（MIT）。用它自己的评测适配器 adapter-icexiv，按 craft-solver-bench 的 NDJSON v1 协议一行一问；
/// 程序和模型不随仓库分发，用 --icexiv 指定所在目录。
/// </summary>
public sealed class IcexivPolicy : IPolicy
{
    private const string Episode = "g";
    [ThreadStatic] private static Dictionary<string, Link>? _links;
    private static readonly List<Process> Started = [];
    private readonly Link _link;
    private readonly Match _match;
    private bool _afterRobust;

    /// <summary>已连续几次结实；在它自己的模拟器里打时由那边给出</summary>
    public int? SturdyStreak { get; set; }

    static IcexivPolicy() => AppDomain.CurrentDomain.ProcessExit += (_, _) => { lock (Started) foreach (var p in Started) { try { p.Kill(); } catch (InvalidOperationException) { } } };

    private IcexivPolicy(Match match, string directory, string options)
    {
        var spec = match.Spec;
        _match = match;
        _links ??= [];
        if (!_links.TryGetValue(options, out var link)) _links[options] = link = new Link(directory, options);
        _link = link;
        // 告诉它真实的球色概率。它把"强韧"当成看不见的状态，所以概率里写 Robust，状态里只报 Sturdy
        var odds = match.Actual.ConditionOdds.Select((p, i) => (Name: ((Condition)i).ToString(), P: p)).Where(x => x.P > 0).ToDictionary(x => x.Name, x => x.P);
        var total = match.Crafter.Total;
        var reply = _link.Ask(new
        {
            op = "episode_start", req_id = 1, episode_id = Episode, episode_seed = _link.NextSeed(),
            @case = new
            {
                id = match.Recipe.Id.ToString(), recipe_id = match.Recipe.Id,
                recipe = new
                {
                    recipe_level = match.Recipe.RecipeLevel, class_job_level = match.Data.RecipeLevels[match.Recipe.RecipeLevel].Level, max_progress = spec.MaxProgress, max_quality = spec.MaxQuality,
                    min_quality = spec.MinimumQuality, required_quality = match.Recipe.RequiredQuality, target_quality = match.GoalQuality,
                    max_durability = spec.MaxDurability, is_expert = spec.Expert, can_hq = match.Recipe.CanHq,
                    conditions_flag = odds.Keys.Sum(k => 1 << (int)Enum.Parse<Condition>(k)),
                    condition_model = !spec.Expert ? "standard_markov" : odds.ContainsKey("Robust") ? "robust_hmm" : "expert_markov", condition_probs = odds, stellar_steady_hand_charges = spec.SteadyHandCharges, material_miracle_charges = spec.MaterialMiracleCharges,
                },
                crafter = new { level = spec.Level, craftsmanship = total.Craftsmanship, control = total.Control, cp = spec.MaxCP, manipulation = spec.ManipulationUnlocked && spec.Level >= ActionInfo.Of(CraftAction.Manipulation).Level, splendorous_good_bonus = spec.GoodMultiplier > 1.6f, specialist = spec.Specialist, base_progress = spec.BaseProgress, base_quality = spec.BaseQuality },
            },
        });
        if (!reply.GetProperty("supported").GetBoolean()) throw new NotSupportedException($"icexiv 不支持: {reply}");
    }

    public static Func<Match, IPolicy> Factory(Func<string> directory, string options) => m => new IcexivPolicy(m, directory(), options);

    public CraftAction Decide(in CraftState s)
    {
        var state = s;
        var legal = ActionInfo.All.ToArray().Select(a => a.Action).Where(a => Simulator.Check(_match.Spec, state, a) == ActionError.None).Select(NameOf).ToArray();
        var reply = _link.Ask(new
        {
            op = "step", req_id = 1, episode_id = Episode, legal_actions = legal,
            state = new
            {
                step = s.Step, durability = s.Durability, progress = s.Progress, quality = s.Quality, cp = s.CP,
                condition = (s.Condition == Condition.Robust ? Condition.Sturdy : s.Condition).ToString(),
                sturdy_streak = SturdyStreak ?? (s.Condition == Condition.Robust ? 1 : s.Condition != Condition.Sturdy ? 0 : _afterRobust ? 2 : 1),
                steady_hand_left = s.SteadyHand, steady_hand_charges = s.SteadyHandLeft, material_miracle_left = (s.MaterialMiracleMs + 999) / 1000, material_miracle_charges = s.MaterialMiracleLeft,
                buffs = new
                {
                    inner_quiet = s.InnerQuiet, waste_not = s.WasteNot, innovation = s.Innovation, veneration = s.Veneration, great_strides = s.GreatStrides,
                    muscle_memory = s.MuscleMemory, manipulation = s.Manipulation, final_appraisal = s.FinalAppraisal,
                    combo = s.Combo switch { Combo.BasicTouch => "BasicTouch", Combo.None => "None", _ => "StandardTouch" },
                    expedience = s.Expedience > 0, trained_perfection_available = s.TrainedPerfectionReady, trained_perfection_active = s.TrainedPerfectionActive,
                    heart_and_soul_available = s.HeartAndSoulReady, heart_and_soul_active = s.HeartAndSoulActive,
                    quick_innovation_available = s.QuickInnovationLeft > 0, careful_observation_charges = s.CarefulObservationLeft,
                },
            },
        });
        _afterRobust = s.Condition == Condition.Robust;
        return Parse(reply.GetProperty("action").GetString()!);
    }

    public static string NameOf(CraftAction a) => a switch { CraftAction.SteadyHand => "StellarSteadyHand", CraftAction.MastersMend => "MasterMend", _ => a.ToString() };
    private static CraftAction Parse(string name) => name switch { "StellarSteadyHand" => CraftAction.SteadyHand, "MasterMend" => CraftAction.MastersMend, _ => Enum.Parse<CraftAction>(name, true) };

    /// <summary>每个线程、每种设置一个适配器进程，一局接一局复用。</summary>
    private sealed class Link
    {
        private readonly Process _process;
        private Rng _seeds;

        public Link(string directory, string options)
        {
            var start = new ProcessStartInfo(Path.Combine(directory, "adapter-icexiv.exe"), $"{options} --threads 1 --weights \"{Path.Combine(directory, "craft-rl-v1.icxv")}\"")
            { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true, StandardOutputEncoding = Encoding.UTF8, StandardInputEncoding = new UTF8Encoding(false) };
            _process = Process.Start(start)!;
            _process.ErrorDataReceived += (_, e) => { if (e.Data is { } line && !line.Contains("loaded weights")) Console.Error.WriteLine(line); };
            _process.BeginErrorReadLine();
            int index;
            lock (Started) { index = Started.Count; Started.Add(_process); }
            _seeds = new Rng(20261229UL + (ulong)index);
            Ask(new { op = "hello", req_id = 0, protocol_version = 1 });
        }

        public ulong NextSeed() => _seeds.NextUInt64();

        public JsonElement Ask(object message)
        {
            _process.StandardInput.WriteLine(JsonSerializer.Serialize(message));
            _process.StandardInput.Flush();
            var line = _process.StandardOutput.ReadLine() ?? throw new IOException("adapter-icexiv 意外退出");
            var reply = JsonDocument.Parse(line).RootElement;
            return reply.GetProperty("ok").GetBoolean() ? reply : throw new InvalidOperationException(line);
        }
    }
}
