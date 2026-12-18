using System;
using System.IO;
using System.Text.Json.Nodes;

namespace HUDManager.Sharing;

public static class ExpandedBarGeometry
{
    // KamiToolKit's screen overlay cancels the game's global scale. Only resolution and adjustment apply here.
    public static JsonArray Fit(JsonArray sourceBars, HudScreen source, HudScreen target, bool proportions,
        float size, bool preservePositions)
    {
        source.Validate(); target.Validate();
        if (!float.IsFinite(size) || size < .5f || size > 2) throw new InvalidDataException("Invalid size adjustment.");
        var ratio = (proportions ? Math.Min(target.Width / source.Width, target.Height / source.Height) : 1) * size;
        var bars = sourceBars.DeepClone().AsArray();
        foreach (var node in bars)
        {
            var bar = node?.AsObject() ?? throw new InvalidDataException("Invalid expanded hotbar.");
            var position = bar["Position"]?.AsObject() ?? throw new InvalidDataException("Expanded hotbar has no position.");
            var x = position["X"]!.GetValue<float>(); var y = position["Y"]!.GetValue<float>();
            var right = bar["AnchorRight"]?.GetValue<bool>() == true;
            var bottom = bar["AnchorBottom"]?.GetValue<bool>() == true;
            position["X"] = preservePositions ? x / source.Width * target.Width : (right ? target.Width : 0) + (x - (right ? source.Width : 0)) * ratio;
            position["Y"] = preservePositions ? y / source.Height * target.Height : (bottom ? target.Height : 0) + (y - (bottom ? source.Height : 0)) * ratio;
            bar["Scale"] = Math.Clamp(bar["Scale"]!.GetValue<float>() * ratio, .5f, 5f);
            bar["HasCustomPosition"] = true;
        }
        return bars;
    }
}
