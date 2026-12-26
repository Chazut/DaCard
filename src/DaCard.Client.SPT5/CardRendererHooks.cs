using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace DaCard.Client;

/// <summary>Optional replacement for the scene-wide lookup during texture cleanup.</summary>
public static class CardRendererHooks
{
    private static Action<Renderer> _onAssigned;
    private static Func<Renderer[]> _snapshot;

    public static bool Register(Action<Renderer> onAssigned, Func<Renderer[]> snapshot)
    {
        if (_snapshot != null || onAssigned == null || snapshot == null)
            return false;
        _onAssigned = onAssigned;
        _snapshot = snapshot;
        return true;
    }

    internal static void Notify(Renderer renderer) => _onAssigned?.Invoke(renderer);

    internal static HashSet<Texture> Collect()
    {
        var front = Shader.PropertyToID(CardLayers.LayerFoil);
        var back = Shader.PropertyToID(CardLayers.BackFoil);
        var materials = new Il2CppSystem.Collections.Generic.List<Material>();
        var used = new HashSet<Texture>();
        var renderers = _snapshot?.Invoke() ?? Resources.FindObjectsOfTypeAll<Renderer>().ToArray();
        foreach (var renderer in renderers)
        {
            if (renderer == null || !renderer.gameObject.activeInHierarchy)
                continue;
            renderer.GetSharedMaterials(materials);
            foreach (var material in materials)
            {
                if (material == null || !material.HasProperty(front))
                    continue;
                used.Add(material.GetTexture(front));
                if (material.HasProperty(back))
                    used.Add(material.GetTexture(back));
            }
        }
        return used;
    }
}
