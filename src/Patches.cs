using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace DistrictPainter
{
    /// <summary>Harmony 2 patches hooking CS1's building color, material render, and district border events.</summary>
    internal static class Patches
    {
        private const string HarmonyId = "com.districtpainter.cs1";
        private static bool s_patched;

        // Current building ID being rendered inside BuildingAI.RenderMeshes (main render thread only)
        private static ushort s_activeRenderBuildingID;

        public static bool IsPatched
        {
            get { return s_patched; }
        }

        public static void Apply()
        {
            if (s_patched)
            {
                return;
            }
            try
            {
                Harmony harmony = new Harmony(HarmonyId);

                // 1. BuildingAI.GetColor -> overrides building tint when infoMode == InfoMode.None
                MethodInfo getColor = typeof(BuildingAI).GetMethod(
                    "GetColor",
                    BindingFlags.Public | BindingFlags.Instance,
                    null,
                    new Type[]
                    {
                        typeof(ushort),
                        typeof(Building).MakeByRefType(),
                        typeof(InfoManager.InfoMode),
                        typeof(InfoManager.SubInfoMode)
                    },
                    null);
                if (getColor != null)
                {
                    harmony.Patch(
                        getColor,
                        postfix: new HarmonyMethod(typeof(Patches), "GetColorPostfix"));
                }
                else
                {
                    Debug.LogError("[DistrictPainter] Could not locate BuildingAI.GetColor!");
                }

                // 2. BuildingAI.RenderMeshes -> tracks active buildingID for sub-mesh RenderMesh calls
                MethodInfo renderMeshes = typeof(BuildingAI).GetMethod(
                    "RenderMeshes",
                    BindingFlags.Public | BindingFlags.Instance,
                    null,
                    new Type[]
                    {
                        typeof(RenderManager.CameraInfo),
                        typeof(ushort),
                        typeof(Building).MakeByRefType(),
                        typeof(int),
                        typeof(RenderManager.Instance).MakeByRefType()
                    },
                    null);
                if (renderMeshes != null)
                {
                    harmony.Patch(
                        renderMeshes,
                        prefix: new HarmonyMethod(typeof(Patches), "RenderMeshesPrefix"),
                        postfix: new HarmonyMethod(typeof(Patches), "RenderMeshesPostfix"));
                }

                // 3. BuildingAI.RenderMesh (5-param main mesh) -> per-instance derived material swap (smart mask / lighten)
                MethodInfo renderMeshMain = typeof(BuildingAI).GetMethod(
                    "RenderMesh",
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    new Type[]
                    {
                        typeof(RenderManager.CameraInfo),
                        typeof(ushort),
                        typeof(Building).MakeByRefType(),
                        typeof(BuildingInfo),
                        typeof(RenderManager.Instance).MakeByRefType()
                    },
                    null);
                if (renderMeshMain != null)
                {
                    harmony.Patch(
                        renderMeshMain,
                        prefix: new HarmonyMethod(typeof(Patches), "RenderMeshMainPrefix"),
                        postfix: new HarmonyMethod(typeof(Patches), "RenderMeshMainPostfix"));
                }

                // 4. BuildingAI.RenderMesh (7-param sub-mesh) -> per-instance derived material swap for sub-meshes
                MethodInfo renderMeshSub = typeof(BuildingAI).GetMethod(
                    "RenderMesh",
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    new Type[]
                    {
                        typeof(RenderManager.CameraInfo),
                        typeof(Building).MakeByRefType(),
                        typeof(BuildingInfo),
                        typeof(BuildingInfoBase),
                        typeof(Matrix4x4),
                        typeof(RenderManager.Instance).MakeByRefType(),
                        typeof(bool)
                    },
                    null);
                if (renderMeshSub != null)
                {
                    harmony.Patch(
                        renderMeshSub,
                        prefix: new HarmonyMethod(typeof(Patches), "RenderMeshSubPrefix"),
                        postfix: new HarmonyMethod(typeof(Patches), "RenderMeshSubPostfix"));
                }

                // 5. DistrictManager.AreaModified & ParksAreaModified -> auto-refresh building colors when painting zones
                MethodInfo areaMod = typeof(DistrictManager).GetMethod(
                    "AreaModified",
                    BindingFlags.Public | BindingFlags.Instance);
                if (areaMod != null)
                {
                    harmony.Patch(
                        areaMod,
                        postfix: new HarmonyMethod(typeof(Patches), "ZoneAreaModifiedPostfix"));
                }

                MethodInfo parkAreaMod = typeof(DistrictManager).GetMethod(
                    "ParksAreaModified",
                    BindingFlags.Public | BindingFlags.Instance);
                if (parkAreaMod != null)
                {
                    harmony.Patch(
                        parkAreaMod,
                        postfix: new HarmonyMethod(typeof(Patches), "ZoneAreaModifiedPostfix"));
                }

                // 6. DistrictManager.ReleaseDistrictImplementation & ReleaseParkImplementation -> clean deleted zones
                MethodInfo relDist = typeof(DistrictManager).GetMethod(
                    "ReleaseDistrictImplementation",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                if (relDist != null)
                {
                    harmony.Patch(
                        relDist,
                        postfix: new HarmonyMethod(typeof(Patches), "ReleaseDistrictPostfix"));
                }

                MethodInfo relPark = typeof(DistrictManager).GetMethod(
                    "ReleaseParkImplementation",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                if (relPark != null)
                {
                    harmony.Patch(
                        relPark,
                        postfix: new HarmonyMethod(typeof(Patches), "ReleaseParkPostfix"));
                }

                s_patched = true;
                Debug.Log("[DistrictPainter] Harmony patches applied.");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        public static void Revert()
        {
            if (!s_patched)
            {
                return;
            }
            try
            {
                Harmony harmony = new Harmony(HarmonyId);
                harmony.UnpatchAll(HarmonyId);
                s_patched = false;
                Debug.Log("[DistrictPainter] Harmony patches reverted.");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        private static void GetColorPostfix(
            ushort buildingID,
            ref Building data,
            InfoManager.InfoMode infoMode,
            ref Color __result)
        {
            if (infoMode != InfoManager.InfoMode.None)
            {
                return;
            }
            Color resolved;
            if (ColorResolver.TryResolveColor(buildingID, ref data, out resolved))
            {
                __result = resolved;
            }
        }

        private static void RenderMeshesPrefix(ushort buildingID)
        {
            s_activeRenderBuildingID = buildingID;
        }

        private static void RenderMeshesPostfix()
        {
            s_activeRenderBuildingID = 0;
        }

        private static void RenderMeshMainPrefix(
            ushort buildingID,
            ref Building data,
            BuildingInfo info,
            ref Material __state)
        {
            __state = null;
            if (info == null || info.m_material == null)
            {
                return;
            }
            bool forceMask;
            float lighten;
            if (!ColorResolver.TryGetVisualOverrides(buildingID, ref data, info, out forceMask, out lighten))
            {
                return;
            }
            Material derived = SmartMaskEngine.GetDerivedMaterial(info, forceMask, lighten);
            if (derived != null && derived != info.m_material)
            {
                __state = info.m_material;
                info.m_material = derived;
            }
        }

        private static void RenderMeshMainPostfix(BuildingInfo info, Material __state)
        {
            if (__state != null && info != null)
            {
                info.m_material = __state;
            }
        }

        private static void RenderMeshSubPrefix(
            ref Building data,
            BuildingInfo info,
            BuildingInfoBase subInfo,
            ref Material __state)
        {
            __state = null;
            ushort buildingID = s_activeRenderBuildingID;
            if (buildingID == 0 || info == null || subInfo == null || subInfo.m_material == null)
            {
                return;
            }
            bool forceMask;
            float lighten;
            if (!ColorResolver.TryGetVisualOverrides(buildingID, ref data, info, out forceMask, out lighten))
            {
                return;
            }
            Material derived = SmartMaskEngine.GetDerivedMaterial(subInfo, forceMask, lighten);
            if (derived != null && derived != subInfo.m_material)
            {
                __state = subInfo.m_material;
                subInfo.m_material = derived;
            }
        }

        private static void RenderMeshSubPostfix(BuildingInfoBase subInfo, Material __state)
        {
            if (__state != null && subInfo != null)
            {
                subInfo.m_material = __state;
            }
        }

        private static void ZoneAreaModifiedPostfix()
        {
            if (ColorStore.HasAnyActiveZone())
            {
                ColorStore.QueueFullRefresh();
            }
        }

        private static void ReleaseDistrictPostfix(byte district)
        {
            if (district > 0 && district < ColorStore.MaxZones && ColorStore.Districts[district] != null)
            {
                ColorStore.Districts[district] = null;
                ColorStore.Version++;
                ColorStore.QueueFullRefresh();
            }
        }

        private static void ReleaseParkPostfix(byte park)
        {
            if (park > 0 && park < ColorStore.MaxZones && ColorStore.Parks[park] != null)
            {
                ColorStore.Parks[park] = null;
                ColorStore.Version++;
                ColorStore.QueueFullRefresh();
            }
        }
    }
}
