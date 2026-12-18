using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Dalamud.Bindings.ImGui;
using FFXIVClientStructs.FFXIV.Component.GUI;
using HUDManager.Configuration;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace HUDManager.Sharing;

public sealed class LayoutSharing(Plugin plugin)
{
    public static unsafe HudScreen CurrentScreen()
    {
        var display = ImGui.GetIO().DisplaySize;
        var screen = new HudScreen(display.X, display.Y, AtkUnitBase.GetGlobalUIScale());
        screen.Validate();
        return screen;
    }

    public bool HasExpandedHotbars
    {
        get
        {
            try { return plugin.Interface.GetIpcSubscriber<int>("ExpandedHotbarsPlus.Sharing.Version").InvokeFunc() == 1; }
            catch { return false; }
        }
    }

    public string Export(Guid id, bool includeBars)
    {
        var effective = plugin.Hud.GetEffectiveLayout(id) ?? throw new InvalidOperationException("No HUD layout selected.");
        var copy = new SavedLayout(effective) { Name = string.Empty, Parent = Guid.Empty };
        var root = JObject.FromObject(copy);
        var screen = CurrentScreen();
        var metadata = new JObject {
            ["Version"] = 1,
            ["Source"] = new JObject { ["Width"] = screen.Width, ["Height"] = screen.Height, ["UiScale"] = screen.UiScale },
        };
        if (includeBars)
        {
            if (!HasExpandedHotbars) throw new InvalidOperationException("Load Expanded Hotbars Plus with the sharing bridge to include its bars.");
            metadata["ExpandedHotbars"] = JArray.Parse(plugin.Interface.GetIpcSubscriber<string>("ExpandedHotbarsPlus.Sharing.Export.v1").InvokeFunc());
        }
        root["Sharing"] = metadata;
        var text = root.ToString(Formatting.None);
        HudSharing.Import(text); // validate before placing it on the clipboard
        return text;
    }

    public void ValidateBars(JsonArray bars)
    {
        if (!HasExpandedHotbars) throw new InvalidOperationException("Expanded Hotbars Plus needs its sharing bridge to import these bars.");
        if (!plugin.Interface.GetIpcSubscriber<string, bool>("ExpandedHotbarsPlus.Sharing.Validate.v1").InvokeFunc(bars.ToJsonString()))
            throw new InvalidDataException("Expanded Hotbars Plus rejected the supplied bars.");
    }

    public int Import(string original, string name, HudFit fit, JsonArray? bars)
    {
        if (bars is { Count: > 0 }) ValidateBars(bars);
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100) throw new InvalidDataException("Enter a layout name of 1–100 characters.");
        var saved = JsonConvert.DeserializeObject<SavedLayout>(original, new JsonSerializerSettings { TypeNameHandling = TypeNameHandling.None })
            ?? throw new InvalidDataException("Invalid saved HUD layout.");
        var changes = fit.Elements.ToDictionary(e => e.Id);
        foreach (var element in saved.Elements.Values)
        {
            if (!changes.TryGetValue((uint)element.Id, out var updated)) continue;
            // Preserve visibility, options, windows and external elements from the original export.
            element.X = updated.X; element.Y = updated.Y; element.Scale = updated.Scale;
        }
        var originalName = name;
        for (var n = 2; plugin.Config.Layouts.Values.Any(l => l.Name == name); n++) name = originalName + " (" + n + ")";
        saved.Name = name;
        saved.Parent = Guid.Empty;
        var id = Guid.NewGuid();
        plugin.Config.Layouts[id] = saved;
        try { plugin.Config.Save(); }
        catch { plugin.Config.Layouts.Remove(id); throw; }
        plugin.WindowManager.Settings.SelectedLayout = id;
        if (bars is { Count: > 0 })
        {
            try
            {
                var result = plugin.Interface.GetIpcSubscriber<string, string>("ExpandedHotbarsPlus.Sharing.Import.v1").InvokeFunc(bars.ToJsonString());
                return JsonNode.Parse(result)?.AsArray().Count ?? 0;
            }
            catch (Exception ex) { throw new InvalidOperationException("HUD layout was saved as '" + name + "', but expanded bars were not imported: " + ex.Message, ex); }
        }
        return 0;
    }

}
