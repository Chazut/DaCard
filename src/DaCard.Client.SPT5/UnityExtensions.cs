using UnityEngine;

namespace DaCard.Client;

internal static class UnityExtensions
{
    // Use the native byte-array overload. The span-based overload requires an IL2CPP ref struct.
    internal static bool LoadImage(this Texture2D texture, byte[] png, bool markNonReadable)
    {
        if (!ImageConversion.LoadImage(texture, (Il2CppStructArray<byte>)png))
            return false;
        if (markNonReadable && texture.isReadable)
            texture.Apply(false, true);
        return true;
    }
}
