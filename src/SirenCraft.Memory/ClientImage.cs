using System.Buffers.Binary;
using System.Reflection.PortableExecutable;

namespace SirenCraft.Memory;

/// <summary>磁盘上的客户端文件。只读文件，不碰游戏进程；地址都是相对模块基址的偏移。</summary>
public sealed class ClientImage
{
    private readonly byte[] _file;
    private readonly int _codeStart, _codeSize;
    private readonly long _base;
    private readonly (int Address, int Size, int File)[] _sections;

    /// <summary>代码段在内存里的起点</summary>
    public int CodeAddress { get; }
    public int ImageSize { get; }
    public ReadOnlySpan<byte> Code => _file.AsSpan(_codeStart, _codeSize);
    public ReadOnlyMemory<byte> CodeMemory => _file.AsMemory(_codeStart, _codeSize);
    /// <summary>每个函数的起止</summary>
    public IReadOnlyList<(int Start, int End)> Functions { get; }

    public ClientImage(string path) : this(File.ReadAllBytes(path)) { }

    public ClientImage(byte[] file)
    {
        _file = file;
        using var pe = new PEReader(new MemoryStream(file, false));
        var text = pe.PEHeaders.SectionHeaders.FirstOrDefault(s => s.Name == ".text");
        if (text.SizeOfRawData == 0 || pe.PEHeaders.PEHeader is not { Magic: PEMagic.PE32Plus } header) throw new InvalidDataException("不是可以识别的 64 位客户端");
        _base = (long)header.ImageBase;
        _sections = [.. pe.PEHeaders.SectionHeaders.Select(s => (s.VirtualAddress, s.SizeOfRawData, s.PointerToRawData))];
        (CodeAddress, ImageSize) = (text.VirtualAddress, header.SizeOfImage);
        (_codeStart, _codeSize) = (text.PointerToRawData, Math.Min(text.SizeOfRawData, text.VirtualSize));
        var table = pe.PEHeaders.SectionHeaders.FirstOrDefault(s => s.Name == ".pdata");
        var rows = _file.AsSpan(table.PointerToRawData, Math.Min(table.SizeOfRawData, table.VirtualSize));
        var functions = new List<(int, int)>(rows.Length / 12);
        for (var i = 0; i + 12 <= rows.Length; i += 12)
        {
            var (a, b) = (BinaryPrimitives.ReadInt32LittleEndian(rows[i..]), BinaryPrimitives.ReadInt32LittleEndian(rows[(i + 4)..]));
            if (a >= CodeAddress && b > a && b <= CodeAddress + _codeSize) functions.Add((a, b));
        }
        Functions = functions;
    }

    /// <summary>文件里某个地址存着的指针，换算成相对基址的偏移；不是指针就返回 0。</summary>
    public int Pointer(int address)
    {
        foreach (var (start, size, at) in _sections)
        {
            if (address < start || address + 8 > start + size) continue;
            var v = BinaryPrimitives.ReadInt64LittleEndian(_file.AsSpan(at + address - start)) - _base;
            return v > 0 && v < ImageSize ? (int)v : 0;
        }
        return 0;
    }
}
