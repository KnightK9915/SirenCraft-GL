using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using SirenCraft.Arena;
using SirenCraft.Core;

namespace SirenCraft.ArenaTool;

/// <summary>
/// 反过来在 craft-solver-bench 的模拟器里打（它的规则、它的球色、它的随机种子），顺便逐步和我们的模拟器比对。
/// 对方的小裁判是一行一问的外部程序，源码在 tools/icexiv-referee。
/// </summary>
public static class ForeignArena
{
    public sealed record Report(int Games, int Made, double Steps, double Seconds, double Gambles, long Checked, IReadOnlyDictionary<string, int> Differences);

    public static Report Run(GameData data, Recipe recipe, Func<Match, IPolicy> create, string referee, string dataset, int games, int first, int threads)
    {
        Match? shared = null;
        var gate = new Lock();
        var differences = new ConcurrentDictionary<string, int>();
        var (made, steps, gambles, compared, time) = (0, 0L, 0L, 0L, 0L);
        var next = first - 1;
        Parallel.For(0, threads, new ParallelOptions { MaxDegreeOfParallelism = threads }, _ =>
        {
            using var p = Process.Start(new ProcessStartInfo(referee, $"\"{dataset}\" {recipe.Id}") { RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true })!;
            var setup = JsonDocument.Parse(p.StandardOutput.ReadLine()!).RootElement;
            Match match;
            lock (gate) match = shared ??= MatchOf(data, recipe, setup);
            JsonElement Ask(string line)
            {
                p.StandardInput.WriteLine(line);
                p.StandardInput.Flush();
                return JsonDocument.Parse(p.StandardOutput.ReadLine()!).RootElement;
            }
            for (int g; (g = Interlocked.Increment(ref next)) < first + games;)
            {
                var policy = create(match);
                var reply = Ask($"start {g}");
                var state = Read(reply.GetProperty("state"), default);
                var (n, risky, ms) = (0, 0, 0L);
                while (!reply.GetProperty("done").GetBoolean() && n < 250)
                {
                    if (policy is IcexivPolicy ice) ice.SturdyStreak = reply.GetProperty("state").GetProperty("sturdy_streak").GetInt32();
                    var action = policy.Decide(state);
                    if (Simulator.SuccessRate(state, action) < 1) risky++;
                    ms += (long)(ActionInfo.Of(action).Seconds * 1000);
                    reply = Ask($"act {IcexivPolicy.NameOf(action)}");
                    if (reply.GetProperty("illegal").GetBoolean()) { differences.AddOrUpdate($"它认为不能用 {action}", 1, (_, v) => v + 1); break; }
                    var actual = Read(reply.GetProperty("state"), state);
                    if (!reply.GetProperty("done").GetBoolean())
                    {
                        var ours = Simulator.Apply(match.Spec, state, action, reply.GetProperty("succeeded").GetBoolean(), actual.Condition);
                        // 良机：它按有或无记，我们记剩余次数，只比有无
                        if ((ours.Expedience > 0) != (actual.Expedience > 0)) differences.AddOrUpdate("良机", 1, (_, v) => v + 1);
                        if (ours with { Expedience = 0, Combo = default, MaterialMiracleMs = 0 } != actual with { Expedience = 0, Combo = default, MaterialMiracleMs = 0 }) differences.AddOrUpdate($"{action}: 我们 {ours} | 它 {actual}", 1, (_, v) => v + 1);
                    }
                    Interlocked.Increment(ref compared);
                    state = actual;
                    n++;
                }
                Interlocked.Add(ref gambles, risky);
                if (!reply.GetProperty("illegal").GetBoolean() && reply.GetProperty("completed").GetBoolean() && state.Quality >= match.GoalQuality) { Interlocked.Increment(ref made); Interlocked.Add(ref steps, n); Interlocked.Add(ref time, ms); }
            }
            p.StandardInput.Close();
        });
        return new(games, made, steps / (double)Math.Max(1, made), time / 1000.0 / Math.Max(1, made), gambles / (double)games, compared, differences);
    }

    /// <summary>用对方给出的人物和数值建一局，球色概率也用对方的。</summary>
    private static Match MatchOf(GameData data, Recipe recipe, JsonElement setup)
    {
        var (r, c) = (setup.GetProperty("recipe"), setup.GetProperty("crafter"));
        int R(string n) => r.GetProperty(n).GetInt32();
        int C(string n) => c.GetProperty(n).GetInt32();
        var crafter = new Crafter
        {
            Gear = new Stats(C("craftsmanship"), C("control"), C("max_cp")), Level = C("level"), ManipulationUnlocked = c.GetProperty("manipulation").GetBoolean(),
            EnhancedGood = c.GetProperty("splendorous_good_bonus").GetBoolean(),
        };
        var m = Match.Create(data, recipe with { RequiredQuality = R("target_quality") }, crafter); // 它的目标比最高档还高时，按它的来
        void Same(string what, int ours, int theirs) { if (ours != theirs) Console.WriteLine($"  {recipe.Id} {what} 不同：我们 {ours}，它 {theirs}"); }
        Same("进展", m.Spec.MaxProgress, R("max_progress")); Same("品质", m.Spec.MaxQuality, R("max_quality")); Same("耐久", m.Spec.MaxDurability, R("max_durability"));
        Same("基础进展", m.Spec.BaseProgress, C("base_progress")); Same("基础品质", m.Spec.BaseQuality, C("base_quality"));
        if (OddsOf(r.GetProperty("condition_model")) is { } odds) m = m with { Spec = m.Spec.With(odds), Actual = m.Spec.With(odds) };
        else Console.WriteLine($"  {recipe.Id} 看不懂对方的球色模型，仍按我们的概率：{r.GetProperty("condition_model").ToString()[..80]}");
        Same("稳手次数", m.Spec.SteadyHandCharges, R("stellar_steady_hand_charges")); Same("奇迹次数", m.Spec.MaterialMiracleCharges, R("material_miracle_charges"));
        return m;
    }

    /// <summary>对方的球色概率：普通配方取"通常"之后的分布，高难取每步独立的分布。</summary>
    private static double[]? OddsOf(JsonElement model)
    {
        if (model.ValueKind != JsonValueKind.Object || !(model.TryGetProperty("StandardMarkov", out var m) && m.TryGetProperty("from_normal", out var list) || model.TryGetProperty("Iid", out m) && m.TryGetProperty("probs", out list))) return null;
        var odds = new double[Enum.GetValues<Condition>().Length];
        foreach (var x in list.EnumerateArray()) odds[(int)Enum.Parse<Condition>(x[0].GetString()!)] = x[1].GetDouble();
        var sum = odds.Sum();
        return [.. odds.Select(p => p / sum)];
    }

    private static CraftState Read(JsonElement s, CraftState before)
    {
        var b = s.GetProperty("buffs");
        byte N(string name) => b.GetProperty(name).GetByte();
        bool Is(string name) => b.GetProperty(name).GetBoolean();
        return new CraftState
        {
            Progress = s.GetProperty("progress").GetInt32(), Quality = s.GetProperty("quality").GetInt32(), Durability = s.GetProperty("durability").GetInt16(), CP = s.GetProperty("cp").GetInt16(),
            Step = s.GetProperty("step").GetInt16(), Condition = Enum.Parse<Condition>(s.GetProperty("condition").GetString()!),
            Combo = b.GetProperty("combo").GetString() switch { "BasicTouch" => Combo.BasicTouch, "StandardTouch" => Combo.StandardTouch, _ => Combo.None },
            InnerQuiet = N("inner_quiet"), WasteNot = N("waste_not"), Manipulation = N("manipulation"), GreatStrides = N("great_strides"), Innovation = N("innovation"), Veneration = N("veneration"),
            MuscleMemory = N("muscle_memory"), FinalAppraisal = N("final_appraisal"), Expedience = Is("expedience") ? (byte)1 : (byte)0,
            TrainedPerfectionReady = Is("trained_perfection_available"), TrainedPerfectionActive = Is("trained_perfection_active"), HeartAndSoulReady = Is("heart_and_soul_available"),
            SteadyHand = s.GetProperty("steady_hand_left").GetByte(), SteadyHandLeft = s.GetProperty("steady_hand_charges").GetByte(),
            MaterialMiracleMs = s.GetProperty("material_miracle_left").GetInt32() * 1000, MaterialMiracleLeft = s.GetProperty("material_miracle_charges").GetByte(),
            HeartAndSoulActive = Is("heart_and_soul_active"), QuickInnovationLeft = Is("quick_innovation_available") ? (byte)1 : (byte)0, CarefulObservationLeft = N("careful_observation_charges"),
        };
    }
}
