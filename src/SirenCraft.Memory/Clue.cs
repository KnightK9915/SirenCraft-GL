using System.Buffers.Binary;
using System.Globalization;

namespace SirenCraft.Memory;

/// <summary>线索最后读出来的是什么。</summary>
public enum ClueKind
{
    /// <summary>指令引用的地址</summary>
    Address,
    /// <summary>指令里写着的结构体偏移</summary>
    Offset,
    /// <summary>指令直接引用了“实例 + 字段”的地址，减去实例地址得到偏移</summary>
    Direct,
}

/// <summary>
/// 一条线索：一段代码的样子，以及从中哪里读出想要的数。
/// <paramref name="Exact"/> 是足以唯一认出它的一小段，<paramref name="Context"/> 是更长的上下文，小段失效时用来找最像的地方。-1 表示这个字节会变。
/// </summary>
/// <param name="At">数字在上下文里的位置</param>
/// <param name="Size">数字占几个字节，1 或 4</param>
/// <param name="Tail">数字后面到指令结束还有几个字节，算地址要用</param>
public sealed record Clue(string Target, ClueKind Kind, int At, int Size, int Tail, int ExactFrom, int ExactLength, short[] Context)
{
    public ReadOnlySpan<short> Exact => Context.AsSpan(ExactFrom, ExactLength);

    /// <param name="hit">上下文开头在代码段里的位置</param>
    public int Read(ClientImage image, int hit)
    {
        var at = image.Code[(hit + At)..];
        var n = Size == 1 ? (sbyte)at[0] : BinaryPrimitives.ReadInt32LittleEndian(at);
        return Kind != ClueKind.Offset ? image.CodeAddress + hit + At + Size + Tail + n : n;
    }

    public override string ToString() => string.Join('\t', Target, Kind, At, Size, Tail, ExactFrom, ExactLength, string.Join(' ', Context.Select(b => b < 0 ? "??" : b.ToString("X2"))));

    public static Clue Parse(string line)
    {
        var f = line.Split('\t');
        int N(int i) => int.Parse(f[i], CultureInfo.InvariantCulture);
        return new(f[0], Enum.Parse<ClueKind>(f[1]), N(2), N(3), N(4), N(5), N(6), [.. f[7].Split(' ').Select(b => b == "??" ? (short)-1 : short.Parse(b, NumberStyles.HexNumber, CultureInfo.InvariantCulture))]);
    }

    public static IReadOnlyList<Clue> Load(string path) => [.. File.ReadLines(path).Skip(1).Where(l => l.Length > 0).Select(Parse)];
    public const string Header = "target\tkind\tat\tsize\ttail\texact_from\texact_length\tcontext";
}
