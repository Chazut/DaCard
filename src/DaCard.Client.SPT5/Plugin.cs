using System;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using UnityEngine;

namespace DaCard.Client
{
    [BepInPlugin("com.guro.dacard", "DaCard", "2.1.0")]
    [BepInDependency("com.sptushonka.core")]
    public class Plugin : BasePlugin
    {
        internal new static ManualLogSource Log;
        internal static CardRunner Instance;

        public override void Load()
        {
            Log = base.Log;
            Instance = AddComponent<CardRunner>();
            ClassInjector.RegisterTypeInIl2Cpp<BinderPager>();
            ClassInjector.RegisterTypeInIl2Cpp<BinderPageScroll>();
            ClassInjector.RegisterTypeInIl2Cpp<BinderInRaidError>();
            CardRegistry.Load();
            Enable(
                new ItemReadPatch(),
                new ItemWritePatch(),
                new CardIconHashPatch(),
                new CardPricePatch(),
                new CardNamePatch(),
                new CardEquipFilterPatch(),
                new BinderPocketPatch(),
                new BinderRaidPatch(),
                new ContainerLookupPatch(),
                new CreateItemPatch(),
                new IconShaderPatch(),
                new CardModelSlotsPatch(),
                new BinderSlotPatch(),
                new BinderWindowPatch(),
                new BinderSlotsPatch(),
                new PackButtonPatch(),
                new PackOpenPatch(),
                new GridItemNamePatch(),
                new InspectCaptionPatch());
            WorldCamera.Enable();
            Log.LogInfo($"DaCard 2.1.0 loaded, {CardRegistry.Count} card(s) from the server");
            ModulePatch.Summarise("DaCard");
        }

        private static void Enable(params ModulePatch[] patches)
        {
            foreach (var patch in patches)
            {
                try
                {
                    patch.Enable();
                }
                catch (Exception e)
                {
                    Log.LogError($"Could not enable {patch.GetType().Name}: {e.Message}");
                }
            }
        }
    }

    public sealed class CardRunner : MonoBehaviour
    {
        public CardRunner(IntPtr pointer) : base(pointer) { }

        private void Update()
        {
            CardAnimator.Tick();
            CardLayers.Tick();
        }
    }
}
