using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using EFT;

namespace DaCard.Client;

// Keep the solo client independent of Fika. Its profile codec has no
// extension field for the custom JSON properties normally handled by SPT.
internal static class FikaCardSync
{
    private static MethodInfo put;
    private static PropertyInfo rawData, position, availableBytes;

    internal static void Enable()
    {
        var fika = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Fika.Core");
        if (fika == null)
            return;

        DaCardReadProfile read = null;
        try
        {
#if SPT5
            const int supportedMajor = 3;
#else
            const int supportedMajor = 2;
#endif
            if (fika.GetName().Version.Major != supportedMajor)
                throw new NotSupportedException($"Expected Fika Core {supportedMajor}.x.");
            var codec = fika.GetType("Fika.Core.Networking.EFTSerializationExtensions", true);
            var writer = fika.GetType("Fika.Core.Networking.LiteNetLib.Utils.NetDataWriter", true);
            var reader = fika.GetType("Fika.Core.Networking.LiteNetLib.Utils.NetDataReader", true);
            var encode = codec.GetMethod("PutEFTProfileDescriptor", [writer, typeof(ProfileDescriptor)]);
            var decode = codec.GetMethod("GetEFTProfileDescriptor", [reader]);
            put = writer.GetMethod("Put", [typeof(byte[])]);
            rawData = reader.GetProperty("RawData");
            position = reader.GetProperty("Position");
            availableBytes = reader.GetProperty("AvailableBytes");
            if (encode?.ReturnType != typeof(void) || decode?.ReturnType != typeof(ProfileDescriptor) ||
                put == null || rawData?.PropertyType != typeof(byte[]) || position?.PropertyType != typeof(int) ||
                availableBytes?.PropertyType != typeof(int))
                throw new MissingMethodException("Incompatible Fika profile codec.");

            read = new DaCardReadProfile(decode);
            read.Enable();
            new DaCardWriteProfile(encode).Enable();
            Plugin.Log.LogInfo("Fika card profile sync enabled");
        }
        catch (Exception ex)
        {
            read?.Disable();
            Plugin.Log.LogWarning($"Fika card profile sync unavailable: {ex.Message}");
        }
    }

    private static Dictionary<string, string> Equipment(ProfileDescriptor profile)
    {
        var items = new Dictionary<string, string>();
        Visit(profile?.Inventory?.Equipment);
        return items;

        void Visit(ItemDescriptor item)
        {
            if (item == null)
                return;
            var tpl = item.TemplateId.ToString();
            if (CardRegistry.IsCard(tpl))
                items[item.Id.ToString()] = tpl;
            if (item.Slots is { } slots)
                for (int i = 0; i < slots.Count; i++)
                    Visit(slots[i]?.ContainedItem);
            if (item.Grids is { } grids)
                for (int i = 0; i < grids.Count; i++)
                    if (grids[i]?.ContainedItems is { } contents)
                        for (int j = 0; j < contents.Count; j++)
                            Visit(contents[j]?.Item);
        }
    }

    private sealed class DaCardWriteProfile(MethodInfo target) : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => target;

        [PatchPostfix]
        private static void Postfix(object __0, ProfileDescriptor __1) => Write(__0, __1);
    }

    private sealed class DaCardReadProfile(MethodInfo target) : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => target;

        [PatchPostfix]
        private static void Postfix(object __0, ProfileDescriptor __result) => Read(__0, __result);
    }

    private static void Write(object writer, ProfileDescriptor profile)
    {
        byte[] data;
        try
        {
            data = FikaCardData.Encode(Equipment(profile));
        }
        catch (Exception ex)
        {
            // Clear any previous card block in Fika's reusable buffer.
            data = FikaCardData.Empty;
            Plugin.Log.LogWarning($"Could not encode Fika card data: {ex.Message}");
        }

        try
        {
            put.Invoke(writer, [data]);
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning($"Could not send Fika card data: {ex.Message}");
        }
    }

    private static void Read(object reader, ProfileDescriptor profile)
    {
        try
        {
            // Peek only. The reader belongs to Fika and may have spare capacity.
            var bytes = (byte[])rawData.GetValue(reader);
            var offset = (int)position.GetValue(reader);
            var remaining = (int)availableBytes.GetValue(reader);
            var payload = FikaCardData.Payload(bytes, offset, remaining);
            if (!payload.IsEmpty)
                FikaCardData.Decode(payload, Equipment(profile));
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning($"Could not read Fika card data: {ex.Message}");
        }
    }
}
