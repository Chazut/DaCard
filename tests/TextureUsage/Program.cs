using System.Reflection;
using DaCard.Client;
using UnityEngine;
using Object = UnityEngine.Object;

internal static class Program
{
    private static int _checks;
    private static readonly Dictionary<string, CardLayers.Stack> Stacks =
        (Dictionary<string, CardLayers.Stack>)typeof(CardLayers).GetField("Stacks", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        _checks++;
    }

    private static void Advance(float seconds)
    {
        Time.time += seconds;
        Time.unscaledTime += seconds;
        Time.frameCount++;
        CardLayers.Tick();
    }

    private static CardLayers.Stack Stack(string key)
    {
        var s = new CardLayers.Stack
        {
            Key = key, Card = new CardManifestEntry { Tpl = key }, Front = new(), Back = new(),
            FrontColor = new(), FrontFoil = new(), FrontNormal = new(),
            BackColor = new(), BackFoil = new(), BackNormal = new(), Dirty = false,
            LastSeen = Time.time
        };
        foreach (var t in s.Textures) t.Create();
        Stacks[key] = s;
        return s;
    }

    private static Renderer Card(CardLayers.Stack stack, bool active = true)
    {
        var go = new GameObject();
        go.SetActive(active);
        var renderer = go.AddComponent<Renderer>();
        var material = new Material(new Shader());
        CardLayers.Apply(material, stack, "_front", "_back");
        renderer.sharedMaterial = material;
        CardTextureUsage.Track(renderer);
        return renderer;
    }

    public static void Main()
    {
        typeof(CardLayers).GetField("_composite", BindingFlags.Static | BindingFlags.NonPublic)
            .SetValue(null, new Material(new Shader()));

        // Reproduce an idle card cache in a large raid scene. World size must not
        // affect the cleanup, and texture release must still happen.
        for (var i = 0; i < 20000; i++)
            new GameObject().AddComponent<Renderer>().sharedMaterial = new Material(new Shader());
        var unused = Stack("unused");
        var inactive = Card(unused, false);
        Advance(31);
        Check(unused.Idle && unused.Textures.All(t => !t.IsCreated()), "Unused GPU textures were not released");
        Check(Resources.GlobalScans == 0 && Renderer.MaterialReads == 0, "Cleanup scanned unrelated scene renderers");
        for (var i = 0; i < 12; i++) Advance(6);
        Check(Resources.GlobalScans == 0 && Renderer.MaterialReads == 0, "Idle cache restarted a scene scan");

        // A pooled card comes back with the same texture objects and contents rebuilt.
        var frontIdentity = unused.FrontFoil;
        inactive.gameObject.SetActive(true);
        Advance(6);
        Check(!unused.Idle && unused.Textures.All(t => t.IsCreated()), "Pooled active card did not rebuild");
        Check(ReferenceEquals(frontIdentity, unused.FrontFoil), "Pooled card lost its material's texture identity");
        Check(!unused.Dirty, "Pooled card was restored without rebuilding its contents");

        // Inspect previews clone both the object and its materials. No original
        // model is recorded in Stack.Models, so only the clone can keep it alive.
        var cloneStack = Stack("preview");
        var source = Card(cloneStack);
        var preview = source.gameObject.Clone().GetComponent<Renderer>();
        preview.sharedMaterial = new Material(source.sharedMaterial);
        source.gameObject.SetActive(false);
        Advance(31);
        Check(!cloneStack.Idle && cloneStack.Textures.All(t => t.IsCreated()), "Cloned inspect material lost its textures");
        var before = Renderer.MaterialReads;
        CardTextureUsage.Track(preview);
        CardTextureUsage.Track(preview);
        CardTextureUsage.Collect();
        Check(Renderer.MaterialReads - before == 2, "Duplicate registration scanned a card more than once");

        // Material changes on a pooled renderer are observed, without retaining
        // the old variant or overlooking use of the back-side texture.
        var replacement = Stack("replacement");
        var backOnly = new Material(new Shader());
        backOnly.SetTexture(CardLayers.LayerFoil, null);
        backOnly.SetTexture(CardLayers.BackFoil, replacement.BackFoil);
        preview.sharedMaterial = backOnly;
        Advance(31);
        Check(cloneStack.Idle, "Old material kept an unused variant alive");
        Check(!replacement.Idle, "Back-side texture use was overlooked");
        preview.sharedMaterial = null;
        Advance(31);
        Check(replacement.Idle, "Null/replaced material retained old textures");

        // Destroying a renderer before its tracker leaves no stale registration.
        Object.Destroy(preview);
        CardTextureUsage.Collect();
        before = Renderer.MaterialReads;
        CardTextureUsage.Collect();
        Check(Renderer.MaterialReads - before == 1, "Destroyed renderer remained in the active set");
        Object.Destroy(preview.gameObject);
        inactive.gameObject.SetActive(false);
        Advance(31);
        Check(unused.Idle, "Deactivated pooled card retained GPU allocation");
        Object.Destroy(inactive.gameObject);
        before = Renderer.MaterialReads;
        CardTextureUsage.Collect();
        Check(Renderer.MaterialReads == before, "Destroyed scene left tracked renderers behind");

        // An inactive clone registers only its own components when later enabled.
        var delayed = Stack("delayed");
        var delayedSource = Card(delayed, false);
        var delayedClone = delayedSource.gameObject.Clone();
        Advance(31);
        Check(delayed.Idle, "Inactive clone prevented release");
        delayedClone.SetActive(true);
        Advance(6);
        Check(!delayed.Idle && delayed.Textures.All(t => t.IsCreated()), "Inactive clone failed to register after activation");
        // Unity may recreate a released texture while drawing. Keep that fallback.
        delayedClone.SetActive(false);
        Advance(31);
        delayed.FrontFoil.Create();
        Advance(1);
        Check(!delayed.Idle && delayed.Textures.All(t => t.IsCreated()), "Engine-recreated texture recovery regressed");
        foreach (var t in delayed.Textures) t.Release();
        Advance(1);
        Check(delayed.Textures.All(t => t.IsCreated()), "Graphics-device reset did not restore live textures");
        Object.Destroy(delayedClone);
        Object.Destroy(delayedSource.gameObject);

        // Retain the existing faster eviction above the live-stack limit.
        Stacks.Clear();
        for (var i = 0; i < 33; i++) Stack("crowded" + i);
        Advance(6);
        Check(Stacks.Values.Count(s => s.Idle) == 1, "Crowded cache eviction changed");
        Advance(31);
        Check(Stacks.Values.All(s => s.Idle), "Normal timeout no longer clears the cache");
        Check(Resources.GlobalScans == 0, "Global renderer scan returned");
        Check(Plugin.Log.Messages.Any(x => x.Contains("Card texture scan:")), "Scan timing was not reported");

        var first = Stack("first");
        var second = Stack("second");
        var shared = Card(first).gameObject;
        var next = shared.AddComponent<Renderer>();
        next.sharedMaterial = new Material(new Shader());
        next.sharedMaterial.SetTexture(CardLayers.LayerFoil, second.FrontFoil);
        CardTextureUsage.Track(next);
        var active = CardTextureUsage.Collect();
        Check(active.Contains(first.FrontFoil) && active.Contains(second.FrontFoil), "A second renderer displaced the first");
        Check(Resources.GlobalScans == 0, "Multi-renderer cards triggered global scans");

        var protectedCard = Stack("failed");
        var rejected = new GameObject { RejectTracker = true }.AddComponent<Renderer>();
        rejected.sharedMaterial = new Material(new Shader());
        rejected.sharedMaterial.SetTexture(CardLayers.LayerFoil, protectedCard.FrontFoil);
        CardTextureUsage.Track(rejected);
        CardTextureUsage.Track(rejected);
        Check(CardTextureUsage.Collect().Contains(protectedCard.FrontFoil), "Fallback lost the untracked card");
        Check(Resources.GlobalScans == 1, "Fallback did not perform one scene scan");
        Check(Plugin.Log.Messages.Count(x => x.Contains("Card tracking unavailable")) == 1, "Expected one fallback warning");
        Console.WriteLine($"PASS - {_checks} checks with 20,000 unrelated renderers. Only the forced tracker failure used a global scan.");
    }
}
