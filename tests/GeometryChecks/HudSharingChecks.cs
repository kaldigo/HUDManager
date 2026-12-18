using System.Text.Json.Nodes;
using HUDManager.Sharing;

internal static class HudSharingChecks
{
    public static void Run(Action<bool, string> check)
    {
        var screen = new HudScreen(2560, 1440, 1);
        var element = new HudElement(42, "Hotbar", 63, 50, 90, 1, 624, 72, 7, 3, 255, 256);
        var share = new HudShare(1, screen, [element]);
        var roundtrip = HudSharing.Import(HudSharing.Export(share));
        check(roundtrip.Source == screen && roundtrip.Elements.Single() == element, "HUD share round trip retains actual source scale and geometry");
        var fourK = new HudScreen(3840, 2160, 1.5f);
        var fitted = HudSharing.Fit(share, fourK, true, 1, false).Elements.Single();
        check(Near(fitted.Scale, 1) && Near(fitted.X, 50) && Near(fitted.Y, 90), "4K at 150 percent matches 1440p at 100 percent without double scaling");
        fitted = HudSharing.Fit(share with { Source = screen with { UiScale = 1.5f } }, fourK, true, 1, false).Elements.Single();
        check(Near(fitted.Scale, 1.5f), "Different actual sender UI scale changes fitted element size");
        fitted = HudSharing.Fit(share, fourK with { UiScale = 1 }, true, 1, false).Elements.Single();
        check(Near(fitted.Scale, 1.5f), "4K at 100 percent enlarges per-element scale to retain proportions");
        fitted = HudSharing.Fit(share, fourK, false, 1, false).Elements.Single();
        check(Near(fitted.Scale * fourK.UiScale, 1), "Pixel size mode compensates receiver global scale");
        var edge = element with { X = 97, Y = 95, MeasuredFrom = 8 };
        fitted = HudSharing.Fit(share with { Elements = [edge] }, new HudScreen(3440, 1440, 1), true, 1, false, false).Elements.Single();
        check(Near((100 - fitted.X) / 100 * 3440, .03f * 2560) && Near(fitted.Y, 95), "Ultrawide conversion preserves right/bottom anchor distances");
        fitted = HudSharing.Fit(share, screen, true, 1.2f, false).Elements.Single();
        check(Near(fitted.Scale, 1.2f) && Near(fitted.X, element.X) && Near(fitted.Y, element.Y), "Size-only adjustment preserves shared positions by default");
        fitted = HudSharing.Fit(share, screen, true, 1.2f, false, false).Elements.Single();
        check(Near(fitted.Y, 88), "Optional anchor fitting can resize the entire group when requested");
        var cropped = element with { X = 103, Y = -4, MeasuredFrom = 2 };
        var contained = HudSharing.Fit(share with { Elements = [cropped] }, screen, true, 1, true);
        check(contained.MovedInside == 1 && Near(contained.Elements[0].X, 100) && Near(contained.Elements[0].Y, 0), "Visible cropped elements can be brought inside screen bounds");
        var hidden = HudSharing.Fit(share with { Elements = [cropped with { Opacity = 0 }] }, screen, true, 1, true);
        check(hidden.MovedInside == 0 && Near(hidden.Elements[0].X, 103), "Hidden elements are not forcibly repositioned");
        check(HudSharing.Fit(share with { Elements = [element with { Scale = 3 }] }, fourK with { UiScale = 1 }, true, 2, false).LimitedScales == 1,
            "Unsupported scale enlargement is limited and reported");
        var partial = element with { Enabled = 3, X = 10, Y = 20, Scale = 2, Options = 999, Visibility = 0, Opacity = 0 };
        var merged = HudSharing.Merge(element, partial);
        check(merged.X == 10 && merged.Y == 20 && merged.Scale == 1 && merged.Options == 256 && merged.Visibility == 3 && merged.Opacity == 255,
            "Partial HUD Manager overrides preserve destination components that were not enabled");
        const string legacy = """
            {"Elements":{"Hotbar1":{"Id":42,"Enabled":63,"X":50,"Y":90,"Scale":1,"Width":624,"Height":72,"MeasuredFrom":7,"Visibility":3,"Opacity":255,"Options":"AAEAAA=="}},"Parent":"00000000-0000-0000-0000-000000000000"}
            """;
        var legacyShare = HudSharing.Import(legacy);
        check(legacyShare.Source is null && legacyShare.Elements[0].Options == 256, "HUD Manager clipboard imports without inventing source screen metadata");
        var enriched = JsonNode.Parse(legacy)!;
        enriched["Sharing"] = new JsonObject {
            ["Version"] = 1,
            ["Source"] = new JsonObject { ["Width"] = 2560, ["Height"] = 1440, ["UiScale"] = 1.5 },
            ["ExpandedHotbars"] = new JsonArray(),
        };
        var enrichedShare = HudSharing.Import(enriched.ToJsonString());
        check(enrichedShare.Source == new HudScreen(2560, 1440, 1.5f) && enrichedShare.ExpandedHotbars?.Count == 0,
            "Normal saved-layout export carries source metadata without changing its element format");
        enriched["Sharing"]!["Version"] = 2;
        Reject(() => HudSharing.Import(enriched.ToJsonString()), "Unknown sharing metadata is not guessed");
        var expanded = new JsonArray(new JsonObject {
            ["Position"] = new JsonObject { ["X"] = 1280f, ["Y"] = 720f },
            ["Scale"] = 1f, ["AnchorRight"] = false, ["AnchorBottom"] = false,
            ["Actions"] = new JsonObject { ["unchanged"] = "source action" },
        });
        var extra = ExpandedBarGeometry.Fit(expanded, screen, fourK, true, 1, true);
        check(Near(extra[0]!["Scale"]!.GetValue<float>(), 1.5f) &&
            Near(extra[0]!["Position"]!["X"]!.GetValue<float>(), 1920) &&
            Near(extra[0]!["Position"]!["Y"]!.GetValue<float>(), 1080),
            "Expanded overlay scaling uses resolution ratio and does not double-apply global UI scale");
        check(extra[0]!["Actions"]!["unchanged"]!.GetValue<string>() == "source action" &&
            Near(expanded[0]!["Scale"]!.GetValue<float>(), 1), "Expanded conversion preserves actions and the source document");
        extra = ExpandedBarGeometry.Fit(expanded, screen, fourK, true, .8f, true);
        check(Near(extra[0]!["Scale"]!.GetValue<float>(), 1.2f) && Near(extra[0]!["Position"]!["X"]!.GetValue<float>(), 1920),
            "Expanded size adjustment preserves relative positions by default");
        var annotated = JsonNode.Parse(legacy)!;
        annotated["$type"] = "Untrusted.Type, NotLoaded";
        annotated["Elements"]!["$type"] = "Untrusted.Dictionary";
        annotated["Elements"]!["Hotbar1"]!["Options"] = new JsonObject { ["$type"] = "System.Byte[]", ["$value"] = "AAEAAA==" };
        check(HudSharing.Import(annotated.ToJsonString()).Elements[0].Options == 256, "Type annotations are ignored as data rather than instantiated");
        Reject(() => HudSharing.Fit(legacyShare, screen, true, 1, true), "Legacy import requires explicit sender screen information");
        Reject(() => HudSharing.Export(legacyShare), "Metadata-free layouts cannot be re-shared as complete captures");
        Reject(() => HudSharing.Import(legacy.Replace("00000000-0000-0000-0000-000000000000", "00000000-0000-0000-0000-000000000001")), "Unresolved parent dependency is rejected");
        Reject(() => HudSharing.Import(legacy.Replace("AAEAAA==", "AA==")), "Wrong-length native options are rejected");
        Reject(() => HudSharing.Import(new string('x', HudSharing.MaximumTextLength + 1)), "Oversized clipboard is rejected");
        Reject(() => HudSharing.Validate(share with { Elements = [element, element] }), "Duplicate IDs cannot produce ambiguous native writes");
        Reject(() => HudSharing.Validate(share with { Elements = [element with { X = float.NaN }] }), "Non-finite coordinates are rejected");
        Reject(() => HudSharing.Validate(share with { Elements = [element with { MeasuredFrom = 9 }] }), "Invalid anchors are rejected");
        Reject(() => HudSharing.Validate(share with { Source = screen with { UiScale = 0 } }), "Zero source scale is rejected");
        Reject(() => HudSharing.Fit(share, screen with { Width = 0 }, true, 1, true), "Zero target resolution is rejected");
        Reject(() => HudSharing.Import("{\"Version\":999,\"Elements\":[]}"), "Future sharing schemas fail explicitly");
        check(share.Elements[0] == element, "Repeated fitting leaves the original layout unchanged");

        void Reject(Action action, string message)
        {
            try { action(); }
            catch (InvalidDataException) { check(true, message); return; }
            throw new Exception(message);
        }
    }

    private static bool Near(float a, float b) => Math.Abs(a - b) < .001f;
}
