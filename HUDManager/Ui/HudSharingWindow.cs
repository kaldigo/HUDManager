using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using HUDManager.Sharing;

namespace HUDManager.Ui;

/// <summary>Conversion is staged here; saving creates a new layout and never writes a live HUD slot.</summary>
public sealed class HudSharingWindow : Window
{
    private readonly LayoutSharing sharing;
    private HudShare? imported;
    private string original = "";
    private string name = "Shared HUD";
    private string? message;
    private int sourceWidth = 2560, sourceHeight = 1440, sourcePercent = 100;
    private bool sourceConfirmed;
    private float size = 1;
    private bool preservePositions = true;
    private bool keepInside;
    private bool includeBars = true;

    public HudSharingWindow(Plugin plugin) : base("Convert imported HUD###HudManagerSharing")
    {
        sharing = new LayoutSharing(plugin);
        Size = new Vector2(700, 650);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(480, 430), MaximumSize = new Vector2(float.MaxValue) };
    }

    public void BeginImport(string text, string layoutName)
    {
        // Stage only. If validation fails, the caller reports the error without modifying configuration.
        var parsed = HudSharing.Import(text);
        original = text; imported = parsed; name = layoutName;
        size = 1; preservePositions = true; keepInside = false; includeBars = true;
        sourceConfirmed = parsed.Source is not null;
        message = null;
        IsOpen = true;
    }

    public override void Draw()
    {
        if (imported is null) return;
        var target = LayoutSharing.CurrentScreen();
        ImGui.TextWrapped($"This screen: {target.Width:0} × {target.Height:0}, in-game UI scale {target.UiScale * 100:0}%.");
        if (imported.Source is { } source)
            ImGui.TextWrapped($"Sender: {source.Width:0} × {source.Height:0}, in-game UI scale {source.UiScale * 100:0}%. Sizes will reproduce the sender's proportions.");
        else
        {
            ImGui.TextWrapped("This older export has no screen information. Enter the sender's original game resolution and in-game UI scale. Windows scaling is separate.");
            ImGui.SetNextItemWidth(120); ImGui.InputInt("Sender width", ref sourceWidth);
            ImGui.SetNextItemWidth(120); ImGui.InputInt("Sender height", ref sourceHeight);
            ImGui.SetNextItemWidth(120); ImGui.InputInt("Sender UI scale (%)", ref sourcePercent);
            ImGui.Checkbox("These are the sender's original settings", ref sourceConfirmed);
        }
        ImGui.InputText("Layout name", ref name, 100);
        ImGui.SliderFloat("Size adjustment", ref size, .5f, 2, "%.2fx");
        ImGui.Checkbox("Keep imported positions (adjust sizes only)", ref preservePositions);
        ImGui.Checkbox("Keep visible elements inside the screen", ref keepInside);
        if (imported.ExpandedHotbars is { Count: > 0 } bars)
        {
            ImGui.Checkbox($"Also import {bars.Count} Expanded Hotbars Plus bars", ref includeBars);
            ImGui.TextWrapped("Extra bars use their own overlay scaling. Imported copies start disabled so their actions, extras, conditions and keybinds can be reviewed before enabling them. Existing bars are preserved.");
        }
        if (message is not null) ImGui.TextWrapped(message);
        if (!sourceConfirmed) return;
        try
        {
            var sourceScreen = imported.Source ?? new HudScreen(sourceWidth, sourceHeight, sourcePercent / 100f);
            var fit = HudSharing.Fit(imported with { Source = sourceScreen }, target, true, size, keepInside, preservePositions);
            ImGui.TextWrapped($"{fit.Elements.Count} elements; {fit.LimitedScales} at size limits; {fit.MovedInside} moved inside the screen.");
            DrawPreview(fit.Elements, target);
            ImGui.TextWrapped("Boxes show element bounds. Job gauges and combined/split target displays may share space intentionally. Lower Size adjustment if elements still overlap; shared positions stay fixed by default.");
            if (ImGui.Button("Import converted layout"))
            {
                var expanded = includeBars && imported.ExpandedHotbars is not null
                    ? ExpandedBarGeometry.Fit(imported.ExpandedHotbars, sourceScreen, target, true, size, preservePositions) : null;
                var count = sharing.Import(original, name, fit, expanded);
                message = $"Imported a new HUD layout and {count} extra bars. Select and apply the layout in HUD Manager as usual.";
                imported = null;
                IsOpen = false;
            }
            ImGui.SameLine();
            if (ImGui.Button("Cancel")) { imported = null; IsOpen = false; }
        }
        catch (Exception ex) { ImGui.TextWrapped(ex.Message); }
    }

    private static void DrawPreview(List<HudElement> elements, HudScreen screen)
    {
        var width = Math.Max(100, ImGui.GetContentRegionAvail().X);
        var height = Math.Min(260, width * screen.Height / screen.Width);
        width = height * screen.Width / screen.Height;
        var origin = ImGui.GetCursorScreenPos();
        var bounds = new Vector2(width, height);
        ImGui.InvisibleButton("##hudPreview", bounds);
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(origin, origin + bounds, 0xFF202020);
        draw.PushClipRect(origin, origin + bounds, true);
        var hovered = ImGui.IsItemHovered(); var mouse = ImGui.GetIO().MousePos;
        string? label = null;
        foreach (var e in elements)
        {
            if (e.Visibility == 0 || e.Opacity == 0 || e.Width == 0 || e.Height == 0) continue;
            var extent = new Vector2(e.Width, e.Height) * e.Scale * screen.UiScale * (width / screen.Width);
            var pos = origin + new Vector2(e.X * width / 100, e.Y * height / 100) -
                extent * new Vector2(e.MeasuredFrom % 3 * .5f, e.MeasuredFrom / 3 * .5f);
            draw.AddRect(pos, pos + extent, 0xFF66CC88);
            if (hovered && mouse.X >= pos.X && mouse.Y >= pos.Y && mouse.X <= pos.X + extent.X && mouse.Y <= pos.Y + extent.Y)
                label = $"{e.Name}: {e.Scale * 100:0}% element size";
        }
        draw.PopClipRect();
        if (label is not null) ImGui.SetTooltip(label);
    }
}
