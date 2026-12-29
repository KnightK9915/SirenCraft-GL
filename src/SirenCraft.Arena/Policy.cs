using SirenCraft.Core;

namespace SirenCraft.Arena;

/// <summary>一次评测的固定条件：谁来做、做什么。</summary>
public sealed record Match(GameData Data, Recipe Recipe, Crafter Crafter, CraftSpec Spec)
{
    public static Match Create(GameData data, Recipe recipe, Crafter crafter, RuleOptions? rules = null)
        => new(data, recipe, crafter, CraftFactory.Create(data, recipe, crafter, null, rules));

    /// <summary>实际开局用的参数，默认与打法看到的 <see cref="Spec"/> 相同；换成别的球色概率就能测"以为的概率不准"时的表现。</summary>
    public CraftSpec Actual { get; init; } = Spec;

    /// <summary>
    /// 满分线：有必要品质的取必要品质，收藏品取最高档，能出 HQ 的取满品质；都没有的为 0，做完就算满分。
    /// </summary>
    public int GoalQuality => Spec.Goal(Recipe);

    public string GoalName => Recipe.RequiredQuality > 0 ? "必要品质" : Recipe.Collectable ? "最高档" : Recipe.CanHq ? "满品质" : "做完";
}

/// <summary>一种打法。每次制作新建一个实例，可以自带记忆；不会被多个线程同时调用。</summary>
public interface IPolicy
{
    /// <summary>实际选用的求解器，写进结果表</summary>
    string SolverName => "";

    /// <summary>给出下一个技能；返回 <see cref="CraftAction.None"/> 表示没有主意，这次制作按失败算。</summary>
    CraftAction Decide(in CraftState state);

    /// <summary>技能执行之后告知结果。</summary>
    void Observe(CraftAction action, bool success, in CraftState next) { }
}

public sealed record PolicyInfo(string Id, string Name, Func<Match, IPolicy> Create);

/// <summary>按顺序执行固定手法，用来核对评测场本身。</summary>
public sealed class FixedPolicy(IReadOnlyList<CraftAction> actions) : IPolicy
{
    private int _i;
    public CraftAction Decide(in CraftState state) => _i < actions.Count ? actions[_i++] : CraftAction.None;
}
