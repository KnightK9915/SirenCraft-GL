using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using SirenCraft.Solver;

namespace SirenCraft.Plugin;

/// <summary>设置窗口里的求解参数：平时选档位，要细调就展开自己填。名字、范围和说明都在 <see cref="Knob"/> 里。</summary>
internal static class TuningPanel
{
    public static void Draw(Settings settings, Action save)
    {
        if (!ImGui.CollapsingHeader(L.T("Tune") + "###tuning")) return;
        Faint(L.T("TuneIntro"));
        foreach (var k in Knob.All)
        {
            var now = k.PresetOf(settings.Tuning);
            string Label(Preset p) => p.Value == k.Default ? L.F("TuneDefault", L.T(p.Name)) : L.T(p.Name);
            ImGui.SetNextItemWidth(Math.Min(245 * ImGuiHelpers.GlobalScale, ImGui.GetContentRegionAvail().X - ImGui.CalcTextSize(L.T(k.Name)).X - 12 * ImGuiHelpers.GlobalScale));
            using (var combo = ImRaii.Combo($"{L.T(k.Name)}##{k.Id}", now == null ? L.F("TuneCustom", Value(k, k.Of(settings.Tuning))) : Label(now)))
            {
                if (combo)
                    foreach (var p in k.Presets)
                    {
                        if (ImGui.Selectable(Label(p), p == now)) Set(settings, k, p.Value, save);
                        if (ImGui.IsItemHovered()) Tip(Note(k, p));
                    }
            }
            if (ImGui.IsItemHovered()) Tip(L.T(k.Id + "Help"));
            Faint(now == null ? L.T(k.Id + "Help") : Note(k, now));
        }

        using (var tree = ImRaii.TreeNode(L.T("TuneManual") + "###manualTuning"))
        {
            if (tree)
                foreach (var k in Knob.All.Where(k => k.Presets.Count > 2))
                {
                    var x = k.Of(settings.Tuning);
                    ImGui.TextUnformatted(L.T(k.Name));
                    ImGui.SetNextItemWidth(190 * ImGuiHelpers.GlobalScale);
                    // 数值看旁边的框，滑块上就不写了
                    if (ImGui.SliderFloat($"##slide{k.Id}", ref x, k.Min, k.Max, "")) settings.Tuning = k.Set(settings.Tuning ?? new(), x);
                    // 拖的时候不停写盘没有意义，松手再存
                    if (ImGui.IsItemDeactivatedAfterEdit()) save();
                    ImGui.SameLine();
                    ImGui.SetNextItemWidth(150 * ImGuiHelpers.GlobalScale);
                    if (ImGui.InputFloat($"{L.T(k.Unit)}##type{k.Id}", ref x, k.Step, k.Step * 10, $"%.{k.Digits}f")) settings.Tuning = k.Set(settings.Tuning ?? new(), x);
                    if (ImGui.IsItemDeactivatedAfterEdit()) save();
                    Faint(L.T(k.Id + "Help") + " " + L.F("TuneRange", Value(k, k.Min), Value(k, k.Max), Value(k, k.Default)));
                }
        }

        using (ImRaii.Disabled(settings.Tuning?.IsDefault() != false))
            if (ImGui.Button(L.T("TuneReset"))) { settings.Tuning = new(); save(); }
    }

    private static void Set(Settings settings, Knob k, float value, Action save)
    {
        settings.Tuning = k.Set(settings.Tuning ?? new(), value);
        save();
    }

    private static string Value(Knob k, float x) => x.ToString("F" + k.Digits) + " " + L.T(k.Unit);
    private static string Note(Knob k, Preset p) => Value(k, p.Value) + "  ·  " + L.T(k.Id + p.Name);

    private static void Tip(string text)
    {
        using var tip = ImRaii.Tooltip();
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + 360 * ImGuiHelpers.GlobalScale);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
    }

    private static void Faint(string text)
    {
        using var color = ImRaii.PushColor(ImGuiCol.Text, ImGui.GetStyle().Colors[(int)ImGuiCol.TextDisabled]);
        ImGui.TextUnformatted(text);
    }
}
