using System.Text;
using SirenCraft.Arena;
using SirenCraft.Core;
using SirenCraft.Solver;

namespace SirenCraft.Training;

/// <summary>
/// 换网之前的把关：新旧两张网用插件的同一套打法，在全部题目上面对同一串随机数对局，按奖励算分。
/// 任何一组明显变差、任何一题大幅变差，或者总成绩更低，都算退步。
/// </summary>
public static class Regression
{
    /// <summary>一组的平均分最多允许低这么多，再多就算误差范围内也不放行</summary>
    private const double Margin = 0.003;
    /// <summary>平均用时最多允许变长的比例</summary>
    private const double Slower = 0.03;
    /// <summary>单题：先挑出可疑的，再换一批随机数加赛，坐实了才算</summary>
    private const double Suspicious = 0.08, Collapsed = 0.05;
    private const int ReplayGames = 600, MostReplays = 12;

    private sealed record Row(string Group, Problem Problem, Match Match, int Games)
    {
        public GameResult[] Old = [], New = [];
        public double OldScore => Old.Average(x => Summary.RewardOf(Match, x));
        public double NewScore => New.Average(x => Summary.RewardOf(Match, x));
        public (double Gain, double Variance) Gain() => Paired(Match, Old, New);
        public double Seconds(GameResult[] r) => r.Where(x => x.Made).Select(x => x.AnimationSeconds).DefaultIfEmpty(0).Average();
    }

    private static string Signed(double x) => (Math.Round(x * 100, 2) + 0.0).ToString("+0.00;-0.00;0.00");

    private static (double Gain, double Variance) Paired(Match m, GameResult[] a, GameResult[] b)
    {
        var d = a.Select((x, i) => Summary.RewardOf(m, b[i]) - Summary.RewardOf(m, x)).ToArray();
        var mean = d.Average();
        return (mean, d.Sum(x => (x - mean) * (x - mean)) / (d.Length - 1) / d.Length);
    }

    public static int Run(Curriculum c, string oldNet, string newNet, int threads, double scale, string? output, GameData? before)
    {
        PolicyInfo Of(string id, string path)
        {
            var planner = new Planner(ValueNet.Load(path)) { TimePrice = Planner.UsualTimePrice };
            return new(id, id, m => new Policy(new Advisor(planner, m.Recipe, m.Spec, m.GoalQuality, depth: 2))); // 只比网络，少看一层省时间
        }
        var (was, now) = (Of("old", oldNet), Of("new", newNet));
        var known = before?.Recipes.Values.Select(r => Curriculum.KeyOf(before, r)).ToHashSet();
        bool IsNew(Row r) => known is not null && !known.Contains(Curriculum.KeyOf(c.Data, r.Problem.Recipe));
        var rows = new List<Row>();
        foreach (var p in c.Train.Concat(c.Exam))
        {
            // 普通配方满级后几乎不会失手，局数留给难的
            var kind = p.Expert ? "高难" : "普通";
            int games = Math.Max(4, (int)((p.Expert ? 200 : 16) * scale)), learning = Math.Max(4, (int)((p.Expert ? 200 : 60) * scale));
            Match M(CraftSpec s) => new(c.Data, p.Recipe, new Crafter { Gear = default }, s);
            rows.Add(new($"{kind} 满级好装", p, M(c.Create(p.Recipe, c.Level, "high", false, true)), games));
            rows.Add(new($"{kind} 满级便宜装", p, M(c.Create(p.Recipe, c.Level, "budget", false, true)), games));
            if (c.AtOwnLevel(p, true) is { } young) rows.Add(new($"{kind} 练级", p, M(young), learning));
        }
        // 每题内部并行会有很多短尾巴，改成整体并行、题内单线程
        Parallel.ForEach(rows, new ParallelOptions { MaxDegreeOfParallelism = threads }, r => (r.Old, r.New) = (Referee.Run(r.Match, was, r.Games, 71, 1), Referee.Run(r.Match, now, r.Games, 71, 1)));

        var reasons = new List<string>();
        Console.WriteLine($"{"组",-12} 题数   旧网    新网    差距（95% 误差）   用时 旧→新");
        void Group(string name, IReadOnlyList<Row> x, bool gate = true)
        {
            if (x.Count == 0) return;
            var gains = x.Select(r => r.Gain()).ToArray();
            double gain = gains.Average(g => g.Gain), error = 1.96 * Math.Sqrt(gains.Sum(g => g.Variance)) / x.Count;
            // 只比两张网都做成过的题，免得做成了更难的题反而显得更慢
            var timed = x.Where(r => r.Seconds(r.Old) > 0 && r.Seconds(r.New) > 0).ToArray();
            double before = timed.Select(r => r.Seconds(r.Old)).DefaultIfEmpty(0).Average(), after = timed.Select(r => r.Seconds(r.New)).DefaultIfEmpty(0).Average();
            Console.WriteLine($"{name,-12} {x.Count,4}  {x.Average(r => r.OldScore) * 100,6:0.00}  {x.Average(r => r.NewScore) * 100,6:0.00}  {Signed(gain),6} ±{error * 100:0.00}      {before:0.0}→{after:0.0} 秒");
            if (!gate) return;
            if (gain + error < 0 || gain < -Margin) reasons.Add($"{name}低了 {-gain * 100:0.00} 分");
            if (before > 0 && after > before * (1 + Slower)) reasons.Add($"{name}慢了 {(after / before - 1) * 100:0.0}%");
        }
        foreach (var g in rows.GroupBy(r => r.Group).OrderBy(g => g.Key, StringComparer.Ordinal)) Group(g.Key, [.. g]);
        Group("新增的题", [.. rows.Where(IsNew)], false);
        Group("全部", rows, false);
        var total = rows.Average(r => r.Gain().Gain);
        if (total < 0) reasons.Add($"总成绩低了 {-total * 100:0.000} 分");

        // 已经判退步就不用再加赛；可疑的题最多查最差的十二道
        var doubtful = reasons.Count > 0 ? [] : rows.Where(r => r.Gain() is var g && g.Gain < -Suspicious && g.Gain < -2 * Math.Sqrt(g.Variance)).OrderBy(r => r.Gain().Gain).Take(MostReplays).ToArray();
        foreach (var r in doubtful)
        {
            var g = Paired(r.Match, Referee.Run(r.Match, was, ReplayGames, 9973, threads), Referee.Run(r.Match, now, ReplayGames, 9973, threads));
            var real = g.Gain < -Collapsed && g.Gain < -4 * Math.Sqrt(g.Variance);
            Console.WriteLine($"  可疑 {r.Group} {r.Problem.Recipe.Name} {r.Problem.Name}：加赛 {ReplayGames} 局，差 {g.Gain * 100:+0.0;-0.0} 分{(real ? "，坐实" : "，不算")}");
            if (real) reasons.Add($"{r.Problem.Recipe.Name}（{r.Group}）低了 {-g.Gain * 100:0.0} 分");
        }
        if (output is not null)
        {
            var tsv = new StringBuilder("group\trecipe\tname\tproblem\tnew_problem\tgames\told\tnew\told_seconds\tnew_seconds\n");
            foreach (var r in rows) tsv.Append(string.Join('\t', r.Group, r.Problem.Recipe.Id, r.Problem.Recipe.Name, r.Problem.Name, IsNew(r) ? 1 : 0, r.Games, r.OldScore.ToString("0.0000"), r.NewScore.ToString("0.0000"), r.Seconds(r.Old).ToString("0.0"), r.Seconds(r.New).ToString("0.0"))).Append('\n');
            File.WriteAllText(output, tsv.ToString());
        }
        Console.WriteLine(reasons.Count == 0 ? "结论：没有退步" : "结论：退步，" + string.Join("；", reasons));
        return reasons.Count == 0 ? 0 : 3;
    }

    private sealed class Policy(Advisor advisor) : IPolicy
    {
        public CraftAction Decide(in CraftState state) => advisor.Decide(state);
    }
}
