#if SPT5
global using SPTushonka.Reflection.Il2Cpp;
global using Il2CppInterop.Runtime;
global using Il2CppInterop.Runtime.InteropTypes.Arrays;
global using Il2CppInterop.Runtime.Injection;
global using SPTushonka.Reflection.Patching;
global using SPTushonka.Common.Http;
global using JsonProperty = System.Text.Json.Serialization.JsonPropertyNameAttribute;
global using JsonConvert = DaCard.Client.CardJson;
#else
global using SPT.Reflection.Patching;
global using SPT.Common.Http;
global using Newtonsoft.Json;
#endif
