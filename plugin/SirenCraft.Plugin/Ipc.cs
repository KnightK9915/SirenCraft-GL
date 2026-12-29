using System.Text.Json;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using SirenCraft.Solver;

namespace SirenCraft.Plugin;

/// <summary>
/// 给其他插件调用的接口，只用基本类型和 JSON 字符串，对方不需要引用本项目。
/// <see cref="ApiVersion"/> 只在不兼容的改动时增加；JSON 里新增字段不算。
/// </summary>
public sealed class Ipc : IDisposable
{
    public const int ApiVersion = 1;

    private readonly ICallGateProvider<int> _version;
    private readonly ICallGateProvider<bool> _ready;
    private readonly ICallGateProvider<uint, bool> _canSolve;
    private readonly ICallGateProvider<uint> _next;
    private readonly ICallGateProvider<string> _advice;
    private readonly ICallGateProvider<string, string> _solve;
    private readonly ICallGateProvider<string, object> _changed;
    // 建议在主线程更新，别的插件可能在任意线程来取
    private volatile SolveReply? _current;

    public Ipc(IDalamudPluginInterface pi, SolveService service)
    {
        (_version = pi.GetIpcProvider<int>("SirenCraft.ApiVersion")).RegisterFunc(() => ApiVersion);
        (_ready = pi.GetIpcProvider<bool>("SirenCraft.IsReady")).RegisterFunc(() => true);
        (_canSolve = pi.GetIpcProvider<uint, bool>("SirenCraft.CanSolve")).RegisterFunc(id => service.CanSolve((int)id));
        (_next = pi.GetIpcProvider<uint>("SirenCraft.GetNextAction")).RegisterFunc(() => _current?.ActionId ?? 0);
        (_advice = pi.GetIpcProvider<string>("SirenCraft.GetAdvice")).RegisterFunc(() => Text(_current));
        (_solve = pi.GetIpcProvider<string, string>("SirenCraft.Solve")).RegisterFunc(service.Solve);
        _changed = pi.GetIpcProvider<string, object>("SirenCraft.AdviceChanged");
    }

    private static string Text(SolveReply? r) => r == null ? "" : JsonSerializer.Serialize(r, SolveService.Json);

    /// <summary>主线程调用。</summary>
    public void Publish(SolveReply? advice)
    {
        _current = advice;
        if (_changed.SubscriptionCount > 0) _changed.SendMessage(Text(advice));
    }

    public void Dispose()
    {
        _version.UnregisterFunc();
        _ready.UnregisterFunc();
        _canSolve.UnregisterFunc();
        _next.UnregisterFunc();
        _advice.UnregisterFunc();
        _solve.UnregisterFunc();
    }
}
