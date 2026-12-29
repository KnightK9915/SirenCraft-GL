using SirenCraft.Core;

namespace SirenCraft.Solver;

/// <summary>
/// 决定现在该不该替人按下一个技能。只按当前这一步的建议，每步按一次；情况不对就停下，交还给人。
/// 不依赖游戏，真正的按键由调用处完成。
/// </summary>
public sealed class AutoPilot
{
    /// <summary>按了这么久没动静才重按，也是技能一直不可用时的等待上限</summary>
    private const int RetryMs = 3000;
    private const int MaxTries = 3;

    private int _pressed = -1, _tries, _unexplained = -1, _readyStep = -1;
    private long _pressedAt, _blockedFrom, _readyAt;

    /// <summary>上一个技能做完、可以按下一个之后，再等多少毫秒才按</summary>
    public int IntervalMs { get; set; }

    /// <summary>停下来的原因，正常时为 null。换一次制作或重新打开开关后清除。</summary>
    public string? Stopped { get; private set; }

    public void Reset() => (_pressed, _tries, _unexplained, _readyStep, _pressedAt, _blockedFrom, _readyAt, Stopped) = (-1, 0, -1, -1, 0, 0, 0, null);

    /// <param name="usable">游戏现在允不允许用这个技能</param>
    /// <returns>现在要按的技能，None 表示不按</returns>
    public CraftAction Next(LiveCraft live, long now, Func<CraftAction, bool> usable)
    {
        if (live.Spec == null) { Reset(); return CraftAction.None; }
        if (Stopped != null) return CraftAction.None;
        // 打开开关之前没认出来的不算
        if (_unexplained < 0) _unexplained = live.Unexplained;
        if (live.DataMismatch) Stopped = "配方数据和游戏对不上";
        else if (live.Unexplained > _unexplained) Stopped = "有一步没认出来";
        if (Stopped != null || live.Waiting || live.Advice is not { Ok: true } advice) return CraftAction.None;

        var step = live.Steps.Count;
        if (_readyStep != step) (_readyStep, _readyAt) = (step, now);
        if (now - _readyAt < IntervalMs) return CraftAction.None;
        if (_pressed == step)
        {
            if (now - _pressedAt < RetryMs) return CraftAction.None;
            if (_tries >= MaxTries) { Stopped = $"按了 {MaxTries} 次“{advice.Name}”都没有反应"; return CraftAction.None; }
        }
        else _tries = 0;
        if (!usable(advice.Action))
        {
            if (_blockedFrom == 0) _blockedFrom = now;
            else if (now - _blockedFrom >= RetryMs) Stopped = $"游戏不让用“{advice.Name}”";
            return CraftAction.None;
        }
        (_pressed, _pressedAt, _blockedFrom, _tries) = (step, now, 0, _tries + 1);
        return advice.Action;
    }
}
