using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Text.Json;

if (args.Length < 2)
    throw new ArgumentException("Expected SPT 4.1 or 5.0 root, DaCard.Client.dll and optional card cache.");

var bep = Path.Combine(args[0], "BepInEx");
var legacy = File.Exists(Path.Combine(bep, "plugins", "spt", "spt-reflection.dll"));
var lookup = legacy
    ? new[] { "core", Path.Combine("plugins", "spt"), Path.Combine("..", "EscapeFromTarkov_Data", "Managed") }
    : new[] { "core", "interop", Path.Combine("plugins", "sptushonka") };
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

Require(!client.GetReferencedAssemblies().Any(a => a.Name == "Fika.Core"), "Fika must remain optional.");
Client("FikaCardSync").GetMethod("Enable", Static).Invoke(null, null);
Require(!AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "Fika.Core"),
    "Solo startup should leave Fika unloaded.");
Console.WriteLine("PASS - Solo startup without Fika");
var json = legacy ? null : Client("CardJson");
var parse = legacy ? Client("CardCopies").GetMethod("Parse", Static) : json.GetMethod("ParseStamp", Static);
var token = legacy ? Assembly.Load("Newtonsoft.Json").GetType("Newtonsoft.Json.Linq.JToken").GetMethod("Parse", [typeof(string)]) : null;
object Stamp(string data) => parse.Invoke(null, [legacy ? token.Invoke(null, [data]) : data]);
var stamp = Stamp("""{"c":"abc","l":["Title","",10],"f":{"picture":"foil","other":"unknown"}}""");
var toUpd = Client("CardCopies").GetMethod("ToUpd", Static);
var encode = json?.GetMethod("SerializeObject", Static).MakeGenericMethod(toUpd.ReturnType);
string Encode(object value)
{
    var data = toUpd.Invoke(null, [value]);
    return legacy ? JsonSerializer.Serialize(data) : (string)encode.Invoke(null, [data]);
}
var serialized = Encode(stamp);
Require(serialized == """{"c":"abc","l":["Title"],"f":{"picture":"foil"}}""", serialized);
Require(Encode(Stamp(serialized)) == serialized, "Card copy did not round-trip.");
Require(Stamp("null") == null && Stamp("{}") == null && Stamp("""{"c":42}""") == null, "Invalid card ID accepted.");
Require(Encode(Stamp("""{"c":"test"}""")) == """{"c":"test","l":[]}""", "Absent layers or foils changed.");
Console.WriteLine("PASS - Stamps, optional layers, invalid values and foil filtering");

{
    const string first = "100000000000000000000001", second = "100000000000000000000002";
    const string tpl = "200000000000000000000001", other = "200000000000000000000002";
    var registry = Client("CardRegistry");
    var ids = (HashSet<string>)registry.GetField("CardIds", Static).GetValue(null);
    var templates = (System.Collections.IDictionary)registry.GetField("Templates", Static).GetValue(null);
    var copies = Client("CardCopies");
    var stamps = (System.Collections.IDictionary)copies.GetField("Stamps", Static).GetValue(null);
    var wire = Client("FikaCardData");
    var write = wire.GetMethod("Encode", Static).CreateDelegate<Func<Dictionary<string, string>, byte[]>>();
    var payload = wire.GetMethod("Payload", Static).CreateDelegate<Func<byte[], int, int, ReadOnlyMemory<byte>>>();
    var apply = wire.GetMethod("Decode", Static).CreateDelegate<Action<ReadOnlyMemory<byte>, Dictionary<string, string>>>();
    void Read(byte[] data, int offset, int length, Dictionary<string, string> expected) =>
        apply(payload(data, offset, length), expected);
    var items = new Dictionary<string, string> { [first] = tpl, [second] = tpl };
    const string plain = """{"c":"abc","l":[]}""";
    ids.Add("abc");
    templates[tpl] = templates[other] = Activator.CreateInstance(Client("CardTemplate"));
    copies.GetMethod("Set", Static).Invoke(null, [first, stamp]);
    copies.GetMethod("Set", Static).Invoke(null, [second, Stamp(plain)]);
    var packet = write(items);
    Require(packet.AsSpan(0, 4).SequenceEqual("DCD1"u8), "Unexpected profile extension signature.");
    using var decoded = JsonDocument.Parse(payload(packet, 0, packet.Length));
    Require(decoded.RootElement.GetProperty(first).GetProperty("copy").GetRawText() == serialized,
        "Unexpected on-wire card representation.");
    var one = write(new() { [first] = tpl });
    stamps.Clear(); // The receiving peer has no copies yet.
    byte[] padded = [1, 2, 3, .. packet, 4, 5];
    Read(padded, 3, padded.Length - 3, items);
    Require(stamps.Count == 2 && Encode(stamps[first]) == serialized && Encode(stamps[second]) == plain,
        "Two copies of the same card lost their distinct layers or foils.");
    stamps.Clear();
    Read(one, 0, one.Length, items);
    Require(stamps.Count == 1 && Encode(stamps[first]) == serialized, "Leaked a copy outside the sent profile.");
    stamps.Clear();

    copies.GetMethod("Set", Static).Invoke(null, [first, Stamp(plain)]);
    Read(one, 0, one.Length, items);
    Require(Encode(stamps[first]) == plain, "Remote data replaced a known card.");
    stamps.Clear();
    Read(one, 0, one.Length, new() { [second] = tpl });
    Read(one, 0, one.Length, new() { [first] = other });
    ids.Remove("abc");
    Read(one, 0, one.Length, items);
    Require(stamps.Count == 0, "Accepted an unrelated item, wrong template or unknown card.");
    ids.Add("abc");
    Read(null, 0, 0, items);
    Read(one, 0, 7, items);
    Read(one, 0, one.Length - 1, items);
    var invalid = one.ToArray();
    invalid[0] ^= 0xff;
    Read(invalid, 0, invalid.Length, items);
    invalid = one.ToArray();
    foreach (var size in new[] { -1, int.MaxValue })
    {
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(invalid.AsSpan(4), size);
        Read(invalid, 0, invalid.Length, items);
    }
    var broken = one.ToArray();
    broken[8] = 0xff;
    Read(broken, 0, broken.Length, items);
    Read(one, -1, one.Length, items);
    Read(one, 0, int.MaxValue, items);
    var empty = write(items);
    Require(empty.Length == 8 && BitConverter.ToInt32(empty, 4) == 0, "Missing empty marker for a reused profile buffer.");
    empty.CopyTo(one, 0);
    Read(one, 0, one.Length, items);
    Require(stamps.Count == 0, "Accepted malformed or stale Fika data.");
    ids.Remove("abc");
    templates.Remove(tpl);
    templates.Remove(other);
    Console.WriteLine("PASS - Fika card variants, descriptor scope, invalid input and reused buffers");
}

if (legacy)
    return; // Remaining checks cover the IL2CPP port.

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
foreach (var type in client.GetTypes().Where(t => t.BaseType?.Name == "ModulePatch" && t.DeclaringType != Client("FikaCardSync")))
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

var tracker = Client("CardTextureUsage");
Require(tracker.GetConstructor([typeof(IntPtr)]) != null, "Missing IL2CPP card tracker constructor");
foreach (string method in new[] { "Track", "Collect", "RegisterTracker" })
    Require(tracker.GetMethod(method, Static) != null, $"Missing integrated {method}");
Require(!client.GetReferencedAssemblies().Any(a => a.Name?.Contains("DaCardFixes") == true), "Unexpected external tracker dependency");
Console.WriteLine("PASS - Built-in card tracker and IL2CPP registration signatures");
