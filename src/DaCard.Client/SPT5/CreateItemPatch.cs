using System;
using System.Reflection;
using System.Threading.Tasks;
using Diz.Jobs;
using EFT;
using EFT.InventoryLogic;
using HarmonyLib;
using UnityEngine;
using ModelTask = Il2CppSystem.Threading.Tasks.Task<UnityEngine.GameObject>;

namespace DaCard.Client;

internal sealed class CreateItemPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(ObjectsFactory), nameof(ObjectsFactory.CreateItemAsync));

    [PatchPostfix]
    private static void Postfix(Item item, YieldDelegate yield, ref ModelTask __result)
    {
        if (item == null || __result == null)
            return;
        var templateId = item.StringTemplateId;
        var binder = CardRegistry.IsBinder(templateId);
        var pack = PackRegistry.IsPack(templateId);
        if (!binder && !pack && !CardRegistry.IsCard(templateId))
            return;

        try
        {
            MainThread.VerifyAccess();
            var stamp = pack || binder ? null : CardCopies.Get(item);
            var id = item.Id;
            var prepare = !pack && yield != null && !yield.Equals(JobYieldPriority.Immediate);
            var created = __result.AsManaged();
            __result = ApplyAsync(created, templateId, id, stamp, binder, pack, prepare).ToIl2Cpp();
        }
        catch (Exception ex)
        {
            Plugin.Log.LogError($"Could not schedule card model {templateId}: {ex}");
        }
    }

    private static async Task<GameObject> ApplyAsync(Task<GameObject> created, string templateId, string itemId,
        CardStamp stamp, bool binder, bool pack, bool prepare)
    {
        // Preserve the original game's completion and error result. Only decorate a successful model.
        var model = await created;
        try
        {
            if (model == null)
                return model;
            if (prepare)
            {
                await (binder ? CardRegistry.PrepareBinder(templateId) : CardRegistry.PrepareCard(stamp));
                await FrameBudget.Turn();
                if (model == null)
                    return model;
            }

            var start = FrameBudget.Start();
            if (binder)
                CardRegistry.ApplyBinder(model, templateId);
            else if (pack)
                PackRegistry.Apply(model, templateId);
            else
                CardRegistry.Apply(model, stamp, itemId);
            if (prepare)
                FrameBudget.Spend(start);
        }
        catch (Exception ex)
        {
            Plugin.Log.LogError($"Could not apply card model {templateId}: {ex}");
        }
        return model;
    }
}
