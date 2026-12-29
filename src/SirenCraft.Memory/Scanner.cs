namespace SirenCraft.Memory;

/// <summary>在代码段里找一段带通配符的字节。</summary>
public static class Scanner
{
    /// <summary>找到的位置，最多 <paramref name="most"/> 个。</summary>
    public static List<int> Find(ReadOnlySpan<byte> code, ReadOnlySpan<short> pattern, int most)
    {
        var hits = new List<int>();
        var (from, length) = LongestRun(pattern);
        if (length == 0) return hits;
        Span<byte> anchor = stackalloc byte[length];
        for (var i = 0; i < length; i++) anchor[i] = (byte)pattern[from + i];
        for (var at = 0; hits.Count < most;)
        {
            var k = code[at..].IndexOf(anchor);
            if (k < 0) break;
            var start = at + k - from;
            at += k + 1;
            if (start >= 0 && start + pattern.Length <= code.Length && Matches(code[start..], pattern)) hits.Add(start);
        }
        return hits;
    }

    private static bool Matches(ReadOnlySpan<byte> code, ReadOnlySpan<short> pattern)
    {
        for (var i = 0; i < pattern.Length; i++) if (pattern[i] >= 0 && pattern[i] != code[i]) return false;
        return true;
    }

    private static (int From, int Length) LongestRun(ReadOnlySpan<short> pattern)
    {
        var best = (0, 0);
        for (var i = 0; i < pattern.Length; i++)
        {
            var j = i;
            while (j < pattern.Length && pattern[j] >= 0) j++;
            if (j - i > best.Item2) best = (i, j - i);
            i = j;
        }
        return best;
    }

    /// <summary>
    /// 找最像的地方：用上下文里每一小段定值去试，再数有多少字节对得上。
    /// 要求够像，而且明显比第二名像，否则返回 null，宁可没有也不要认错。
    /// </summary>
    public static int? Closest(ReadOnlySpan<byte> code, ReadOnlySpan<short> pattern, double enough = 0.75, double lead = 0.12)
    {
        const int Seed = 5;
        var known = 0;
        foreach (var b in pattern) if (b >= 0) known++;
        if (known < 24) return null;
        var scores = new Dictionary<int, int>();
        Span<byte> seed = stackalloc byte[Seed];
        for (var i = 0; i + Seed <= pattern.Length; i++)
        {
            var solid = true;
            for (var j = 0; j < Seed && solid; j++) { solid = pattern[i + j] >= 0; if (solid) seed[j] = (byte)pattern[i + j]; }
            if (!solid) continue;
            var tried = 0;
            for (var at = 0; tried < 4000; tried++)
            {
                var k = code[at..].IndexOf(seed);
                if (k < 0) break;
                var start = at + k - i;
                at += k + 1;
                if (start < 0 || start + pattern.Length > code.Length || scores.ContainsKey(start)) continue;
                var same = 0;
                for (var j = 0; j < pattern.Length; j++) if (pattern[j] >= 0 && pattern[j] == code[start + j]) same++;
                scores[start] = same;
            }
            i += Seed - 1;
        }
        var (best, first, second) = (-1, 0, 0);
        foreach (var (start, same) in scores)
            if (same > first) (best, second, first) = (start, first, same); else if (same > second) second = same;
        return best >= 0 && first >= enough * known && first - second >= lead * known ? best : null;
    }
}
