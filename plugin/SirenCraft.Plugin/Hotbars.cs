using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using SirenCraft.Core;
using static FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureHotbarModule;

namespace SirenCraft.Plugin;

/// <summary>在热键栏上给建议的技能画一个框。只是盖在画面上，不改动游戏界面。</summary>
public sealed unsafe class Hotbars(IGameGui gui, GameData data)
{
    private static readonly string[] Bars = ["_ActionBar", .. Enumerable.Range(1, 9).Select(i => $"_ActionBar0{i}"), "_ActionCross"];

    public void Highlight(CraftAction wanted)
    {
        var module = RaptureHotbarModule.Instance();
        if (module == null) return;
        foreach (var name in Bars)
        {
            var bar = (AddonActionBarBase*)gui.GetAddonByName(name).Address;
            if (bar == null || !bar->AtkUnitBase.IsVisible || bar->RaptureHotbarId >= module->Hotbars.Length) continue;
            var slots = module->Hotbars[bar->RaptureHotbarId].Slots;
            for (var i = 0; i < Math.Min((int)bar->SlotCount, slots.Length) && i < bar->ActionBarSlotVector.LongCount; i++)
            {
                ref var slot = ref slots[i];
                if (slot.CommandType is not (HotbarSlotType.Action or HotbarSlotType.CraftAction)) continue;
                if (data.ActionOf(slot.CommandId) != wanted && data.ActionOf(slot.ApparentActionId) != wanted) continue;
                var icon = bar->ActionBarSlotVector[i].Icon;
                if (icon == null) continue;
                var node = &icon->AtkResNode;
                var at = new Vector2(node->ScreenX, node->ScreenY);
                var size = new Vector2(node->Width, node->Height) * bar->AtkUnitBase.Scale;
                ImGui.GetForegroundDrawList().AddRect(at, at + size, ImGui.GetColorU32(new Vector4(1f, 0.82f, 0.25f, 0.95f)), 4, ImDrawFlags.None, 3);
            }
        }
    }
}
