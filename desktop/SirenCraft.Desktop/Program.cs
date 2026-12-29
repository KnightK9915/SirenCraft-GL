using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Imaging;
using SirenCraft.Solver;

namespace SirenCraft.Desktop;

/// <summary>
/// 不依赖卫月的本地版：读游戏内存，在旁边显示下一步；点图标执行，也可以打开自动操作。执行靠消息钩子，见 SirenCraft.Hook。
///   dotnet SirenCraft.Desktop.dll             正常使用
///   dotnet SirenCraft.Desktop.dll 演示        不进游戏，在模拟的制作里试着点图标、开自动操作
///   dotnet SirenCraft.Desktop.dll 截图 图片   演示到中途，把窗口存成图片后退出；再加游戏路径和一个目录，会把这半局记到那个目录
/// </summary>
internal static partial class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // 用 dotnet 启动会带出一个空的控制台窗口，不需要它
        if (args is not ["截图", ..]) FreeConsole();
        using var only = new Mutex(true, "SirenCraft.Desktop", out var first);
        if (!first && args.Length == 0) { MessageBox.Show("SirenCraft 已经在运行。", "SirenCraft"); return 1; }
        var data = Path.Combine(AppContext.BaseDirectory, "data");
        var service = SolveService.Load(data);
        var settings = Settings.Load();
        // 演示的不是真实制作，不混进真正的记录
        var records = args is ["截图", _, _, var folder] ? folder : args.Length == 0 ? Settings.Records : null;
        var log = records == null ? null : new CraftLog(records, $"单机版 {typeof(Program).Assembly.GetName().Version!.ToString(3)}");
        ISource source = args is ["演示" or "截图", ..] ? new Demo(service) { Plays = args[0] == "截图", Client = args is ["截图", _, var client, ..] ? client : FindClient() } : new GameSource(service, data);
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        app.DispatcherUnhandledException += (_, e) => { MessageBox.Show(e.Exception.ToString(), "SirenCraft 出错"); };
        return app.Run(new HintWindow(service, source, settings, log, args is ["截图", var path, ..] ? path : null) { Icon = BitmapFrame.Create(new Uri("pack://application:,,,/icon.ico")) });
    }

    // 演示时游戏开着就能显示图标，没开就用文字
    private static string? FindClient()
    {
        if (Memory.GameProcess.Running() is not [var id, ..]) return null;
        try { using var game = new Memory.GameProcess(id); return game.Path; }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or ArgumentException) { return null; }
    }

    [LibraryImport("kernel32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool FreeConsole();
}
