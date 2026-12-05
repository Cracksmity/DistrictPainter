using System;
using CitiesHarmony.API;
using ColossalFramework;
using ICities;
using UnityEngine;

namespace DistrictPainter
{
    /// <summary>Mod entry point discovered by Cities: Skylines (IUserMod). Uses Harmony 2 via CitiesHarmony.API.</summary>
    public sealed class DistrictPainterMod : IUserMod
    {
        public const string Version = "1.0.0";

        public string Name
        {
            get { return Loc.T("mod.name") + " " + Version; }
        }

        public string Description
        {
            get { return Loc.T("mod.desc"); }
        }

        public void OnEnabled()
        {
            Settings.EnsureLoaded();
            HarmonyHelper.DoOnHarmonyReady(delegate
            {
                Patches.Apply();
                if (Singleton<LoadingManager>.exists && Singleton<LoadingManager>.instance.m_loadingComplete)
                {
                    Loader.Initialize();
                }
            });
        }

        public void OnDisabled()
        {
            Loader.Shutdown();
            if (HarmonyHelper.IsHarmonyInstalled)
            {
                Patches.Revert();
            }
        }

        public void OnSettingsUI(UIHelperBase helper)
        {
            Settings.EnsureLoaded();
            UIHelperBase group = helper.AddGroup(Loc.T("opt.group") + " " + Version);

            bool harmonyReady = HarmonyHelper.IsHarmonyInstalled;
            group.AddGroup(harmonyReady ? Loc.T("opt.harmony_ok") : Loc.T("opt.harmony_missing"));

            group.AddCheckbox(Loc.T("opt.hotkey"), Settings.Data.EnableHotkey, delegate(bool v)
            {
                Settings.Data.EnableHotkey = v;
                Settings.Save();
            });

            group.AddButton(Loc.T("opt.resetpos"), delegate
            {
                Settings.Data.ButtonX = -1f;
                Settings.Data.ButtonY = -1f;
                Settings.Data.PanelX = -1f;
                Settings.Data.PanelY = -1f;
                Settings.Save();
                ModController.ResetPositions();
            });

            group.AddButton(Loc.T("opt.clearall"), delegate
            {
                SmartMaskEngine.RestoreAll();
                ColorStore.Reset();
                ColorStore.RefreshAllBuildings();
            });
        }
    }

    /// <summary>Initializes and cleans up runtime components, building lifecycle events, and saved visual rules.</summary>
    public sealed class Loader : LoadingExtensionBase
    {
        private static GameObject s_root;
        private static bool s_eventsHooked;

        public override void OnLevelLoaded(LoadMode mode)
        {
            if (mode == LoadMode.NewTheme || mode == LoadMode.LoadTheme)
            {
                return;
            }
            Initialize();
        }

        public override void OnLevelUnloading()
        {
            Shutdown();
            ColorStore.Reset();
        }

        internal static void Initialize()
        {
            if (s_root != null)
            {
                return;
            }
            try
            {
                Settings.EnsureLoaded();
                if (HarmonyHelper.IsHarmonyInstalled)
                {
                    Patches.Apply();
                }
                else
                {
                    Debug.LogWarning("[DistrictPainter] Harmony 2 not detected! Subscribe to Harmony 2 (Workshop 2040656402).");
                }

                ColorStore.RebuildPrefabCache();
                SmartMaskEngine.ApplySavedRulesAfterLoad();
                HookBuildingEvents();

                s_root = new GameObject("DistrictPainterRoot");
                s_root.AddComponent<ModController>();

                ColorStore.RefreshAllBuildings();
                Debug.Log("[DistrictPainter] " + DistrictPainterMod.Version + " initialized.");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        internal static void Shutdown()
        {
            UnhookBuildingEvents();
            SmartMaskEngine.RestoreAll();
            if (s_root != null)
            {
                UnityEngine.Object.Destroy(s_root);
                s_root = null;
            }
            Settings.Flush();
        }

        private static void HookBuildingEvents()
        {
            if (s_eventsHooked || !Singleton<BuildingManager>.exists)
            {
                return;
            }
            BuildingManager bm = Singleton<BuildingManager>.instance;
            bm.EventBuildingCreated += OnBuildingCreatedOrMoved;
            bm.EventBuildingRelocated += OnBuildingCreatedOrMoved;
            bm.EventBuildingReleased += OnBuildingReleased;
            s_eventsHooked = true;
        }

        private static void UnhookBuildingEvents()
        {
            if (!s_eventsHooked || !Singleton<BuildingManager>.exists)
            {
                s_eventsHooked = false;
                return;
            }
            BuildingManager bm = Singleton<BuildingManager>.instance;
            bm.EventBuildingCreated -= OnBuildingCreatedOrMoved;
            bm.EventBuildingRelocated -= OnBuildingCreatedOrMoved;
            bm.EventBuildingReleased -= OnBuildingReleased;
            s_eventsHooked = false;
        }

        private static void OnBuildingCreatedOrMoved(ushort id)
        {
            if (id != 0 && ColorStore.HasAnyActiveZone())
            {
                ColorStore.RefreshBuilding(id);
            }
        }

        private static void OnBuildingReleased(ushort id)
        {
            ColorStore.OnBuildingReleased(id);
        }
    }
}
