namespace SirenCraft.Memory;

/// <summary>一个目标的查找结果。</summary>
/// <param name="Votes">支持这个答案的线索数</param>
/// <param name="Voters">给出了答案的线索数</param>
/// <param name="Clues">一共有几条线索</param>
/// <param name="Recovered">投票的线索里，有几条是靠上下文找回来的</param>
public sealed record Located(string Target, int Value, int Votes, int Voters, int Clues, int Recovered)
{
    /// <summary>至少两条独立线索一致，并且占多数，才算找到。</summary>
    public bool Found => Votes >= 2 && Votes * 2 > Voters;
}

/// <summary>在客户端文件里找出要读的地址和结构体偏移。同一个目标用好几处互不相干的代码各找一遍，少数服从多数。</summary>
public static class Locator
{
    public static IReadOnlyDictionary<string, Located> Run(ClientImage image, IEnumerable<Clue> clues, int threads = 4)
    {
        var given = clues.ToArray();
        // 先找地址，再找字段：有的字段要减去实例地址
        var first = Vote(image, [.. given.Where(c => c.Kind == ClueKind.Address)], null, threads);
        var second = Vote(image, [.. given.Where(c => c.Kind != ClueKind.Address)], first, threads);
        return first.Concat(second).ToDictionary();
    }

    private static Dictionary<string, Located> Vote(ClientImage image, Clue[] all, Dictionary<string, Located>? known, int threads)
    {
        var found = new (int? Value, bool Recovered)[all.Length];
        var options = new ParallelOptions { MaxDegreeOfParallelism = threads };
        Parallel.For(0, all.Length, options, i => found[i] = (Relative(all[i], Exact(image, all[i]), known), false));
        // 精确找到的不足两条，才去找相似的
        var weak = all.Select((c, i) => (c.Target, i)).GroupBy(x => x.Target).Where(g => Tally(g.Key, g.Select(x => found[x.i])) is not { Found: true }).SelectMany(g => g.Select(x => x.i)).Where(i => found[i].Value == null).ToArray();
        Parallel.ForEach(weak, options, i => found[i] = (Relative(all[i], Similar(image, all[i]), known), true));
        return all.Select((c, i) => (c.Target, i)).GroupBy(x => x.Target).ToDictionary(g => g.Key, g => Tally(g.Key, g.Select(x => found[x.i])));
    }

    private static int? Relative(Clue clue, int? value, Dictionary<string, Located>? known)
    {
        if (clue.Kind != ClueKind.Direct || value == null) return value;
        return known?.GetValueOrDefault(clue.Target[..clue.Target.IndexOf('.')]) is { Found: true } owner && value - owner.Value is var v and >= 0 and < 0x200000 ? v : null;
    }

    /// <summary>精确命中时读出的数；<see cref="ClueKind.Direct"/> 读出的是绝对地址。</summary>
    public static int? Exact(ClientImage image, Clue clue)
    {
        var hits = Scanner.Find(image.Code, clue.Exact, 2);
        if (hits.Count != 1) return null;
        var start = hits[0] - clue.ExactFrom;
        return start >= 0 && start + clue.Context.Length <= image.Code.Length ? Sane(image, clue, start) : null;
    }

    public static int? Similar(ClientImage image, Clue clue) => Scanner.Closest(image.Code, clue.Context) is { } start ? Sane(image, clue, start) : null;

    private static int? Sane(ClientImage image, Clue clue, int start)
    {
        var v = clue.Read(image, start);
        return clue.Kind != ClueKind.Offset ? v > 0 && v < image.ImageSize ? v : null : v is >= 0 and < 0x200000 ? v : null;
    }

    private static Located Tally(string target, IEnumerable<(int? Value, bool Recovered)> found)
    {
        var all = found.ToArray();
        var top = all.Where(f => f.Value != null).GroupBy(f => f.Value!.Value).OrderByDescending(g => g.Count()).FirstOrDefault();
        return top == null ? new(target, 0, 0, 0, all.Length, 0) : new(target, top.Key, top.Count(), all.Count(f => f.Value != null), all.Length, top.Count(f => f.Recovered));
    }
}
