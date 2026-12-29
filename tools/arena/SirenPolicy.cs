using SirenCraft.Arena;
using SirenCraft.Core;
using SirenCraft.Solver;

namespace SirenCraft.ArenaTool;

/// <summary>我们自己的打法，和插件用的是同一个 <see cref="Advisor"/>。</summary>
public sealed class SirenPolicy(Advisor advisor, bool blind) : IPolicy
{
    // blind：把"强韧"当成"结实"，用来和看不见强韧的对手公平比较
    public CraftAction Decide(in CraftState state)
        => advisor.Decide(blind && state.Condition == Condition.Robust ? state with { Condition = Condition.Sturdy } : state);

    public static Func<Match, IPolicy> Factory(Func<string> directory, int depth, bool blind = false, float timePrice = Planner.UsualTimePrice, bool topOnly = false, float? ladderBelow = null, int inner = 2)
    {
        Planner? planner = null;
        var gate = new Lock();
        return m =>
        {
            lock (gate) planner ??= new(ValueNet.Load(Path.Combine(directory(), "expert.net"))) { TimePrice = timePrice, Inner = inner };
            return new SirenPolicy(ladderBelow is { } x ? new(planner, m.Recipe, m.Spec, m.GoalQuality, depth, topOnly, x) : new(planner, m.Recipe, m.Spec, m.GoalQuality, depth, topOnly), blind);
        };
    }
}
