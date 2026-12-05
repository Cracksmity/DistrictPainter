using System;
using System.Collections.Generic;
using ColossalFramework;
using UnityEngine;

namespace DistrictPainter
{
    /// <summary>Palette and visual settings attached to a single city District or Park Area.</summary>
    internal sealed class ZonePalette
    {
        public const int MaxColors = 6;

        public bool Enabled;
        public Color32[] Colors;
        public float Intensity = 1f;
        public int Seed = 1;
        public bool ForceMask;
        public bool LightenEnabled;
        public float LightenStrength = 0.55f;

        public ZonePalette()
        {
            ApplyPreset(Palettes.All[0]);
        }

        public void ApplyPreset(Palettes.Preset preset)
        {
            if (preset == null || preset.Colors == null || preset.Colors.Length == 0)
            {
                Colors = new Color32[] { new Color32(244, 166, 186, 255) };
                return;
            }
            int len = Mathf.Min(preset.Colors.Length, MaxColors);
            Color32[] copy = new Color32[len];
            Array.Copy(preset.Colors, copy, len);
            Colors = copy;
        }

        public ZonePalette Clone()
        {
            ZonePalette z = new ZonePalette();
            z.Enabled = Enabled;
            z.Intensity = Intensity;
            z.Seed = Seed;
            z.ForceMask = ForceMask;
            z.LightenEnabled = LightenEnabled;
            z.LightenStrength = LightenStrength;
            if (Colors != null && Colors.Length > 0)
            {
                z.Colors = new Color32[Colors.Length];
                Array.Copy(Colors, z.Colors, Colors.Length);
            }
            return z;
        }

        public Color PickColor(ushort buildingID)
        {
            Color32[] cols = Colors;
            if (cols == null || cols.Length == 0)
            {
                return Color.white;
            }
            int idx = Palettes.PickIndex(buildingID, Seed, cols.Length);
            return Palettes.ApplyIntensity(cols[idx], Intensity);
        }
    }

    /// <summary>Per-prefab visual overrides (smart mask & diffuse lightening across all instances of a model).</summary>
    internal sealed class PrefabVisualRule
    {
        public bool ForceMask;
        public bool LightenEnabled;
        public float LightenStrength = 0.55f;

        public bool HasAny
        {
            get { return ForceMask || (LightenEnabled && LightenStrength > 0.01f); }
        }
    }

    /// <summary>
    /// Lock-free O(1) runtime store for all district/park palettes, building overrides, and prefab rules.
    /// Fixed arrays avoid allocations and locking during render-thread BuildingAI.GetColor calls.
    /// </summary>
    internal static class ColorStore
    {
        public const int MaxBuildings = BuildingManager.MAX_BUILDING_COUNT; // 49152
        public const int MaxZones = DistrictManager.MAX_DISTRICT_COUNT;     // 128

        // Per-building bit flags
        public const byte FlagHasColor = 1 << 0;
        public const byte FlagForceMaskSet = 1 << 1;
        public const byte FlagForceMaskVal = 1 << 2;
        public const byte FlagLightenSet = 1 << 3;

        // Per-prefab fast cache flags
        public const byte PrefabFlagForceMask = 1 << 0;
        public const byte PrefabFlagLighten = 1 << 1;

        public static readonly ZonePalette[] Districts = new ZonePalette[MaxZones];
        public static readonly ZonePalette[] Parks = new ZonePalette[MaxZones];

        public static readonly Color32[] BuildingColors = new Color32[MaxBuildings];
        public static readonly byte[] BuildingFlags = new byte[MaxBuildings];
        public static readonly byte[] BuildingLighten = new byte[MaxBuildings]; // 0..255 -> 0..1f

        // Prefab rules by name (for serialization) + flat cache by BuildingInfo.m_prefabDataIndex
        public static readonly Dictionary<string, PrefabVisualRule> PrefabRulesByName =
            new Dictionary<string, PrefabVisualRule>(StringComparer.Ordinal);

        private static volatile byte[] s_prefabFlags = new byte[1024];
        private static volatile float[] s_prefabLighten = new float[1024];

        // Dirty counter bumped on any state change so UI knows when to refresh.
        public static volatile int Version;

        // Pending area color refresh queued by DistrictManager patches (consumed on main thread).
        private static volatile bool s_fullRefreshQueued;

        public static void Reset()
        {
            for (int i = 0; i < MaxZones; i++)
            {
                Districts[i] = null;
                Parks[i] = null;
            }
            Array.Clear(BuildingColors, 0, BuildingColors.Length);
            Array.Clear(BuildingFlags, 0, BuildingFlags.Length);
            Array.Clear(BuildingLighten, 0, BuildingLighten.Length);
            PrefabRulesByName.Clear();
            s_prefabFlags = new byte[1024];
            s_prefabLighten = new float[1024];
            s_fullRefreshQueued = false;
            Version++;
        }

        public static ZonePalette GetOrCreateZone(bool isPark, byte id)
        {
            if (id == 0 || id >= MaxZones)
            {
                return null;
            }
            ZonePalette[] arr = isPark ? Parks : Districts;
            ZonePalette z = arr[id];
            if (z == null)
            {
                z = new ZonePalette();
                arr[id] = z;
            }
            return z;
        }

        public static ZonePalette GetZone(bool isPark, byte id)
        {
            if (id == 0 || id >= MaxZones)
            {
                return null;
            }
            return isPark ? Parks[id] : Districts[id];
        }

        public static void ClearZone(bool isPark, byte id)
        {
            if (id == 0 || id >= MaxZones)
            {
                return;
            }
            ZonePalette[] arr = isPark ? Parks : Districts;
            arr[id] = null;
            Version++;
            RefreshZoneBuildings(isPark, id);
        }

        public static void SetBuildingColor(ushort buildingID, Color32 color, bool includeSubBuildings)
        {
            if (buildingID == 0 || buildingID >= MaxBuildings)
            {
                return;
            }
            if (includeSubBuildings)
            {
                ushort root = GetRootBuilding(buildingID);
                ApplyToBuildingChain(root, delegate(ushort id)
                {
                    BuildingColors[id] = color;
                    BuildingFlags[id] = (byte)(BuildingFlags[id] | FlagHasColor);
                    RefreshBuilding(id);
                });
            }
            else
            {
                BuildingColors[buildingID] = color;
                BuildingFlags[buildingID] = (byte)(BuildingFlags[buildingID] | FlagHasColor);
                RefreshBuilding(buildingID);
            }
            Version++;
        }

        public static void ClearBuildingColor(ushort buildingID, bool includeSubBuildings)
        {
            if (buildingID == 0 || buildingID >= MaxBuildings)
            {
                return;
            }
            if (includeSubBuildings)
            {
                ushort root = GetRootBuilding(buildingID);
                ApplyToBuildingChain(root, delegate(ushort id)
                {
                    BuildingFlags[id] = (byte)(BuildingFlags[id] & ~FlagHasColor);
                    RefreshBuilding(id);
                });
            }
            else
            {
                BuildingFlags[buildingID] = (byte)(BuildingFlags[buildingID] & ~FlagHasColor);
                RefreshBuilding(buildingID);
            }
            Version++;
        }

        public static void SetBuildingForceMask(ushort buildingID, bool enabled, bool includeSubBuildings)
        {
            if (buildingID == 0 || buildingID >= MaxBuildings)
            {
                return;
            }
            Action<ushort> apply = delegate(ushort id)
            {
                byte f = BuildingFlags[id];
                f |= FlagForceMaskSet;
                if (enabled) f |= FlagForceMaskVal;
                else f = (byte)(f & ~FlagForceMaskVal);
                BuildingFlags[id] = f;
                RefreshBuilding(id);
            };
            if (includeSubBuildings)
            {
                ApplyToBuildingChain(GetRootBuilding(buildingID), apply);
            }
            else
            {
                apply(buildingID);
            }
            Version++;
        }

        public static void SetBuildingLighten(ushort buildingID, float strength, bool includeSubBuildings)
        {
            if (buildingID == 0 || buildingID >= MaxBuildings)
            {
                return;
            }
            byte val = (byte)Mathf.RoundToInt(Mathf.Clamp01(strength) * 255f);
            Action<ushort> apply = delegate(ushort id)
            {
                BuildingLighten[id] = val;
                if (val > 2)
                {
                    BuildingFlags[id] = (byte)(BuildingFlags[id] | FlagLightenSet);
                }
                else
                {
                    BuildingFlags[id] = (byte)(BuildingFlags[id] & ~FlagLightenSet);
                }
                RefreshBuilding(id);
            };
            if (includeSubBuildings)
            {
                ApplyToBuildingChain(GetRootBuilding(buildingID), apply);
            }
            else
            {
                apply(buildingID);
            }
            Version++;
        }

        public static void ClearBuildingAllOverrides(ushort buildingID, bool includeSubBuildings)
        {
            if (buildingID == 0 || buildingID >= MaxBuildings)
            {
                return;
            }
            Action<ushort> apply = delegate(ushort id)
            {
                BuildingFlags[id] = 0;
                BuildingLighten[id] = 0;
                RefreshBuilding(id);
            };
            if (includeSubBuildings)
            {
                ApplyToBuildingChain(GetRootBuilding(buildingID), apply);
            }
            else
            {
                apply(buildingID);
            }
            Version++;
        }

        public static void OnBuildingReleased(ushort buildingID)
        {
            if (buildingID == 0 || buildingID >= MaxBuildings)
            {
                return;
            }
            if (BuildingFlags[buildingID] != 0)
            {
                BuildingFlags[buildingID] = 0;
                BuildingLighten[buildingID] = 0;
                Version++;
            }
        }

        public static PrefabVisualRule GetPrefabRule(BuildingInfo info)
        {
            if (info == null || string.IsNullOrEmpty(info.name))
            {
                return null;
            }
            PrefabVisualRule rule;
            return PrefabRulesByName.TryGetValue(info.name, out rule) ? rule : null;
        }

        public static void SetPrefabRule(BuildingInfo info, bool forceMask, bool lightenEnabled, float lightenStrength)
        {
            if (info == null || string.IsNullOrEmpty(info.name))
            {
                return;
            }
            PrefabVisualRule rule = new PrefabVisualRule
            {
                ForceMask = forceMask,
                LightenEnabled = lightenEnabled,
                LightenStrength = Mathf.Clamp01(lightenStrength)
            };
            if (rule.HasAny)
            {
                PrefabRulesByName[info.name] = rule;
            }
            else
            {
                PrefabRulesByName.Remove(info.name);
            }
            SyncPrefabCacheEntry(info, rule.HasAny ? rule : null);
            SmartMaskEngine.ApplyPrefabVisualState(info);
            RefreshBuildingsOfPrefab(info);
            Version++;
        }

        public static void RebuildPrefabCache()
        {
            int count = PrefabCollection<BuildingInfo>.LoadedCount();
            int cap = Mathf.Max(1024, count + 64);
            byte[] flags = new byte[cap];
            float[] lighten = new float[cap];

            for (int i = 0; i < count; i++)
            {
                BuildingInfo info = PrefabCollection<BuildingInfo>.GetLoaded((uint)i);
                if (info == null || info.m_prefabDataIndex < 0 || string.IsNullOrEmpty(info.name))
                {
                    continue;
                }
                PrefabVisualRule rule;
                if (PrefabRulesByName.TryGetValue(info.name, out rule) && rule != null)
                {
                    int idx = info.m_prefabDataIndex;
                    if (idx >= flags.Length)
                    {
                        int newCap = Mathf.Max(idx + 64, flags.Length * 2);
                        Array.Resize(ref flags, newCap);
                        Array.Resize(ref lighten, newCap);
                    }
                    byte f = 0;
                    if (rule.ForceMask) f |= PrefabFlagForceMask;
                    if (rule.LightenEnabled && rule.LightenStrength > 0.01f)
                    {
                        f |= PrefabFlagLighten;
                        lighten[idx] = rule.LightenStrength;
                    }
                    flags[idx] = f;
                }
            }
            s_prefabFlags = flags;
            s_prefabLighten = lighten;
        }

        private static void SyncPrefabCacheEntry(BuildingInfo info, PrefabVisualRule rule)
        {
            int idx = info.m_prefabDataIndex;
            if (idx < 0)
            {
                return;
            }
            byte[] flags = s_prefabFlags;
            float[] lighten = s_prefabLighten;
            if (idx >= flags.Length)
            {
                int newCap = Mathf.Max(idx + 64, flags.Length * 2);
                byte[] nf = new byte[newCap];
                float[] nl = new float[newCap];
                Array.Copy(flags, nf, flags.Length);
                Array.Copy(lighten, nl, lighten.Length);
                flags = nf;
                lighten = nl;
                s_prefabFlags = nf;
                s_prefabLighten = nl;
            }
            byte f = 0;
            float ls = 0f;
            if (rule != null)
            {
                if (rule.ForceMask) f |= PrefabFlagForceMask;
                if (rule.LightenEnabled && rule.LightenStrength > 0.01f)
                {
                    f |= PrefabFlagLighten;
                    ls = rule.LightenStrength;
                }
            }
            flags[idx] = f;
            lighten[idx] = ls;
        }

        public static bool GetPrefabFastFlags(int prefabDataIndex, out byte flags, out float lightenStrength)
        {
            byte[] fArr = s_prefabFlags;
            float[] lArr = s_prefabLighten;
            if (prefabDataIndex >= 0 && prefabDataIndex < fArr.Length)
            {
                flags = fArr[prefabDataIndex];
                lightenStrength = lArr[prefabDataIndex];
                return flags != 0;
            }
            flags = 0;
            lightenStrength = 0f;
            return false;
        }

        public static ushort GetRootBuilding(ushort buildingID)
        {
            if (buildingID == 0 || !Singleton<BuildingManager>.exists)
            {
                return buildingID;
            }
            Building[] buf = Singleton<BuildingManager>.instance.m_buildings.m_buffer;
            ushort cur = buildingID;
            for (int guard = 0; guard < 16; guard++)
            {
                ushort parent = buf[cur].m_parentBuilding;
                if (parent == 0 || parent == cur || parent >= MaxBuildings)
                {
                    break;
                }
                cur = parent;
            }
            return cur;
        }

        public static void ApplyToBuildingChain(ushort rootID, Action<ushort> action)
        {
            if (rootID == 0 || !Singleton<BuildingManager>.exists)
            {
                return;
            }
            Building[] buf = Singleton<BuildingManager>.instance.m_buildings.m_buffer;
            ushort cur = rootID;
            for (int guard = 0; guard < 32; guard++)
            {
                if (cur == 0 || cur >= MaxBuildings)
                {
                    break;
                }
                action(cur);
                ushort next = buf[cur].m_subBuilding;
                if (next == 0 || next == cur || next == rootID)
                {
                    break;
                }
                cur = next;
            }
        }

        public static void RefreshBuilding(ushort buildingID)
        {
            if (buildingID == 0 || !Singleton<BuildingManager>.exists)
            {
                return;
            }
            try
            {
                Singleton<BuildingManager>.instance.UpdateBuildingColors(buildingID);
            }
            catch
            {
            }
        }

        public static void RefreshZoneBuildings(bool isPark, byte zoneId)
        {
            if (!Singleton<BuildingManager>.exists || !Singleton<DistrictManager>.exists)
            {
                return;
            }
            try
            {
                BuildingManager bm = Singleton<BuildingManager>.instance;
                DistrictManager dm = Singleton<DistrictManager>.instance;
                Building[] buf = bm.m_buildings.m_buffer;
                for (int i = 1; i < buf.Length; i++)
                {
                    if ((buf[i].m_flags & Building.Flags.Created) == 0)
                    {
                        continue;
                    }
                    byte z = isPark ? dm.GetPark(buf[i].m_position) : dm.GetDistrict(buf[i].m_position);
                    if (z == zoneId)
                    {
                        bm.UpdateBuildingColors((ushort)i);
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        public static void RefreshBuildingsOfPrefab(BuildingInfo info)
        {
            if (info == null || !Singleton<BuildingManager>.exists)
            {
                return;
            }
            try
            {
                BuildingManager bm = Singleton<BuildingManager>.instance;
                Building[] buf = bm.m_buildings.m_buffer;
                for (int i = 1; i < buf.Length; i++)
                {
                    if ((buf[i].m_flags & Building.Flags.Created) != 0 && buf[i].Info == info)
                    {
                        bm.UpdateBuildingColors((ushort)i);
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        public static void RefreshAllBuildings()
        {
            if (!Singleton<BuildingManager>.exists)
            {
                return;
            }
            try
            {
                Singleton<BuildingManager>.instance.UpdateBuildingColors();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        public static void QueueFullRefresh()
        {
            s_fullRefreshQueued = true;
        }

        public static void FlushQueuedRefreshes()
        {
            if (s_fullRefreshQueued)
            {
                s_fullRefreshQueued = false;
                RefreshAllBuildings();
            }
        }

        public static bool HasAnyActiveZone()
        {
            for (int i = 1; i < MaxZones; i++)
            {
                if ((Districts[i] != null && Districts[i].Enabled) || (Parks[i] != null && Parks[i].Enabled))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
