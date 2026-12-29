namespace SirenCraft.Core;

public static class CraftFactory
{
    public const int MaterialMiracleId = 41269, SteadyHandId = 46843;
    private const int NormalConditions = 15;

    /// <summary>由真实配方和人物建立一次制作。<paramref name="hqAmounts"/> 是各素材使用的 HQ 数量，按配方素材顺序。</summary>
    public static CraftSpec Create(GameData data, Recipe r, Crafter c, IReadOnlyList<int>? hqAmounts = null, RuleOptions? rules = null)
    {
        var lv = data.LevelRow(r, c.Level);
        var stats = c.Total;
        // 个别配方标着高难，球色却是普通四色，按普通配方处理
        var expert = r.ExpertFlag && lv.Conditions != NormalConditions;
        var maxQuality = (int)((long)lv.Quality * r.QualityFactor / 100);

        var tiers = r.Tiers;
        if (r.TiersArePercent)
        {
            int Scale(int percent) => (int)((long)percent * lv.Quality * r.QualityFactor / 100_000) * 10;
            tiers = (Scale(tiers.Item1), Scale(tiers.Item2), Scale(tiers.Item3));
        }
        else
        {
            tiers = (tiers.Item1 * 10, tiers.Item2 * 10, tiers.Item3 * 10);
        }

        return new CraftSpec
        {
            MaxProgress = lv.Difficulty * r.DifficultyFactor / 100,
            MaxQuality = maxQuality,
            MaxDurability = lv.Durability * r.DurabilityFactor / 100,
            MaxCP = stats.CP,
            BaseProgress = BaseValue(stats.Craftsmanship, 2, lv.ProgressDiv, lv.ProgressMod, c.Level <= lv.Level),
            BaseQuality = BaseValue(stats.Control, 35, lv.QualityDiv, lv.QualityMod, c.Level <= lv.Level),
            Level = c.Level,
            MinimumQuality = Math.Max(r.RequiredQuality, r.Collectable ? tiers.Item1 : 0),
            Tiers = tiers,
            InitialQuality = InitialQuality(r, maxQuality, hqAmounts),
            Expert = expert,
            Specialist = c.Specialist,
            ManipulationUnlocked = c.ManipulationUnlocked,
            TrainedEyeAllowed = !r.ExpertFlag && c.Level >= lv.Level + 10,
            GoodMultiplier = c.EnhancedGood ? 1.75f : 1.5f,
            MaterialMiracleCharges = r.MissionAction == MaterialMiracleId ? r.MissionCharges : 0,
            SteadyHandCharges = r.MissionAction == SteadyHandId ? r.MissionCharges : 0,
            ConditionOdds = Odds(data, expert ? lv.Conditions : NormalConditions, c.Level),
            GoodReturnsToNormal = !expert || (rules ?? RuleOptions.Default).ExpertGoodReturnsToNormal,
            Rules = rules ?? RuleOptions.Default,
        };
    }

    /// <summary>属性 × 10 ÷ 除数 + 常数，等级不高于配方时再乘修正。用整数算，浮点会在整数边界少 1。</summary>
    public static int BaseValue(int stat, int offset, int div, int mod, bool applyMod)
    {
        long n = stat * 10L + (long)offset * div, d = div;
        if (applyMod) { n *= mod; d *= 100; }
        return (int)(n / d);
    }

    private static double[] Odds(GameData data, int flags, int level)
    {
        if (flags == NormalConditions)
        {
            var good = level >= 63 ? 0.25 : 0.20;
            const double excellent = 0.04;
            return [1 - good - excellent, good, excellent, 0, 0, 0, 0, 0, 0, 0, 0];
        }
        return data.ConditionOdds.TryGetValue(flags, out var odds) ? odds : throw new NotSupportedException($"没有制作状态组合 {flags} 的概率数据");
    }

    /// <summary>HQ 素材带来的初期品质，按素材品级加权。</summary>
    public static int InitialQuality(Recipe r, int maxQuality, IReadOnlyList<int>? hqAmounts)
    {
        if (hqAmounts is null || r.MaterialFactor == 0)
            return 0;
        long hq = 0, all = 0;
        for (var i = 0; i < r.Ingredients.Length; i++)
        {
            var g = r.Ingredients[i];
            if (!g.CanBeHq) continue;
            all += (long)g.ItemLevel * g.Amount;
            hq += (long)g.ItemLevel * Math.Clamp(i < hqAmounts.Count ? hqAmounts[i] : 0, 0, g.Amount);
        }
        return all == 0 ? 0 : (int)(hq * maxQuality * r.MaterialFactor / 100 / all);
    }

    /// <summary>开做前的条件检查，返回不满足的原因。</summary>
    public static IReadOnlyList<string> Requirements(Recipe r, Crafter c)
    {
        var s = c.Total;
        var list = new List<string>();
        if (s.Craftsmanship < r.RequiredCraftsmanship) list.Add($"作业精度 {s.Craftsmanship}，需要 {r.RequiredCraftsmanship}");
        if (s.Control < r.RequiredControl) list.Add($"加工精度 {s.Control}，需要 {r.RequiredControl}");
        if (r.SpecialistOnly && !c.Specialist) list.Add("需要专家身份");
        return list;
    }

    private static readonly byte[] HqTable =
    [
        1, 1, 1, 1, 1, 2, 2, 2, 2, 3, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 6, 6, 6, 6, 7, 7, 7, 7, 8, 8, 8, 9, 9, 9, 10, 10, 10, 11, 11, 11, 12, 12, 12, 13,
        13, 13, 14, 14, 14, 15, 15, 15, 16, 16, 17, 17, 17, 18, 18, 18, 19, 19, 20, 20, 21, 22, 23, 24, 26, 28, 31, 34, 38, 42, 47, 52, 58, 64, 68, 71,
        74, 76, 78, 80, 81, 82, 83, 84, 85, 86, 87, 88, 89, 90, 91, 92, 94, 96, 98, 100,
    ];

    /// <summary>成品为 HQ 的概率（百分比）。</summary>
    public static int HqPercent(int quality, int maxQuality) => maxQuality <= 0 ? 0 : HqTable[Math.Clamp((int)((long)quality * 100 / maxQuality), 0, 100)];
}
