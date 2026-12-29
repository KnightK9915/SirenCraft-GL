#nullable disable
using System;
using System.Collections.Generic;
using Artisan.GameData.Character;

namespace Artisan;

/// <summary>代替插件主类。每个线程各用各的设置，不同打法才能同时评测。</summary>
internal static class P
{
    [ThreadStatic] private static Configuration _config;
    public static Configuration Config { get => _config ??= new(); set => _config = value; }
}

/// <summary>代替游戏数据表。</summary>
internal static class GameTables
{
    public static readonly Dictionary<Skills, SirenCraft.Core.ActionInfo> Actions = Build();

    private static Dictionary<Skills, SirenCraft.Core.ActionInfo> Build()
    {
        var d = new Dictionary<Skills, SirenCraft.Core.ActionInfo>();
        foreach (var a in SirenCraft.Core.ActionInfo.All)
            d[(Skills)a.GameId] = a;
        return d;
    }

    public static int Level(this Skills s) => Actions.TryGetValue(s, out var a) ? a.Level : 0;
    public static int StandardCPCost(this Skills s) => Actions.TryGetValue(s, out var a) ? a.CP : 0;
}

/// <summary>代替 HashCode.Combine，跨进程结果不变（FNV-1a）。</summary>
internal static class StableHash
{
    public static int Combine(params object[] values)
    {
        var h = 2166136261u;
        foreach (var v in values)
            h = (h ^ unchecked((uint)(v is bool b ? b ? 1 : 0 : Convert.ToInt32(v)))) * 16777619u;
        return unchecked((int)h);
    }
}
