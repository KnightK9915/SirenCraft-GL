namespace SirenCraft.Memory;

/// <summary>要读的地址和偏移。地址相对模块基址。</summary>
public sealed class Layout
{
    /// <summary>缺了这些就没法读</summary>
    private static readonly string[] Needed = ["AtkStage", "RecipeNote", "PlayerState", "InventoryManager", "Conditions", "LocalPlayer"];

    private readonly Dictionary<string, int> _values;
    public IReadOnlyDictionary<string, Located> Located { get; }
    /// <summary>没有重新找到、暂用上个版本数值的偏移；读的时候会验证</summary>
    public IReadOnlyList<string> Assumed { get; }
    /// <summary>找不到又必不可少的</summary>
    public IReadOnlyList<string> Missing { get; }

    public int this[string name]
    {
        get => _values.GetValueOrDefault(name);
        set => _values[name] = value;
    }

    public bool Has(string name) => _values.ContainsKey(name);

    public Layout(IReadOnlyDictionary<string, Located> located, IReadOnlyDictionary<string, int> known)
    {
        Located = located;
        _values = located.Where(l => l.Value.Found).ToDictionary(l => l.Key, l => l.Value.Value);
        // 地址每个版本都变，不能沿用；偏移很少变，先用着，读的时候验证
        Assumed = [.. known.Keys.Where(k => k.Contains('.') && !_values.ContainsKey(k))];
        foreach (var k in Assumed) _values[k] = known[k];
        Missing = [.. Needed.Where(n => !_values.ContainsKey(n))];
    }

    /// <param name="directory">放着 signatures.tsv 和 offsets.tsv 的目录</param>
    public static Layout Find(ClientImage image, string directory) => new(Locator.Run(image, Clue.Load(Path.Combine(directory, "signatures.tsv"))), Known(Path.Combine(directory, "offsets.tsv")));

    public static IReadOnlyDictionary<string, int> Known(string path) => File.ReadLines(path).Skip(1).Where(l => l.Length > 0).Select(l => l.Split('\t')).ToDictionary(f => f[0], f => Convert.ToInt32(f[1], 16));
}
