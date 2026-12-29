using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using SirenCraft.Memory;

namespace SirenCraft.Hook;

/// <summary>
/// 替人用技能：用 Windows 消息钩子让游戏加载一个小模块，再发消息叫它调用游戏自己的“使用技能”函数。能不能用由游戏判断，和点热键栏一样。
/// 第一次要用时才挂钩，<see cref="Dispose"/> 时摘掉。只能在同一个线程上用。违反游戏条款，有封号风险。
/// </summary>
public sealed unsafe partial class GameHand(string module, int process, nint window, (int Manager, int Use, int Status) at) : IDisposable
{
    public const string Module = "SirenCraft.Hook.Native.dll";
    private const int GetMessageHook = 3, WaitMs = 300;
    private const int Idle = 0, Waiting = 1, Done = 3;

    // 和 native/hook.c 里的一致
    [StructLayout(LayoutKind.Sequential)]
    private struct Order { public int State, Number; public uint Process, Type, Id, Press, Manager, Use, Status, Result, Reason; }

    private nint _module, _hook;
    private Order* _order;
    private uint _message;

    /// <summary>用不了的原因：没有权限、被拦、游戏没反应。正常时为 null</summary>
    public string? Fault { get; private set; }
    /// <summary>游戏最近一次说“不能用”时的原因编号</summary>
    public uint Reason { get; private set; }

    /// <summary>按找到的地址建立；有哪个没找到就返回 null。</summary>
    public static GameHand? For(GameProcess game, Layout layout, string directory) =>
        layout.Has("ActionManager") && layout.Has("UseAction") && layout.Has("GetActionStatus")
            ? new(Path.Combine(directory, Module), game.Id, game.Window, (layout["ActionManager"], layout["UseAction"], layout["GetActionStatus"])) : null;

    /// <summary>游戏现在允不允许用这个技能</summary>
    public bool Usable(uint id) => Ask(id, false) == 1;

    /// <summary>用一次技能。</summary>
    /// <returns>没用成的原因，用出去了为 null</returns>
    public string? Use(uint id) => Ask(id, true) switch { 1 => null, 2 => "游戏现在不让用这个技能", 3 => "游戏没有接受这个技能", _ => Fault ?? "没有执行" };

    private uint Ask(uint id, bool press)
    {
        Fault = null;
        if (id == 0 || !Attach()) return 0;
        Volatile.Write(ref _order->State, Idle);
        _order->Number++;
        (_order->Process, _order->Type, _order->Id, _order->Press) = ((uint)process, id >= 100000 ? 9u : 1u, id, press ? 1u : 0u);
        (_order->Manager, _order->Use, _order->Status) = ((uint)at.Manager, (uint)at.Use, (uint)at.Status);
        (_order->Result, _order->Reason) = (0, 0);
        Volatile.Write(ref _order->State, Waiting);
        if (!PostMessageW(window, _message, _order->Number, 0)) { var error = Marshal.GetLastPInvokeError(); _order->State = Idle; return Fail("发不出消息", error); }
        var clock = Stopwatch.StartNew();
        while (Volatile.Read(ref _order->State) != Done)
        {
            // 超时就作废：游戏卡住过后不能突然把旧命令执行了。已经在执行的要等它做完
            if (clock.ElapsedMilliseconds > WaitMs && Interlocked.CompareExchange(ref _order->State, Idle, Waiting) == Waiting) return Fail("游戏没有反应，技能没有执行");
            if (clock.ElapsedMilliseconds > 3000) return Fail("游戏卡住了，不确定技能有没有用出去");
            Thread.Sleep(1);
        }
        (Fault, Reason) = (_order->Result == 4 ? "技能函数的位置不对，需要更新本程序" : null, _order->Reason);
        return _order->Result;
    }

    private bool Attach()
    {
        if (_hook != 0) return true;
        if (!File.Exists(module)) { Fail($"缺少 {Module}，可能被杀毒软件隔离了"); return false; }
        if (window == 0) { Fail("还没找到游戏窗口"); return false; }
        try
        {
            if (_module == 0) _module = NativeLibrary.Load(module);
            _order = ((delegate* unmanaged<Order*>)NativeLibrary.GetExport(_module, "SirenOrder"))();
            _message = ((delegate* unmanaged<uint>)NativeLibrary.GetExport(_module, "SirenMessage"))();
            var thread = GetWindowThreadProcessId(window, out var owner);
            if (thread == 0 || owner != process) { Fail("还没找到游戏窗口"); return false; }
            _hook = SetWindowsHookExW(GetMessageHook, NativeLibrary.GetExport(_module, "SirenHook"), _module, thread);
            if (_hook == 0) Fail("挂不上消息钩子", Marshal.GetLastPInvokeError());
        }
        catch (Exception e) when (e is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException) { Fail($"{Module} 加载不了，可能被杀毒软件拦了"); }
        return _hook != 0;
    }

    private uint Fail(string why, int error = 0)
    {
        Fault = error switch { 0 => why, 5 => "没有权限。游戏是用管理员身份运行的，请也用管理员身份打开本程序", _ => $"{why}：{new Win32Exception(error).Message}" };
        return 0;
    }

    public void Dispose()
    {
        if (_hook != 0)
        {
            UnhookWindowsHookEx(_hook);
            // 游戏下次处理消息时才会放掉模块，给它一条空消息
            PostMessageW(window, 0, 0, 0);
            _hook = 0;
        }
        if (_module != 0) NativeLibrary.Free(_module);
        _module = 0;
        _order = null;
    }

    [LibraryImport("user32", SetLastError = true)]
    private static partial nint SetWindowsHookExW(int kind, nint procedure, nint module, uint thread);
    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnhookWindowsHookEx(nint hook);
    [LibraryImport("user32", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessageW(nint window, uint message, nint w, nint l);
    [LibraryImport("user32")]
    private static partial uint GetWindowThreadProcessId(nint window, out int process);
}
