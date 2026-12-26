using System;
using System.Reflection;
using EFT.UI;
using HarmonyLib;

namespace DaCard.Client;

// The equip dialog has an inlined copy of ItemFactory.BriefItemName on EFT 48982.
internal sealed class CardEquipFilterPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(EquipItemWindow), nameof(EquipItemWindow.CheckFilter));

    [PatchPostfix]
    private static void Postfix(EquipItemWindow __instance)
    {
        var filter = __instance._filter;
        var views = __instance._viewList;
        if (string.IsNullOrEmpty(filter) || views == null || CardRegistry.PocketCard(__instance._slot) == null)
            return;
        for (var i = 0; i < views.Count; i++)
        {
            var card = CardNames.Of(views.ItemAt(i));
            if (card == null)
                continue;
            var view = views.ViewAt(i);
            if (view != null)
                view.gameObject.SetActive(CardNames.Name(card).Contains(filter, StringComparison.OrdinalIgnoreCase));
        }
    }
}
