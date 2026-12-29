using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace SirenCraft.Memory;

/// <summary>能读的一片内存。测试时换成假的。</summary>
public interface IMemory
{
    nint Base { get; }
    bool Read(nint address, Span<byte> into);
}

public static class MemoryExtensions
{
    public static bool Read<T>(this IMemory m, nint address, out T value) where T : unmanaged
    {
        value = default;
        return m.Read(address, MemoryMarshal.AsBytes(new Span<T>(ref value)));
    }

    public static nint Pointer(this IMemory m, nint address) => m.Read(address, out nint p) ? p : 0;
}

/// <summary>
/// 运行中的游戏，只能读。打开时只申请“读内存”和“查询基本信息”两项权限，系统会拒绝任何写入；这里也没有写入、注入或按键的代码。执行技能在另一个项目 SirenCraft.Hook 里。
/// </summary>
public sealed unsafe partial class GameProcess : IMemory, IDisposable
{
    private const uint ReadMemory = 0x0010, QueryLimited = 0x1000;
    private readonly SafeProcessHandle _handle;

    public int Id { get; }
    public string Path { get; }
    public nint Base { get; }
    public nint Window { get; private set; }

    public GameProcess(int id)
    {
        using var p = Process.GetProcessById(id);
        var module = p.MainModule ?? throw new InvalidOperationException("看不到游戏的主模块");
        (Id, Path, Base, Window) = (id, module.FileName, module.BaseAddress, p.MainWindowHandle);
        _handle = OpenProcess(ReadMemory | QueryLimited, false, id);
        if (_handle.IsInvalid) throw new Win32Exception();
    }

    /// <summary>正在运行的客户端</summary>
    public static int[] Running()
    {
        var all = Process.GetProcessesByName("ffxiv_dx11");
        try { return [.. all.Select(p => p.Id).Order()]; }
        finally { foreach (var p in all) p.Dispose(); }
    }

    public bool Alive => GetExitCodeProcess(_handle, out var code) && code == 259;

    public bool Read(nint address, Span<byte> into)
    {
        if (address is < 0x10000 || into.IsEmpty) return false;
        fixed (byte* p = into) return ReadProcessMemory(_handle, address, p, (nuint)into.Length, out var n) && n == (nuint)into.Length;
    }

    public void Dispose() => _handle.Dispose();

    [LibraryImport("kernel32", SetLastError = true)]
    private static partial SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int id);
    [LibraryImport("kernel32", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ReadProcessMemory(SafeProcessHandle process, nint address, byte* buffer, nuint size, out nuint read);
    [LibraryImport("kernel32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetExitCodeProcess(SafeProcessHandle process, out uint code);
}
