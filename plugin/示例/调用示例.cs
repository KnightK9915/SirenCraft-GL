// 别的插件怎样调用 SirenCraft。不需要引用任何 DLL，复制这个类就能用。
// 完整的字段在 src/SirenCraft.Solver/SolveService.cs 的 SolveRequest 和 SolveReply。
using System;
using System.Text.Json;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Ipc.Exceptions;

public sealed class SirenCraftClient : IDisposable
{
    private readonly ICallGateSubscriber<int> _version;
    private readonly ICallGateSubscriber<uint> _next;
    private readonly ICallGateSubscriber<string, string> _solve;
    private readonly ICallGateSubscriber<string, object> _changed;
    private readonly Action<string> _onChanged;

    /// <param name="onAdvice">当前制作的建议有变化时收到 JSON；空字符串表示暂时没有建议</param>
    public SirenCraftClient(IDalamudPluginInterface pi, Action<string> onAdvice)
    {
        _version = pi.GetIpcSubscriber<int>("SirenCraft.ApiVersion");
        _next = pi.GetIpcSubscriber<uint>("SirenCraft.GetNextAction");
        _solve = pi.GetIpcSubscriber<string, string>("SirenCraft.Solve");
        _changed = pi.GetIpcSubscriber<string, object>("SirenCraft.AdviceChanged");
        _changed.Subscribe(_onChanged = onAdvice);
    }

    /// <summary>SirenCraft 没装、没启用或版本不合时为 false。</summary>
    public bool Available
    {
        get { try { return _version.InvokeFunc() == 1; } catch (IpcError) { return false; } }
    }

    /// <summary>正在进行的制作下一步该用的技能编号，0 表示暂时没有建议。</summary>
    public uint NextAction() => _next.InvokeFunc();

    /// <summary>自己给出配方和人物属性来求解，不要求正在制作。可以在后台线程调用。</summary>
    public (uint ActionId, string Name, double Chance)? FirstMove(int recipe, int craftsmanship, int control, int cp, int level)
    {
        var reply = _solve.InvokeFunc(JsonSerializer.Serialize(new { recipe, craftsmanship, control, cp, level }));
        using var json = JsonDocument.Parse(reply);
        var x = json.RootElement;
        return x.GetProperty("ok").GetBoolean() ? (x.GetProperty("actionId").GetUInt32(), x.GetProperty("name").GetString()!, x.GetProperty("chance").GetDouble()) : null;
    }

    public void Dispose() => _changed.Unsubscribe(_onChanged);
}
