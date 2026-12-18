using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using HUDManager.Configuration;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
var references = Environment.GetEnvironmentVariable("DALAMUD_HOME")
    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "XIVLauncher/addon/Hooks/dev");
AssemblyLoadContext.Default.Resolving += (_, name) => {
    foreach (var folder in new[] { Path.Combine(root, "HUDManager/bin/Release"), references }) {
        var path = Path.Combine(folder, name.Name + ".dll");
        if (File.Exists(path)) return AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
    }
    return null;
};
RunChecks(root);

[MethodImpl(MethodImplOptions.NoInlining)]
static void RunChecks(string root)
{
    var assembly = typeof(Config).Assembly;
    Check(assembly.GetName().Name == "HUDManagerFork", "Distinct install identity uses HUDManagerFork.dll");
    Check(typeof(Config).Namespace == "HUDManager.Configuration", "Existing public configuration namespace is retained");
    Check(assembly.GetManifestResourceNames().Contains("HUDManager.help.yaml"), "Existing help resource still loads after assembly rename");
    if (Environment.GetEnvironmentVariable("EXPECTED_PLUGIN_VERSION") is { } version)
        Check(assembly.GetName().Version?.ToString() == version, "Actual DLL version matches the immutable release version");
    var folder = Path.Combine(root, "obj/migration-checks", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(folder);
    var official = Path.Combine(folder, "HUDManager.json");
    var own = Path.Combine(folder, "HUDManagerFork.json");
    var fixture = """
        {"$type":"HUDManager.Configuration.Config, HUDManager","Version":7,"FirstRun":false,"UnderstandsRisks":true,"SwapsEnabled":true,"AdvancedSwapMode":false,"UseLayoutListTreeView":false,"DisableHelpPanels":false,"StagingSlot":3,"PositioningMode":0,"DragSpeed":1,
         "Layouts":{"$type":"System.Collections.Generic.Dictionary`2[[System.Guid, System.Private.CoreLib],[HUDManager.Configuration.SavedLayout, HUDManager]], System.Private.CoreLib",
          "11111111-1111-1111-1111-111111111111":{"Name":"Main","Parent":"00000000-0000-0000-0000-000000000000","Elements":{"Hotbar1":{"Id":3297588741,"Enabled":63,"LayoutFlags":0,"X":50,"Y":90,"Scale":1,"Width":624,"Height":72,"Options":{"$type":"System.Byte[], System.Private.CoreLib","$value":"AAEAAA=="},"MeasuredFrom":7,"Visibility":3,"Unknown6":0,"Opacity":255,"Unknown8":{"$type":"System.Byte[], System.Private.CoreLib","$value":"AAAAAAEBAAA="}}},"Windows":{},"BrowsingwayOverlays":[],"CrossUpConfig":null},
          "22222222-2222-2222-2222-222222222222":{"Name":"Tank","Parent":"11111111-1111-1111-1111-111111111111","Elements":{},"Windows":{},"BrowsingwayOverlays":[],"CrossUpConfig":null}},
         "HudConditionMatches":[{"ClassJobCategory":156,"Status":null,"CustomCondition":null,"LayoutId":"22222222-2222-2222-2222-222222222222","IsLayer":false}],"CustomConditions":[]}
        """;
    File.WriteAllText(official, fixture);
    Check(ForkConfigMigration.SelectSource(own, official, 7) == official, "First load selects existing official settings");
    Check(!File.Exists(own) && File.ReadAllText(official) == fixture, "Source selection does not alter either settings file");
    CheckRoundTrip(fixture);
    File.WriteAllText(own, "{\"Version\":7,\"Layouts\":{}}");
    Check(ForkConfigMigration.SelectSource(own, official, 7) == own, "Existing fork settings take precedence even when their layout list is intentionally empty");
    File.WriteAllText(own, "{\"Version\":999}");
    try { ForkConfigMigration.SelectSource(own, official, 7); throw new Exception("Future schema was accepted"); }
    catch (InvalidDataException) { Check(File.ReadAllText(own) == "{\"Version\":999}", "Unsupported settings are rejected without resetting or replacing them"); }
    var actual = Environment.GetEnvironmentVariable("HUD_MANAGER_MIGRATION_INPUT");
    if (actual is not null) { CheckRoundTrip(File.ReadAllText(actual)); Console.WriteLine("Actual user settings: complete semantic round trip passed."); }
    Check(!AssemblyLoadContext.Default.Assemblies.Any(a => a.GetName().Name == "HUDManager"),
        "Old assembly-qualified metadata works without loading the official plugin assembly");
}

static void CheckRoundTrip(string text)
{
    var source = JObject.Parse(text);
    var config = source.ToObject<Config>(new JsonSerializer { TypeNameHandling = TypeNameHandling.None })!;
    // Compare JSON wire values, not JValue's in-memory Single/Double/Guid/byte[] representation.
    var saved = JObject.Parse(JsonConvert.SerializeObject(config, new JsonSerializerSettings { TypeNameHandling = TypeNameHandling.None }));
    var before = Normalize(source);
    var after = Normalize(saved);
    Check(JToken.DeepEquals(before, after), "All layouts, IDs, inherited links, elements, windows, conditions and preferences survive migration unchanged");
}

static JToken Normalize(JToken token)
{
    if (token is JObject o) {
        if (o.TryGetValue("$value", out var value)) return Normalize(value);
        if (o.TryGetValue("$values", out var values)) return Normalize(values);
        var result = new JObject();
        foreach (var p in o.Properties().Where(p => p.Name != "$type")) result[p.Name] = Normalize(p.Value);
        return result;
    }
    if (token.Type is JTokenType.Integer or JTokenType.Float) return new JValue(token.Value<decimal>());
    if (token.Type == JTokenType.Guid) return new JValue(token.Value<Guid>().ToString());
    if (token.Type == JTokenType.Bytes) return new JValue(Convert.ToBase64String(token.Value<byte[]>()!));
    return token is JArray a ? new JArray(a.Select(Normalize)) : token.DeepClone();
}

static void Check(bool ok, string description)
{
    if (!ok) throw new Exception(description);
    Console.WriteLine("PASS: " + description);
}
