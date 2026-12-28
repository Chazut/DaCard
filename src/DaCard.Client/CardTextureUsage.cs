using System;
using System.Collections.Generic;
using System.Diagnostics;
#if SPT5
using System.Linq;
#endif
using UnityEngine;

namespace DaCard.Client
{
    // Carried along when Unity clones a card for an icon or an inspect preview.
    // Enabling a pooled copy registers its own renderers, not those of its source.
#if !SPT5
    [DisallowMultipleComponent]
#endif
    internal sealed class CardTextureUsage : MonoBehaviour
    {
        private static readonly HashSet<Renderer> Active = new HashSet<Renderer>();
        private static readonly List<Renderer> Destroyed = new List<Renderer>();
#if SPT5
        private static readonly Il2CppSystem.Collections.Generic.List<Material> Materials = new();
#else
        private static readonly List<Material> Materials = new();
#endif
        private static readonly HashSet<Texture> Used = new HashSet<Texture>();
        private static readonly int FrontId = Shader.PropertyToID(CardLayers.LayerFoil);
        private static readonly int BackId = Shader.PropertyToID(CardLayers.BackFoil);
        private static int _scans, _maxRenderers;
        private static double _maxMilliseconds;
        private static float _nextReport;

        private static bool _fallback;
        [NonSerialized] private Renderer[] _renderers;

#if SPT5
        public CardTextureUsage(IntPtr pointer) : base(pointer) { }

        internal static void RegisterTracker()
        {
            try { ClassInjector.RegisterTypeInIl2Cpp<CardTextureUsage>(); }
            catch (Exception ex) { Fail(ex); }
        }
#endif

        internal static void Track(Renderer renderer)
        {
            if (_fallback) return;
            try
            {
                var tracker = renderer.GetComponent<CardTextureUsage>();
                if (tracker == null)
                    tracker = renderer.gameObject.AddComponent<CardTextureUsage>();
                if (tracker == null)
                    throw new InvalidOperationException("Unity rejected the card tracker.");
                if (renderer.gameObject.activeInHierarchy && !Active.Contains(renderer))
                {
                    if (!tracker.isActiveAndEnabled)
                        throw new InvalidOperationException("Card tracker disabled on an active model.");
                    tracker.OnEnable();
                }
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void OnEnable()
        {
            // Resolve components on this instance each time, including after cloning.
            if (_fallback) return;
            try
            {
                OnDisable();
#if SPT5
                _renderers = GetComponents<Renderer>().ToArray();
#else
                _renderers = GetComponents<Renderer>();
#endif
                foreach (var renderer in _renderers)
                    Active.Add(renderer);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void OnDisable()
        {
            if (_renderers == null)
                return;
            foreach (var renderer in _renderers)
                Active.Remove(renderer);
            _renderers = null;
        }

        private void OnDestroy() => OnDisable();

        // If a renderer cannot be tracked, retain the original behavior for
        // this session rather than releasing textures that might still be visible.
        private static void Fail(Exception ex)
        {
            if (_fallback) return;
            _fallback = true;
            Active.Clear();
            Plugin.Log.LogWarning("Card tracking unavailable. Falling back to scene lookups. " + ex);
        }

        // Borrowed until the next call. Materials are read again so shader replacement,
        // material copies and reused card models cannot leave stale texture references.
        internal static HashSet<Texture> Collect()
        {
            var started = Stopwatch.GetTimestamp();
            Used.Clear();
            Destroyed.Clear();
            var visited = 0;
            IEnumerable<Renderer> renderers = Active;
            if (_fallback)
                renderers = Resources.FindObjectsOfTypeAll<Renderer>();
            foreach (var renderer in renderers)
            {
                if (renderer == null)
                {
                    Destroyed.Add(renderer);
                    continue;
                }
                if (!renderer.gameObject.activeInHierarchy)
                    continue;
                visited++;
                Materials.Clear();
                renderer.GetSharedMaterials(Materials);
                foreach (var material in Materials)
                {
                    if (material == null || !material.HasProperty(FrontId))
                        continue;
                    Used.Add(material.GetTexture(FrontId));
                    if (material.HasProperty(BackId))
                        Used.Add(material.GetTexture(BackId));
                }
            }
            foreach (var renderer in Destroyed)
                Active.Remove(renderer);
            Destroyed.Clear();
            Materials.Clear();
            Report(visited, (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency);
            return Used;
        }

        private static void Report(int renderers, double milliseconds)
        {
            _scans++;
            if (renderers > _maxRenderers) _maxRenderers = renderers;
            if (milliseconds > _maxMilliseconds) _maxMilliseconds = milliseconds;
            if (Time.unscaledTime < _nextReport)
                return;
            _nextReport = Time.unscaledTime + 60f;
            Plugin.Log.LogInfo($"Card texture scan: scans={_scans}, maxCardRenderers={_maxRenderers}, maxMs={_maxMilliseconds:F3}, frame={Time.frameCount}");
            _scans = _maxRenderers = 0;
            _maxMilliseconds = 0;
        }
    }
}
