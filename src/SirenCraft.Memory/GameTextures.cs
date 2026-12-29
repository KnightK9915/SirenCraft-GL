using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;

namespace SirenCraft.Memory;

/// <summary>一张图，每像素四字节，顺序是蓝、绿、红、透明度。</summary>
public sealed record Picture(int Width, int Height, byte[] Bgra);

/// <summary>
/// 从玩家自己的游戏文件（sqpack）里读界面贴图，只读。只为拿几十个技能图标，所以只认界面用的那一包和不压缩的几种格式，
/// 读不出来就返回 null，由调用处改用文字。
/// </summary>
public sealed class GameTextures
{
    private const int Texture = 4, Raw = 32000;
    private readonly string _pack;
    private readonly byte[] _index;
    private readonly int _from, _count;

    /// <param name="client">游戏主程序的路径</param>
    public GameTextures(string client)
    {
        _pack = Path.Combine(Path.GetDirectoryName(client)!, "sqpack", "ffxiv", "060000.win32");
        _index = File.ReadAllBytes(_pack + ".index2");
        if (!_index.AsSpan(0, 6).SequenceEqual("SqPack"u8)) throw new InvalidDataException("不是游戏的索引文件");
        var head = I(_index, 0x0C);
        (_from, _count) = (I(_index, head + 8), I(_index, head + 12) / 8);
        if (_from < 0 || _count < 0 || _from + (long)_count * 8 > _index.Length) throw new InvalidDataException("索引文件的内容对不上");
    }

    /// <summary>技能图标，优先大图。</summary>
    public Picture? Icon(int id) => Read($"ui/icon/{id / 1000 * 1000:000000}/{id:000000}_hr1.tex") ?? Read($"ui/icon/{id / 1000 * 1000:000000}/{id:000000}.tex");

    public Picture? Read(string path)
    {
        var hash = Hash(path);
        for (var i = 0; i < _count; i++)
        {
            if (MemoryMarshal.Read<uint>(_index.AsSpan(_from + i * 8)) != hash) continue;
            var at = MemoryMarshal.Read<uint>(_index.AsSpan(_from + i * 8 + 4));
            if ((at & 1) != 0) return null; // 哈希相同的另有一张表，图标用不到
            using var file = new FileStream($"{_pack}.dat{(at & 0xE) >> 1}", FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return Extract(file, (at & ~0xFu) * 8L);
        }
        return null;
    }

    private static Picture? Extract(FileStream file, long at)
    {
        byte[] Bytes(long from, int length) { var b = new byte[length]; file.Position = from; file.ReadExactly(b); return b; }
        var size = I(Bytes(at, 4), 0);
        if (size is < 44 or > 1 << 20) return null;
        var head = Bytes(at, size);
        if (I(head, 4) != Texture || I(head, 20) < 1) return null;
        // 只要最大的那一层
        var (start, first, blocks, levels) = (I(head, 24), I(head, 36), I(head, 40), I(head, 20));
        var tex = Bytes(at + size, 80);
        var (format, width, height) = (I(tex, 4), (int)MemoryMarshal.Read<ushort>(tex.AsSpan(8)), (int)MemoryMarshal.Read<ushort>(tex.AsSpan(10)));
        if (width is < 1 or > 1024 || height is < 1 or > 1024) return null;
        var data = new MemoryStream();
        var from = at + size + start;
        for (var i = 0; i < blocks; i++)
        {
            var b = Bytes(from, 16);
            var (packed, plain) = (I(b, 8), I(b, 12));
            if (packed == Raw) data.Write(Bytes(from + 16, plain));
            else using (var z = new DeflateStream(new MemoryStream(Bytes(from + 16, packed)), CompressionMode.Decompress)) z.CopyTo(data);
            from += MemoryMarshal.Read<ushort>(head.AsSpan(24 + levels * 20 + (first + i) * 2));
        }
        return Convert(format, width, height, data.ToArray());
    }

    private static Picture? Convert(int format, int width, int height, byte[] d)
    {
        var n = width * height;
        var o = new byte[n * 4];
        switch (format)
        {
            case 0x1450 when d.Length >= n * 4: // 每色 8 位
                d.AsSpan(0, n * 4).CopyTo(o);
                break;
            case 0x1441 when d.Length >= n * 2: // 每色 5 位，透明 1 位
                for (var i = 0; i < n; i++)
                {
                    var v = MemoryMarshal.Read<ushort>(d.AsSpan(i * 2));
                    static byte Up(int x) => (byte)(x << 3 | x >> 2);
                    (o[i * 4], o[i * 4 + 1], o[i * 4 + 2], o[i * 4 + 3]) = (Up(v & 31), Up(v >> 5 & 31), Up(v >> 10 & 31), (byte)(v >> 15 != 0 ? 255 : 0));
                }
                break;
            case 0x1440 when d.Length >= n * 2: // 每色 4 位
                for (var i = 0; i < n * 2; i++) (o[i * 2], o[i * 2 + 1]) = ((byte)((d[i] & 15) * 17), (byte)((d[i] >> 4) * 17));
                break;
            default: return null;
        }
        return new(width, height, o);
    }

    private static int I(byte[] b, int at) => MemoryMarshal.Read<int>(b.AsSpan(at));

    /// <summary>游戏按路径的 CRC32（结尾不取反）找文件</summary>
    private static uint Hash(string path)
    {
        var c = 0xFFFFFFFFu;
        foreach (var b in Encoding.ASCII.GetBytes(path))
        {
            c ^= b;
            for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? c >> 1 ^ 0xEDB88320u : c >> 1;
        }
        return c;
    }
}
