using ColossalFramework;
using UnityEngine;

namespace DistrictPainter
{
    internal enum ColorSource
    {
        Vanilla = 0,
        District = 1,
        Park = 2,
        Manual = 3
    }

    /// <summary>
    /// Resolves effective color and visual override flags (smart mask / diffuse lighten) for any building instance.
    /// Zero allocations and safe to call from render and simulation threads.
    /// </summary>
    internal static class ColorResolver
    {
        public static bool TryResolveColor(ushort buildingID, ref Building data, out Color color)
        {
            ColorSource src;
            return TryResolveColor(buildingID, ref data, out color, out src);
        }

        public static bool TryResolveColor(ushort buildingID, ref Building data, out Color color, out ColorSource source)
        {
            color = Color.white;
            source = ColorSource.Vanilla;

            if (buildingID == 0 || buildingID >= ColorStore.MaxBuildings)
            {
                return false;
            }

            // 1. Direct manual override on this building
            if ((ColorStore.BuildingFlags[buildingID] & ColorStore.FlagHasColor) != 0)
            {
                color = ColorStore.BuildingColors[buildingID];
                source = ColorSource.Manual;
                return true;
            }

            // 1b. Inherited manual override from parent building (for multi-part sub-buildings)
            ushort rootID = GetRootFast(buildingID, ref data);
            if (rootID != buildingID && (ColorStore.BuildingFlags[rootID] & ColorStore.FlagHasColor) != 0)
            {
                color = ColorStore.BuildingColors[rootID];
                source = ColorSource.Manual;
                return true;
            }

            // 2. Park Area / Campus palette (takes precedence over outer city district)
            if (Singleton<DistrictManager>.exists)
            {
                DistrictManager dm = Singleton<DistrictManager>.instance;
                Vector3 pos = data.m_position;

                byte park = dm.GetPark(pos);
                if (park > 0 && park < ColorStore.MaxZones)
                {
                    ZonePalette zp = ColorStore.Parks[park];
                    if (zp != null && zp.Enabled)
                    {
                        color = zp.PickColor(rootID);
                        source = ColorSource.Park;
                        return true;
                    }
                }

                // 3. City District palette
                byte district = dm.GetDistrict(pos);
                if (district > 0 && district < ColorStore.MaxZones)
                {
                    ZonePalette zd = ColorStore.Districts[district];
                    if (zd != null && zd.Enabled)
                    {
                        color = zd.PickColor(rootID);
                        source = ColorSource.District;
                        return true;
                    }
                }
            }

            // 4. Fallback: if this prefab's LOD/shared _ACIMap had its smart mask unlocked
            //    on a prefab that originally had NO vanilla color variations, return pure white
            //    so unpainted buildings outside painted districts remain 100% vanilla!
            BuildingInfo info = data.Info;
            if (info != null && SmartMaskEngine.ShouldNeutralizeUnpainted(info))
            {
                color = Color.white;
                source = ColorSource.Vanilla;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Determines whether a building instance needs per-instance derived material (smart mask and/or diffuse lightening).
        /// Returns false immediately for untouched buildings so close-up rendering stays zero-overhead.
        /// </summary>
        public static bool TryGetVisualOverrides(
            ushort buildingID,
            ref Building data,
            BuildingInfo info,
            out bool forceMask,
            out float lightenStrength)
        {
            forceMask = false;
            lightenStrength = 0f;

            if (buildingID == 0 || buildingID >= ColorStore.MaxBuildings || info == null)
            {
                return false;
            }

            ushort rootID = GetRootFast(buildingID, ref data);
            byte bFlags = ColorStore.BuildingFlags[buildingID];
            byte rFlags = (rootID != buildingID) ? ColorStore.BuildingFlags[rootID] : (byte)0;

            bool hasBuildingForce = (bFlags & ColorStore.FlagForceMaskSet) != 0;
            bool hasRootForce = (rFlags & ColorStore.FlagForceMaskSet) != 0;
            bool hasBuildingLighten = (bFlags & ColorStore.FlagLightenSet) != 0;
            bool hasRootLighten = (rFlags & ColorStore.FlagLightenSet) != 0;

            // Prefab-level rule
            byte pFlags;
            float pLighten;
            if (ColorStore.GetPrefabFastFlags(info.m_prefabDataIndex, out pFlags, out pLighten))
            {
                if ((pFlags & ColorStore.PrefabFlagForceMask) != 0)
                {
                    forceMask = true;
                }
                if ((pFlags & ColorStore.PrefabFlagLighten) != 0)
                {
                    lightenStrength = pLighten;
                }
            }

            // Zone-level rule (only applies if the zone palette is enabled)
            if (Singleton<DistrictManager>.exists)
            {
                DistrictManager dm = Singleton<DistrictManager>.instance;
                Vector3 pos = data.m_position;

                ZonePalette activeZone = null;
                byte park = dm.GetPark(pos);
                if (park > 0 && park < ColorStore.MaxZones && ColorStore.Parks[park] != null && ColorStore.Parks[park].Enabled)
                {
                    activeZone = ColorStore.Parks[park];
                }
                else
                {
                    byte district = dm.GetDistrict(pos);
                    if (district > 0 && district < ColorStore.MaxZones && ColorStore.Districts[district] != null && ColorStore.Districts[district].Enabled)
                    {
                        activeZone = ColorStore.Districts[district];
                    }
                }

                if (activeZone != null)
                {
                    if (activeZone.ForceMask)
                    {
                        forceMask = true;
                    }
                    if (activeZone.LightenEnabled && activeZone.LightenStrength > lightenStrength)
                    {
                        lightenStrength = activeZone.LightenStrength;
                    }
                }
            }

            // Building-level overrides have top priority
            if (hasBuildingForce)
            {
                forceMask = (bFlags & ColorStore.FlagForceMaskVal) != 0;
            }
            else if (hasRootForce)
            {
                forceMask = (rFlags & ColorStore.FlagForceMaskVal) != 0;
            }

            if (hasBuildingLighten)
            {
                lightenStrength = ColorStore.BuildingLighten[buildingID] / 255f;
            }
            else if (hasRootLighten)
            {
                lightenStrength = ColorStore.BuildingLighten[rootID] / 255f;
            }

            // Only swap material if this building is actually painted (manual or zone) OR explicitly forced at prefab/building level
            if (!forceMask && lightenStrength <= 0.01f)
            {
                return false;
            }

            // If lighten came from a prefab rule, only apply lighten on painted buildings unless user explicitly enabled prefab-wide lighten.
            return true;
        }

        private static ushort GetRootFast(ushort buildingID, ref Building data)
        {
            ushort parent = data.m_parentBuilding;
            if (parent == 0 || parent == buildingID || parent >= ColorStore.MaxBuildings)
            {
                return buildingID;
            }
            if (!Singleton<BuildingManager>.exists)
            {
                return buildingID;
            }
            Building[] buf = Singleton<BuildingManager>.instance.m_buildings.m_buffer;
            ushort cur = parent;
            for (int guard = 0; guard < 15; guard++)
            {
                ushort p = buf[cur].m_parentBuilding;
                if (p == 0 || p == cur || p >= ColorStore.MaxBuildings)
                {
                    break;
                }
                cur = p;
            }
            return cur;
        }
    }
}
