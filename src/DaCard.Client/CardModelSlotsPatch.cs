using System.Reflection;
#if SPT5
using Task = Il2CppSystem.Threading.Tasks.Task;
#else
using System.Threading.Tasks;
#endif
using EFT;
using EFT.InventoryLogic;
using HarmonyLib;

namespace DaCard.Client
{
    internal class CardModelSlotsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(ObjectsFactory), nameof(ObjectsFactory.AttachMods));

        [PatchPrefix]
        private static bool Prefix(ContainerCollection containerCollection, ref Task __result)
        {
            var templateId = containerCollection?.StringTemplateId;
            if (!CardRegistry.IsCard(templateId) && !CardRegistry.IsBinder(templateId))
                return true;
            __result = Task.CompletedTask;
            return false;
        }
    }
}
