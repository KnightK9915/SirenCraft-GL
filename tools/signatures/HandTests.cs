using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using SirenCraft.Hook;

namespace SirenCraft.Signatures;

/// <summary>执行技能的测试：对着一个假游戏挂钩、发命令，看技能有没有用对、用错地方或拖到以后才执行。</summary>
public static partial class HandTests
{
    private static int _bad;

    private static void Check(string name, bool ok, string more = "")
    {
        if (!ok) _bad++;
        Console.WriteLine($"{(ok ? "通过" : "失败")}  {name}{(more.Length > 0 ? "：" + more : "")}");
    }

    private sealed class FakeGame : IDisposable
    {
        private readonly Process _process;
        public nint Window { get; }
        public int Id => _process.Id;
        public (int Manager, int Use, int Status) At { get; }

        public FakeGame(string path)
        {
            _process = Process.Start(new ProcessStartInfo(path) { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true })!;
            var f = _process.StandardOutput.ReadLine()!.Split(' ');
            Window = (nint)long.Parse(f[0]);
            int X(int i) => int.Parse(f[i], NumberStyles.HexNumber);
            At = (X(1), X(2), X(3));
        }

        /// <summary>用了几次、问了几次、参数不对几次、线程不对几次、最近的类型和编号、漏给窗口的怪消息几条</summary>
        public int[] Seen() { SendMessageW(Window, 0x8001, 0, 0); return [.. _process.StandardOutput.ReadLine()!.Split(' ').Select(int.Parse)]; }
        public void Hang(int ms) { PostMessageW(Window, 0x8000, ms, 0); Thread.Sleep(50); }
        public bool Loaded { get { _process.Refresh(); return _process.Modules.Cast<ProcessModule>().Any(m => m.ModuleName == GameHand.Module); } }
        public void Kill() { _process.Kill(); _process.WaitForExit(); }
        public void Dispose() { if (!_process.HasExited) Kill(); _process.Dispose(); }
    }

    public static int Run(string module, string fake)
    {
        module = Path.GetFullPath(module);
        using var game = new FakeGame(fake);
        using (var hand = new GameHand(module, game.Id, game.Window, game.At))
        {
            Check("还没用时不进游戏", !game.Loaded);
            var said = hand.Use(100001);
            Check("能工巧匠技能", said == null && game.Seen() is [1, 1, 0, 0, 9, 100001, 0], said ?? string.Join(' ', game.Seen()));
            Check("普通技能", hand.Use(19004) == null && game.Seen() is [2, 2, 0, 0, 1, 19004, 0]);
            Check("只问不用", hand.Usable(100001) && !hand.Usable(9) && hand.Reason == 579 && game.Seen()[0] == 2);
            Check("游戏不让用时不用", hand.Use(9) == "游戏现在不让用这个技能" && game.Seen()[0] == 2);
            Check("游戏拒绝时说明", hand.Use(7) == "游戏没有接受这个技能" && game.Seen()[0] == 3);

            var clock = Stopwatch.StartNew();
            var failed = Enumerable.Range(0, 300).Count(_ => hand.Use(100002) != null);
            Check("连用 300 次一次不多一次不少", failed == 0 && game.Seen()[0] == 303, $"平均 {clock.Elapsed.TotalMilliseconds / 300:0.0} 毫秒");

            game.Hang(1200);
            clock.Restart();
            said = hand.Use(100003);
            Check("游戏卡住时放弃", said != null && clock.ElapsedMilliseconds < 600 && hand.Fault != null, $"{clock.ElapsedMilliseconds} 毫秒，{said}");
            Thread.Sleep(1500);
            Check("作废的命令以后不执行", game.Seen()[0] == 303);
            Check("恢复后能继续", hand.Use(100004) == null && hand.Fault == null && game.Seen()[0] == 304);
            Check("参数和线程一直正确", game.Seen() is [_, _, 0, 0, _, _, 0], string.Join(' ', game.Seen()));
        }
        Thread.Sleep(200);
        Check("摘掉后模块离开游戏", !game.Loaded);

        foreach (var (name, at) in new[] { ("管理器指到代码里", game.At with { Manager = game.At.Use }), ("函数指到数据里", game.At with { Use = game.At.Manager }), ("地址超出游戏", game.At with { Status = 0x7000000 }) })
            using (var hand = new GameHand(module, game.Id, game.Window, at)) Check($"位置不对时不调用（{name}）", hand.Use(100001) != null && hand.Fault != null && game.Seen()[0] == 304, hand.Fault ?? "");

        // 本程序没来得及摘钩就没了：挂钩的线程一结束，系统会自己摘
        var crash = new Thread(() => new GameHand(module, game.Id, game.Window, game.At).Use(100001));
        crash.Start();
        crash.Join();
        PostMessageW(game.Window, 0, 0, 0);
        Thread.Sleep(300);
        Check("意外退出时也会离开游戏", game.Seen()[0] == 305 && !game.Loaded);

        using (var hand = new GameHand(module + ".没有", game.Id, game.Window, game.At)) Check("缺文件时说明", hand.Use(100001) is { } why && why.Contains("缺少"), hand.Fault ?? "");
        using (var hand = new GameHand(module, game.Id, game.Window, game.At))
        {
            hand.Use(100001);
            game.Kill();
            Check("游戏关了不会卡住", hand.Use(100001) is not null, hand.Fault ?? "");
        }
        Console.WriteLine(_bad == 0 ? "全部通过" : $"{_bad} 项失败");
        return _bad;
    }

    [LibraryImport("user32")]
    private static partial nint SendMessageW(nint window, uint message, nint w, nint l);
    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessageW(nint window, uint message, nint w, nint l);
}
