using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace HUDManager.Sharing;

public sealed record HudScreen(float Width, float Height, float UiScale)
{
    public void Validate()
    {
        if (!float.IsFinite(Width) || !float.IsFinite(Height) || !float.IsFinite(UiScale) ||
            Width < 320 || Width > 32768 || Height < 240 || Height > 32768 || UiScale < .5f || UiScale > 4)
            throw new InvalidDataException("Invalid source resolution or in-game UI scale.");
    }
}

public sealed record HudElement(uint Id, string Name, uint Enabled, float X, float Y, float Scale,
    ushort Width, ushort Height, byte MeasuredFrom, byte Visibility, byte Opacity, uint Options);
public sealed record HudShare(int Version, HudScreen? Source, List<HudElement> Elements)
{
    public JsonArray? ExpandedHotbars { get; init; }
}
public sealed record HudFit(List<HudElement> Elements, int LimitedScales, int MovedInside);

/// <summary>Portable layout geometry only: no character identity, pointers, or native file bytes.</summary>
public static class HudSharing
{
    public const int MaximumTextLength = 1_000_000;
    private static readonly JsonSerializerOptions JsonOptions = new() { MaxDepth = 32 };

    public static string Export(HudShare share)
    {
        Validate(share);
        if (share.Source is null) throw new InvalidDataException("Capture source resolution before sharing.");
        var text = JsonSerializer.Serialize(share, JsonOptions);
        if (text.Length > MaximumTextLength) throw new InvalidDataException("Shared setup is too large; share fewer expanded hotbars.");
        return text;
    }

    public static HudShare Import(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaximumTextLength)
            throw new InvalidDataException("Clipboard must contain a layout smaller than 1 MB.");
        var root = JsonNode.Parse(text, documentOptions: new JsonDocumentOptions { MaxDepth = 32 })?.AsObject()
            ?? throw new InvalidDataException("Clipboard does not contain a HUD layout.");
        HudShare share;
        if (root.ContainsKey("Version"))
            share = root.Deserialize<HudShare>(JsonOptions) ?? throw new InvalidDataException("Empty shared layout.");
        else
        {
            // HUD Manager clipboard format. Type annotations are data, never runtime type names.
            if (root["Parent"] is JsonValue parent && parent.GetValue<string>() != Guid.Empty.ToString())
                throw new InvalidDataException("This layout needs its parent. Switch to it and capture the live HUD instead.");
            var elements = root["Elements"]?.AsObject() ?? throw new InvalidDataException("No HUD elements found.");
            var result = new List<HudElement>();
            foreach (var (name, node) in elements)
            {
                if (name == "$type") continue;
                if (result.Count >= 256) throw new InvalidDataException("Too many HUD elements.");
                var e = node?.AsObject() ?? throw new InvalidDataException("Invalid HUD element.");
                var options = e["Options"];
                if (options is JsonObject wrapped) options = wrapped["$value"];
                var bytes = Convert.FromBase64String(options?.GetValue<string>() ?? "AAAAAA==");
                if (bytes.Length != 4) throw new InvalidDataException("Invalid HUD element options.");
                result.Add(new HudElement(e["Id"]!.GetValue<uint>(), name, e["Enabled"]?.GetValue<uint>() ?? 63,
                    e["X"]!.GetValue<float>(), e["Y"]!.GetValue<float>(), e["Scale"]!.GetValue<float>(),
                    e["Width"]!.GetValue<ushort>(), e["Height"]!.GetValue<ushort>(), e["MeasuredFrom"]!.GetValue<byte>(),
                    e["Visibility"]!.GetValue<byte>(), e["Opacity"]!.GetValue<byte>(),
                    System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(bytes)));
            }
            var metadata = root["Sharing"];
            if (metadata is not null && metadata["Version"]?.GetValue<int>() != 1)
                throw new InvalidDataException("Unsupported HUD sharing metadata version.");
            share = new HudShare(1, metadata?["Source"]?.Deserialize<HudScreen>(JsonOptions), result)
            {
                ExpandedHotbars = metadata?["ExpandedHotbars"]?.DeepClone().AsArray(),
            };
        }
        Validate(share);
        return share;
    }

    public static void Validate(HudShare share)
    {
        if (share.Version != 1) throw new InvalidDataException("Unsupported HUD sharing version.");
        share.Source?.Validate();
        if (share.ExpandedHotbars is { Count: > 64 }) throw new InvalidDataException("Share at most 64 expanded hotbars at once.");
        if (share.Elements is null || share.Elements.Count is < 1 or > 256)
            throw new InvalidDataException("A shared layout must contain 1–256 elements.");
        var ids = new HashSet<uint>();
        foreach (var e in share.Elements)
        {
            if (e is null || e.Id == 0 || !ids.Add(e.Id) || string.IsNullOrEmpty(e.Name) || e.Name.Length > 128 ||
                (e.Enabled & ~63u) != 0 || e.MeasuredFrom > 8 || e.Visibility > 3 ||
                !float.IsFinite(e.X) || !float.IsFinite(e.Y) || !float.IsFinite(e.Scale) ||
                Math.Abs(e.X) > 1000 || Math.Abs(e.Y) > 1000 || e.Scale < .1f || e.Scale > 10 ||
                e.Width > 8192 || e.Height > 8192)
                throw new InvalidDataException("Invalid or duplicate HUD element.");
        }
    }

    public static HudFit Fit(HudShare share, HudScreen target, bool matchProportions, float size, bool keepInside,
        bool preservePositions = true)
    {
        Validate(share);
        var source = share.Source ?? throw new InvalidDataException("Enter the original resolution and UI scale first.");
        target.Validate();
        if (!float.IsFinite(size) || size < .5f || size > 2) throw new InvalidDataException("Invalid size adjustment.");
        var ratio = (matchProportions ? Math.Min(target.Width / source.Width, target.Height / source.Height) : 1) * size;
        var scaleRatio = ratio * source.UiScale / target.UiScale;
        var limited = 0;
        var moved = 0;
        var elements = new List<HudElement>();
        foreach (var e in share.Elements)
        {
            var ax = e.MeasuredFrom % 3 * .5f;
            var ay = e.MeasuredFrom / 3 * .5f;
            var wanted = e.Scale * scaleRatio;
            var scale = Math.Clamp(wanted, .6f, 3f);
            if ((e.Enabled & 4) != 0 && Math.Abs(scale - wanted) > .0001f) limited++;
            // Size adjustment must not disturb a layout whose positions already look right.
            var x = preservePositions ? e.X * target.Width / 100
                : ax * target.Width + (e.X * source.Width / 100 - ax * source.Width) * ratio;
            var y = preservePositions ? e.Y * target.Height / 100
                : ay * target.Height + (e.Y * source.Height / 100 - ay * source.Height) * ratio;
            if (keepInside && e.Visibility != 0 && e.Opacity != 0)
            {
                var width = e.Width * scale * target.UiScale;
                var height = e.Height * scale * target.UiScale;
                var cx = Contain(x, width, target.Width, ax);
                var cy = Contain(y, height, target.Height, ay);
                if (((e.Enabled & 1) != 0 && Math.Abs(cx - x) > .01f) ||
                    ((e.Enabled & 2) != 0 && Math.Abs(cy - y) > .01f)) moved++;
                x = cx; y = cy;
            }
            elements.Add(e with { X = x / target.Width * 100, Y = y / target.Height * 100, Scale = scale });
        }
        return new HudFit(elements, limited, moved);
    }

    private static float Contain(float anchor, float size, float screen, float fraction) => size <= screen
        ? Math.Clamp(anchor, size * fraction, screen - size * (1 - fraction))
        : screen * .5f + (fraction - .5f) * size;

    // Only explicitly enabled components replace target values. Native bookkeeping stays with the target.
    public static HudElement Merge(HudElement target, HudElement source) => target with
    {
        X = (source.Enabled & 1) != 0 ? source.X : target.X,
        Y = (source.Enabled & 2) != 0 ? source.Y : target.Y,
        Scale = (source.Enabled & 4) != 0 ? source.Scale : target.Scale,
        Visibility = (source.Enabled & 8) != 0 ? source.Visibility : target.Visibility,
        Opacity = (source.Enabled & 16) != 0 ? source.Opacity : target.Opacity,
        Options = (source.Enabled & 32) != 0 ? source.Options : target.Options,
        Width = (source.Enabled & 32) != 0 ? source.Width : target.Width,
        Height = (source.Enabled & 32) != 0 ? source.Height : target.Height,
        MeasuredFrom = (source.Enabled & 3) != 0 ? source.MeasuredFrom : target.MeasuredFrom,
    };
}
