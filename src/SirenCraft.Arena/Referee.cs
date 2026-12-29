using System.Diagnostics;
using SirenCraft.Core;

namespace SirenCraft.Arena;

public enum End { Completed, BelowRequirement, Broken, Stuck }

/// <summary>一次制作的结局。</summary>
public readonly record struct GameResult(End End, int Quality, int Progress, int Actions, double AnimationSeconds, double ThinkMs, double SlowestThinkMs)
{
    /// <summary>用了多少次可能失败的技能，其中有几次不在安定下，有几次失败</summary>
    public (int Used, int Uncentered, int Failed) Gambles { get; init; }

    public bool Made => End == End.Completed;
}

public static class Referee
{
    /// <summary>超过这么多次操作视为卡死</summary>
    private const int MaxActions = 200;

    /// <summary>
    /// 让一种打法做 <paramref name="games"/> 次。第 g 次的随机数只由种子、配方和 g 决定，
    /// 所以不同打法面对同一串随机数，可以成对比较；线程数不影响结果。
    /// </summary>
    public static GameResult[] Run(Match match, PolicyInfo policy, int games, ulong seed, int threads, int first = 0)
    {
        var results = new GameResult[games];
        Parallel.For(0, games, new ParallelOptions { MaxDegreeOfParallelism = threads },
            g => results[g] = Play(match, policy.Create(match), GameSeed(seed, match.Recipe.Id, first + g)));
        return results;
    }

    public static ulong GameSeed(ulong seed, int recipe, int game)
    {
        var r = new Rng(seed * 1_000_003 + (ulong)recipe);
        return new Rng(r.NextUInt64() + (ulong)game).NextUInt64();
    }

    public static GameResult Play(Match match, IPolicy policy, ulong gameSeed, Action<CraftAction, bool, CraftState>? trace = null)
    {
        var spec = match.Actual;
        var rng = new Rng(gameSeed);
        var state = Simulator.Initial(spec);
        double seconds = 0, think = 0, slowest = 0;
        var actions = 0;
        (int Used, int Uncentered, int Failed) gambles = default;
        while (!Simulator.IsFinished(spec, state))
        {
            var t = Stopwatch.GetTimestamp();
            var action = policy.Decide(state);
            var ms = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
            think += ms;
            slowest = Math.Max(slowest, ms);
            if (actions >= MaxActions || action == CraftAction.None || Simulator.Check(spec, state, action) != ActionError.None)
                return new(End.Stuck, state.Quality, state.Progress, actions, seconds, think, slowest);

            var chancy = Simulator.SuccessRate(state, action) < 1;
            if (chancy) { gambles.Used++; if (state.Condition != Condition.Centered) gambles.Uncentered++; }
            state = Simulator.Step(spec, state, action, rng.NextDouble(), rng.NextDouble(), out var success);
            if (!success) gambles.Failed++;
            actions++;
            seconds += ActionInfo.Of(action).Seconds;
            policy.Observe(action, success, state);
            trace?.Invoke(action, success, state);
        }
        var end = Simulator.Outcome(spec, state) switch
        {
            CraftOutcome.Completed => End.Completed,
            CraftOutcome.BelowRequirement => End.BelowRequirement,
            _ => End.Broken,
        };
        return new(end, state.Quality, state.Progress, actions, seconds, think, slowest) { Gambles = gambles };
    }
}
