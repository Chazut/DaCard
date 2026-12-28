using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

if (args.Length is < 2 or > 3)
    throw new ArgumentException("Expected SPT_Runtime, DaCard.Server.dll and optional path to an earlier SPTarkov.Server.Core.dll.");

var runtime = Path.GetFullPath(args[0]);
var assembly = Path.GetFullPath(args[1]);
AssemblyLoadContext.Default.Resolving += (context, name) =>
{
    foreach (var dir in new[] { runtime, Path.GetDirectoryName(assembly)! })
    {
        string path = Path.Combine(dir, name.Name + ".dll");
        if (File.Exists(path)) return context.LoadFromAssemblyPath(path);
    }
    return null;
};

var core = Assembly.LoadFrom(args.Length == 3 ? args[2] : Path.Combine(runtime, "SPTarkov.Server.Core.dll"));
var server = Assembly.LoadFrom(assembly);
var patch = server.GetType("DaCard.Server.CardTrading+FenceOffersPatch", true)!;
var selector = patch.GetMethod("GetTargetMethod", BindingFlags.Instance | BindingFlags.NonPublic)!;
var target = (MethodInfo)selector.Invoke(RuntimeHelpers.GetUninitializedObject(patch), null)!;
var postfixType = patch.GetMethod("Postfix")!.GetParameters().Single().ParameterType;
if (target.DeclaringType?.Assembly != core || target.DeclaringType.Name != "FenceService" ||
    target.Name != "CreateAssorts" || target.ReturnType != postfixType ||
    target.ReturnType.Name != "CreateFenceAssortsResult")
    throw new InvalidDataException("Incorrect FenceService method or mismatched postfix result.");
// SPT 4.1.6 and 4.1.7 keep the 4.1.5 assembly version for binary compatibility.
var product = core.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
var version = Version.Parse(product.Split('+', '-')[0]);
string[] shape = version >= new Version(4, 1, 7)
    ? ["GenerationAssortValues", "Int32", "TraderAssort"]
    : ["GenerationAssortValues", "Int32"];
if (!target.GetParameters().Select(p => p.ParameterType.Name).SequenceEqual(shape))
    throw new InvalidDataException($"SPT {version} selected {target}.");
Console.WriteLine($"PASS - SPT {version} selected FenceService.CreateAssorts({string.Join(", ", shape)})");
