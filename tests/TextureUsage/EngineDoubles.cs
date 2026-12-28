// Managed lifecycle/texture doubles. These exercise cleanup policy, not GPU rendering.
using System.Reflection;
using UnityEngine;

namespace Newtonsoft.Json
{
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class JsonPropertyAttribute(string name) : Attribute { public string Name = name; }
}

namespace DaCard.Client
{
    internal static class Plugin { internal static readonly TestLog Log = new(); }
    internal sealed class TestLog
    {
        public readonly List<string> Messages = new();
        public void LogInfo(object text) => Messages.Add(text.ToString());
        public void LogWarning(object text) => Messages.Add(text.ToString());
        public void LogError(object text) => throw new Exception(text.ToString());
    }
    internal sealed class CardStamp { public readonly Dictionary<string, string> Foils = new(); }
    internal static class CardCopies
    {
        internal static string FoilKey(CardStamp s) => "";
        internal static bool Shows(CardLayer l, CardStamp s) => true;
    }
    internal static class FoilTypes { internal const string Picture = "picture"; internal static int Index(string s) => 0; }
    internal static class CardAnimator { internal static Texture Frame(string a, string b) => null; }
    internal static class CardRegistry { internal static Texture GetTexture(string url, bool linear) => null; }
    internal static class TextLayers
    {
        internal static RenderTexture Render(CardManifestEntry card, CardLayer layer, int w, int h, RenderTexture old) => new();
    }
}

namespace UnityEngine
{
    [AttributeUsage(AttributeTargets.Class)] public sealed class DisallowMultipleComponent : Attribute { }
    public class Object
    {
        internal bool Dead;
        public string name = "";
        public HideFlags hideFlags;
        public static bool operator ==(Object a, Object b) => (ReferenceEquals(a, null) || a.Dead)
            ? ReferenceEquals(b, null) || b.Dead : ReferenceEquals(a, b);
        public static bool operator !=(Object a, Object b) => !(a == b);
        public override bool Equals(object o) => ReferenceEquals(this, o);
        public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);
        public static void Destroy(Object o)
        {
            if (o is GameObject g) { g.SetActive(false); foreach (var c in g.Components.ToArray()) Destroy(c); }
            if (o is MonoBehaviour m) { if (m.isActiveAndEnabled) m.Invoke("OnDisable"); m.Invoke("OnDestroy"); }
            o.Dead = true;
        }
    }
    public class Component : Object
    {
        public GameObject gameObject;
        public T GetComponent<T>() where T : Component => gameObject.GetComponent<T>();
        public T[] GetComponents<T>() where T : Component => gameObject.GetComponents<T>();
    }
    public class MonoBehaviour : Component
    {
        public bool isActiveAndEnabled => gameObject.activeInHierarchy && !Dead;
        internal void Invoke(string name) => GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(this, null);
    }
    public class GameObject : Object
    {
        internal readonly List<Component> Components = new();
        public bool activeInHierarchy = true;
        public bool RejectTracker;
        public T AddComponent<T>() where T : Component => (T)Add(typeof(T));
        private Component Add(Type t)
        {
            if (RejectTracker && t == typeof(DaCard.Client.CardTextureUsage)) return null;
            var c = (Component)Activator.CreateInstance(t, true); c.gameObject = this; Components.Add(c);
            if (c is Renderer r) Resources.Renderers.Add(r);
            if (c is MonoBehaviour m && activeInHierarchy) m.Invoke("OnEnable");
            return c;
        }
        public T GetComponent<T>() where T : Component => Components.OfType<T>().FirstOrDefault(x => !x.Dead);
        public T[] GetComponents<T>() where T : Component => Components.OfType<T>().Where(x => !x.Dead).ToArray();
        public T[] GetComponentsInChildren<T>(bool includeInactive) where T : Component => GetComponents<T>();
        public void SetActive(bool active)
        {
            if (activeInHierarchy == active) return;
            activeInHierarchy = active;
            foreach (var m in Components.OfType<MonoBehaviour>()) m.Invoke(active ? "OnEnable" : "OnDisable");
        }
        public GameObject Clone()
        {
            var copy = new GameObject { activeInHierarchy = false };
            foreach (var c in Components.Where(c => !c.Dead))
            {
                var cc = copy.Add(c.GetType());
                if (c is Renderer r && cc is Renderer rr) rr.sharedMaterials = r.sharedMaterials.ToArray();
            }
            if (activeInHierarchy) copy.SetActive(true);
            return copy;
        }
    }
    public class Renderer : Component
    {
        public static int MaterialReads;
        public bool enabled = true;
        public Material[] sharedMaterials = [];
        public Material sharedMaterial { get => sharedMaterials.FirstOrDefault(); set => sharedMaterials = [value]; }
        public void GetSharedMaterials(List<Material> list) { MaterialReads++; list.Clear(); list.AddRange(sharedMaterials); }
    }
    public static class Resources
    {
        public static readonly List<Renderer> Renderers = new();
        public static int GlobalScans;
        public static T[] FindObjectsOfTypeAll<T>() { GlobalScans++; return Renderers.OfType<T>().ToArray(); }
    }
    public class Shader : Object
    {
        public bool isSupported = true;
        public static int PropertyToID(string name) => name.GetHashCode();
    }
    public class Material : Object
    {
        public Shader shader;
        private readonly Dictionary<int, Texture> textures = new();
        public Material(Shader s) => shader = s;
        public Material(Material m) { shader = m.shader; foreach (var pair in m.textures) textures[pair.Key] = pair.Value; }
        public void SetTexture(string key, Texture t) => textures[Shader.PropertyToID(key)] = t;
        public Texture GetTexture(int key) => textures.GetValueOrDefault(key);
        public bool HasProperty(int key) => textures.ContainsKey(key);
        public float GetFloat(int id) => 0.3f;
        public void SetFloat(string key, float value) { }
        public void SetVector(string key, Vector4 value) { }
    }
    public class Texture : Object { public int width = 735, height = 1026; public TextureWrapMode wrapMode; public FilterMode filterMode; }
    public class RenderTexture : Texture
    {
        private bool created;
        public static RenderTexture active;
        public bool useMipMap, autoGenerateMips;
        public int anisoLevel;
        public RenderTextureDescriptor descriptor;
        public RenderTexture() { }
        public RenderTexture(int w, int h, int depth, RenderTextureFormat f, RenderTextureReadWrite r) { }
        public bool IsCreated() => created;
        public void Create() => created = true;
        public void Release() => created = false;
        public void GenerateMips() { }
        public static RenderTexture GetTemporary(RenderTextureDescriptor d) => new();
        public static void ReleaseTemporary(RenderTexture t) => t.Release();
    }
    public class Texture2D : Texture
    {
        public Texture2D(int w, int h, TextureFormat f, bool mip, bool linear = false) { width = w; height = h; }
        public void SetPixels32(Color32[] colors) { }
        public void SetPixel(int x, int y, Color c) { }
        public void Apply(bool update, bool unreadable) { }
    }
    public struct RenderTextureDescriptor { public bool useMipMap, autoGenerateMips; }
    public enum TextureFormat { RGBA32 }
    public enum RenderTextureFormat { ARGB32 }
    public enum RenderTextureReadWrite { Linear, sRGB }
    public enum TextureWrapMode { Clamp }
    public enum FilterMode { Point, Trilinear }
    public enum HideFlags { DontUnloadUnusedAsset }
    public struct Vector2(float a, float b)
    {
        public float x = a, y = b;
        public static Vector2 operator -(Vector2 a, Vector2 b) => new(a.x - b.x, a.y - b.y);
    }
    public struct Vector4(float a, float b, float c, float d) { public float x = a, y = b, z = c, w = d; }
    public struct Color(float a, float b, float c, float d) { public float r = a, g = b, b = c, a = d; }
    public struct Color32(byte red, byte green, byte blue, byte alpha) { public byte r = red, g = green, b = blue, a = alpha; }
    public static class Time { public static float time, unscaledTime; public static int frameCount; }
    public static class Mathf
    {
        public const float Deg2Rad = (float)(Math.PI / 180);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static float Min(float a, float b) => Math.Min(a, b);
        public static float Cos(float a) => MathF.Cos(a);
        public static float Sin(float a) => MathF.Sin(a);
        public static float Clamp01(float a) => Math.Clamp(a, 0, 1);
        public static int RoundToInt(float a) => (int)MathF.Round(a);
    }
    public static class GL { public static void Clear(bool depth, bool color, Color value) { } }
    public static class Graphics { public static void Blit(RenderTexture src, RenderTexture dest, Material m = null, int pass = 0) { } }
}
