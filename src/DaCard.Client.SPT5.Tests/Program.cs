using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Text.Json;

if (args.Length < 2)
    throw new ArgumentException("Expected SPT 5 root, DaCard.Client.dll, optional card cache and optional DaCardFixes.dll.");

var bep = Path.Combine(args[0], "BepInEx");
var lookup = new[] { "core", "interop", Path.Combine("plugins", "sptushonka") };
AssemblyLoadContext.Default.Resolving += (context, name) =>
{
    var file = lookup.Select(dir => Path.Combine(bep, dir, name.Name + ".dll")).FirstOrDefault(File.Exists);
    return file == null ? null : context.LoadFromAssemblyPath(Path.GetFullPath(file));
};
var client = Assembly.LoadFrom(args[1]);
Type Client(string name) => client.GetType("DaCard.Client." + name, true);
const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
static void Require(bool condition, string message)
{
    if (!condition)
        throw new InvalidDataException(message);
}

var json = Client("CardJson");
var parse = json.GetMethod("ParseStamp", Static);
object Stamp(string data) => parse.Invoke(null, new object[] { data });
var stamp = Stamp("""{"c":"abc","l":["Title","",10],"f":{"picture":"foil","other":"unknown"}}""");
var toUpd = Client("CardCopies").GetMethod("ToUpd", Static);
var encode = json.GetMethod("SerializeObject", Static).MakeGenericMethod(toUpd.ReturnType);
string Encode(object value) => (string)encode.Invoke(null, new[] { toUpd.Invoke(null, new[] { value }) });
var serialized = Encode(stamp);
Require(serialized == """{"c":"abc","l":["Title"],"f":{"picture":"foil"}}""", serialized);
Require(Encode(Stamp(serialized)) == serialized, "Card copy did not round-trip.");
Require(Stamp("null") == null && Stamp("{}") == null && Stamp("""{"c":42}""") == null, "Invalid card ID accepted.");
Require(Encode(Stamp("""{"c":"test"}""")) == """{"c":"test","l":[]}""", "Absent layers or foils changed.");
Console.WriteLine("PASS - Stamps, optional layers, invalid values and foil filtering");

var decode = json.GetMethod("DeserializeObject", Static);
var index = decode.MakeGenericMethod(Client("ClientIndex")).Invoke(null, new object[]
{
    """{"packs":[{"tpl":"pack"}],"templates":{"x":{"price":9}},"binders":[{"tpl":"b","pockets":{"cardslot_1":"x"}}]}"""
});
var normalized = (string)json.GetMethod("SerializeObject", Static).MakeGenericMethod(index.GetType()).Invoke(null, new[] { index });
using (var document = JsonDocument.Parse(normalized))
{
    var root = document.RootElement;
    Require(root.GetProperty("packs")[0].GetProperty("cardCount").GetInt32() == 3, "Missing default pack size");
    Require(root.GetProperty("templates").GetProperty("x").GetProperty("price").GetInt32() == 9, "Missing template price");
    Require(root.GetProperty("binders")[0].GetProperty("pockets").GetProperty("cardslot_1").GetString() == "x", "Missing binder pocket");
}
using (var resource = client.GetManifestResourceStream("DaCard.card_slot.png"))
{
    using var bytes = new MemoryStream();
    resource.CopyTo(bytes);
    var image = Client("PngDecoder").GetMethod("Decode", Static).Invoke(null, new object[] { bytes.ToArray() });
    Require(image != null, "Missing or unreadable card slot PNG");
}
Console.WriteLine("PASS - Index, binder slots, pack defaults and embedded PNG");
if (args.Length >= 3 && args[2] != "-")
{
    var manifest = Client("CardManifestEntry");
    var read = decode.MakeGenericMethod(manifest);
    int count = 0;
    foreach (var file in Directory.EnumerateFiles(args[2], "*.json"))
    {
        var entry = read.Invoke(null, new object[] { File.ReadAllText(file) });
        var id = (string)manifest.GetField("Tpl").GetValue(entry);
        Require(id == Path.GetFileName(file).Split('@')[0], file);
        count++;
    }
    Require(count > 0, "Empty cache");
    Console.WriteLine($"PASS - {count} cached card manifests");
}

// Read the plugin's target selectors without installing patches or calling Unity.
int hooks = 0;
foreach (var type in client.GetTypes().Where(t => t.BaseType?.Name == "ModulePatch"))
{
    var selector = type.GetMethod("GetTargetMethod", BindingFlags.Instance | BindingFlags.NonPublic);
    var target = (MethodInfo)selector.Invoke(RuntimeHelpers.GetUninitializedObject(type), null);
    Require(target != null, "Missing target for " + type.Name);
    var callback = type.GetMethods(Static).Single(m => m.Name is "Prefix" or "Postfix");
    foreach (var parameter in callback.GetParameters())
    {
        var expected = parameter.Name switch
        {
            "__instance" => target.DeclaringType,
            "__result" => target.ReturnType,
            _ => target.GetParameters().Single(p => p.Name == parameter.Name).ParameterType
        };
        var actual = parameter.ParameterType.IsByRef ? parameter.ParameterType.GetElementType() : parameter.ParameterType;
        Require(actual == expected, $"Unexpected {type.Name} parameter {parameter.Name}");
    }
    hooks++;
}
Require(hooks == 19, "Unexpected number of patches");
Console.WriteLine($"PASS - {hooks} native patch targets and signatures");

if (args.Length >= 4)
{
    var addon = Assembly.LoadFrom(args[3]);
    var tracker = addon.GetType("DaCardFixes.CardTracker", true);
    var registration = Client("CardRendererHooks").GetMethod("Register", Static);
    var parameters = registration.GetParameters();
    var callbacks = new object[]
    {
        tracker.GetMethod("Track", Static).CreateDelegate(parameters[0].ParameterType),
        tracker.GetMethod("Snapshot", Static).CreateDelegate(parameters[1].ParameterType)
    };
    Require((bool)registration.Invoke(null, callbacks), "Registration rejected");
    Require(!(bool)registration.Invoke(null, callbacks), "Duplicate registration accepted");
    Console.WriteLine("PASS - DaCard Fixes callback signatures, registration and duplicate protection");
}
