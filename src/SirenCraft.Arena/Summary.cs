using SirenCraft.Core;

namespace SirenCraft.Arena;

/// <summary>比例及其 95% 置信区间（Wilson），0 到 1。</summary>
public readonly record struct Rate(double Value, double Low, double High)
{
    public static Rate Of(int hits, int n)
    {
        const double z = 1.959964;
        double p = (double)hits / n, z2 = z * z / n;
        double mid = (p + z2 / 2) / (1 + z2), half = z / (1 + z2) * Math.Sqrt(p * (1 - p) / n + z2 / (4 * n));
        return new(p, Math.Max(0, mid - half), Math.Min(1, mid + half));
    }
}

public sealed record Summary(int Games, Rate Made, Rate Goal, int BelowRequirement, int Broken, int Stuck,
    double MeanQuality, double HqPercent, double Reward, double Actions, double Seconds, double ThinkMs, double SlowestThinkMs)
{
    public static Summary Of(Match m, GameResult[] r)
    {
        int n = r.Length, goal = r.Count(x => Reached(m, x));
        var made = r.Where(x => x.Made).ToArray();
        // 品质按全部制作算，没做成的记 0：失败时品质再高也没有产出
        return new(n, Rate.Of(made.Length, n), Rate.Of(goal, n), r.Count(x => x.End == End.BelowRequirement), r.Count(x => x.End == End.Broken), r.Count(x => x.End == End.Stuck),
            made.Sum(x => (double)Math.Min(x.Quality, m.Spec.MaxQuality)) / n / Math.Max(1, m.Spec.MaxQuality),
            m.Recipe.CanHq ? made.Sum(x => CraftFactory.HqPercent(x.Quality, m.Spec.MaxQuality)) / (double)n : 0, r.Average(x => RewardOf(m, x)),
            made.Length == 0 ? 0 : made.Average(x => x.Actions), made.Length == 0 ? 0 : made.Average(x => x.AnimationSeconds),
            r.Sum(x => x.ThinkMs) / Math.Max(1, r.Sum(x => x.Actions)), r.Max(x => x.SlowestThinkMs));
    }

    // 查不到各档奖励时的估计
    private const double MidWorth = 0.35, LowWorth = 0.15;

    /// <summary>这一件值多少，最好为 1：收藏品按档位奖励，能出 HQ 的按 HQ 率，其余做完就是 1；没做成为 0。</summary>
    public static double RewardOf(Match m, GameResult x)
    {
        if (!x.Made) return 0;
        if (Reached(m, x)) return 1;
        var (r, worth) = (m.Recipe, m.Recipe.TierWorth);
        if (!r.Collectable) return r.CanHq ? CraftFactory.HqPercent(x.Quality, m.Spec.MaxQuality) / 100.0 : 1;
        return m.Spec.TierOf(x.Quality) switch { >= 2 => worth.Mid > 0 ? worth.Mid / 100.0 : MidWorth, 1 => worth.Low > 0 ? worth.Low / 100.0 : LowWorth, _ => 0 };
    }

    public static bool Reached(Match m, GameResult x) => x.Made && x.Quality >= m.GoalQuality;

    /// <summary>同一批随机数下，b 比 a 的满分率高多少，以及 95% 误差。</summary>
    public static (double Gain, double Error) Compare(Match m, GameResult[] a, GameResult[] b)
    {
        var n = a.Length;
        var d = new double[n];
        for (var i = 0; i < n; i++) d[i] = (Reached(m, b[i]) ? 1 : 0) - (Reached(m, a[i]) ? 1 : 0);
        var mean = d.Average();
        return (mean, 1.959964 * Math.Sqrt(d.Sum(x => (x - mean) * (x - mean)) / Math.Max(1, n - 1) / n));
    }
}
