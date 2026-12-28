using System;
using BepInEx;
using BepInEx.Logging;
#if SPT5
using BepInEx.Unity.IL2CPP;
using UnityEngine;
#endif

namespace DaCard.Client
{
    [BepInPlugin("com.guro.dacard", "DaCard", Build.Version)]
    [BepInDependency("com.fika.core", BepInDependency.DependencyFlags.SoftDependency)]
#if SPT5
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
            CardTextureUsage.RegisterTracker();
            Initialize();
            ModulePatch.Summarise("DaCard");
        }
#else
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        internal static Plugin Instance;

        private void Awake()
        {
            Log = Logger;
            Instance = this;
            Initialize();
        }
#endif

        private static void Initialize()
        {
            CardRegistry.Load();
            Enable(
                new ItemReadPatch(),
                new ItemWritePatch(),
                new CardIconHashPatch(),
                new CardPricePatch(),
                new CardNamePatch(),
#if SPT5
                new CardEquipFilterPatch(),
#endif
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
            FikaCardSync.Enable();
            Log.LogInfo($"DaCard {Build.Version} loaded, {CardRegistry.Count} card(s) from the server");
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

#if SPT5
    }

    public sealed class CardRunner : MonoBehaviour
    {
        public CardRunner(IntPtr pointer) : base(pointer) { }
#endif
        private void Update()
        {
            CardAnimator.Tick();
            CardLayers.Tick();
        }
    }
}
