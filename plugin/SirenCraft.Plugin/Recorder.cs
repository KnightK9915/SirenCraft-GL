using System.Text.Json;
using Dalamud.Plugin.Services;
using SirenCraft.Core;
using SirenCraft.Solver;

namespace SirenCraft.Plugin;

/// <summary>
/// 把每次制作记到本机文件，一行一局，用来核对球色概率、技能耗时和模拟器规则。
/// 不联网，不记角色名、服务器或任何能认出人的内容。
/// </summary>
public sealed class Recorder(string directory, IPluginLog log)
{
    private sealed record Line(DateTime Time, int Recipe, int Level, int Craftsmanship, int Control, int Cp, bool Specialist, bool FromStart, CraftOutcome Outcome, int Quality, int MaxQuality, int Unexplained, int DelineationsBefore, int DelineationsAfter, bool Auto, IReadOnlyList<LiveStep> Steps);

    private readonly Lock _gate = new();
    public string Directory { get; } = directory;
    /// <summary>普通配方里随机抽出的球色：总数和高品质次数，90 级以上配方单独算</summary>
    public (int Total, int Good) High { get; private set; }
    public (int Total, int Good) Low { get; private set; }
    public int Crafts { get; private set; }

    /// <summary>读回以前的记录做统计。</summary>
    public void Load(GameData data)
    {
        if (!System.IO.Directory.Exists(Directory)) return;
        foreach (var file in System.IO.Directory.GetFiles(Directory, "*.jsonl"))
            foreach (var text in File.ReadLines(file))
                try { if (JsonSerializer.Deserialize<Line>(text, SolveService.Json) is { } x) Count(data, x); }
                catch (JsonException) { } // 写到一半断电之类的坏行，跳过
    }

    public void Save(GameData data, LiveCraft live, CraftOutcome outcome, bool auto)
    {
        if (live.Who is not { } who || live.Steps.Count == 0) return;
        var line = new Line(DateTime.UtcNow, who.Recipe, who.Level, who.Craftsmanship, who.Control, who.Cp, who.Specialist, live.FromStart, outcome, live.State.Quality, live.Spec!.MaxQuality, live.Unexplained, live.Delineations.Start, live.Delineations.Now, auto, [.. live.Steps]);
        Count(data, line);
        var text = JsonSerializer.Serialize(line, SolveService.Json) + "\n";
        Task.Run(() =>
        {
            try
            {
                lock (_gate)
                {
                    System.IO.Directory.CreateDirectory(Directory);
                    File.AppendAllText(Path.Combine(Directory, $"{line.Time:yyyy-MM}.jsonl"), text);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { log.Warning(e, "制作记录没有写成"); }
        });
    }

    private void Count(GameData data, Line x)
    {
        lock (_gate)
        {
            Crafts++;
            if (!data.Recipes.TryGetValue(x.Recipe, out var r) || r.ExpertFlag) return;
            // 高品质、最高品质之后的球色是固定的，只数真正抽出来的
            var drawn = x.Steps.Where(s => s.Drawn && s.Action != CraftAction.None).ToArray();
            var good = drawn.Count(s => s.Next == Core.Condition.Good);
            if (data.RecipeLevels[r.RecipeLevel].Level >= 90) High = (High.Total + drawn.Length, High.Good + good);
            else Low = (Low.Total + drawn.Length, Low.Good + good);
        }
    }
}
