using System;
using System.Collections.Generic;
using ColossalFramework;
using UnityEngine;

namespace DistrictPainter
{
    internal enum NativeMaskStatus
    {
        Unknown = 0,
        None = 1,
        Partial = 2,
        Full = 3
    }

    /// <summary>
    /// Generates and caches runtime Smart Color Masks (_ACIMap with walls/roofs enabled and windows preserved)
    /// and Lightened/Desaturated Diffuse textures (_MainTex) for dark facades, with LOD support and full restore.
    /// </summary>
    internal static class SmartMaskEngine
    {
        private const int MaxMainTexSize = 1024;
        private const int MaxLodTexSize = 256;

        private struct DerivedKey : IEquatable<DerivedKey>
        {
            public readonly int InfoInstanceID;
            public readonly bool ForceMask;
            public readonly int LightenBucket; // 0..10

            public DerivedKey(int infoInstanceID, bool forceMask, int lightenBucket)
            {
                InfoInstanceID = infoInstanceID;
                ForceMask = forceMask;
                LightenBucket = lightenBucket;
            }

            public bool Equals(DerivedKey other)
            {
                return InfoInstanceID == other.InfoInstanceID
                    && ForceMask == other.ForceMask
                    && LightenBucket == other.LightenBucket;
            }

            public override bool Equals(object obj)
            {
                return obj is DerivedKey && Equals((DerivedKey)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = InfoInstanceID;
                    h = (h * 397) ^ (ForceMask ? 1 : 0);
                    h = (h * 397) ^ LightenBucket;
                    return h;
                }
            }
        }

        private sealed class MaterialBackup
        {
            public Material Material;
            public Texture OriginalAci;
            public Texture OriginalMain;
        }

        private static readonly Dictionary<int, NativeMaskStatus> s_maskStatusCache = new Dictionary<int, NativeMaskStatus>();
        private static readonly Dictionary<int, Texture2D> s_smartAciByMatId = new Dictionary<int, Texture2D>();
        private static readonly Dictionary<long, Texture2D> s_lightMainByMatBucket = new Dictionary<long, Texture2D>();
        private static readonly Dictionary<DerivedKey, Material> s_derivedMaterials = new Dictionary<DerivedKey, Material>();
        private static readonly Dictionary<int, MaterialBackup> s_lodBackups = new Dictionary<int, MaterialBackup>();
        private static readonly HashSet<int> s_neutralizePrefabIds = new HashSet<int>();
        private static readonly HashSet<int> s_failedMatIds = new HashSet<int>();
        private static readonly List<UnityEngine.Object> s_ownedObjects = new List<UnityEngine.Object>();

        // Keep track of prefabs that already had LOD smart mask unlocked automatically
        private static readonly HashSet<int> s_lodUnlockedPrefabs = new HashSet<int>();
        private static readonly HashSet<int> s_pendingDirtyLayers = new HashSet<int>();

        public static void FlushPendingDirtyLayers()
        {
            if (s_pendingDirtyLayers.Count == 0)
            {
                return;
            }
            int[] layers = new int[s_pendingDirtyLayers.Count];
            s_pendingDirtyLayers.CopyTo(layers);
            s_pendingDirtyLayers.Clear();
            for (int i = 0; i < layers.Length; i++)
            {
                MarkLayerDirty(layers[i]);
            }
        }

        public static bool ShouldNeutralizeUnpainted(BuildingInfo info)
        {
            if (info == null)
            {
                return false;
            }
            return s_neutralizePrefabIds.Contains(info.GetInstanceID());
        }

        public static NativeMaskStatus GetMaskStatus(BuildingInfoBase info)
        {
            if (info == null || info.m_material == null)
            {
                return NativeMaskStatus.Unknown;
            }
            int id = info.GetInstanceID();
            NativeMaskStatus cached;
            if (s_maskStatusCache.TryGetValue(id, out cached))
            {
                return cached;
            }
            NativeMaskStatus status = AnalyzeMaterialMask(info.m_material);
            s_maskStatusCache[id] = status;
            return status;
        }

        /// <summary>
        /// Returns a cached derived Material (cloned from info.m_material) with Smart Mask and/or Lightened Diffuse.
        /// Called on Unity's main render thread from BuildingAI.RenderMesh Prefix.
        /// </summary>
        public static Material GetDerivedMaterial(BuildingInfoBase info, bool forceMask, float lightenStrength)
        {
            if (info == null || info.m_material == null)
            {
                return null;
            }
            int bucket = Mathf.Clamp(Mathf.RoundToInt(lightenStrength * 10f), 0, 10);
            if (!forceMask && bucket == 0)
            {
                return null;
            }

            int infoId = info.GetInstanceID();
            DerivedKey key = new DerivedKey(infoId, forceMask, bucket);
            Material derived;
            if (s_derivedMaterials.TryGetValue(key, out derived))
            {
                return derived;
            }

            Material srcMat = info.m_material;
            int matId = srcMat.GetInstanceID();
            if (s_failedMatIds.Contains(matId))
            {
                return null;
            }

            try
            {
                // Auto-unlock shared LOD smart mask for buildings that originally had NO native mask,
                // so they also appear painted in zoomed-out aerial views!
                BuildingInfo mainInfo = info as BuildingInfo;
                if (forceMask && mainInfo != null && !s_lodUnlockedPrefabs.Contains(infoId))
                {
                    NativeMaskStatus st = GetMaskStatus(mainInfo);
                    if (st == NativeMaskStatus.None || !mainInfo.m_useColorVariations)
                    {
                        if (UnlockLodMaskInternal(mainInfo, true))
                        {
                            s_pendingDirtyLayers.Add(mainInfo.m_prefabDataLayer);
                        }
                    }
                }

                Texture2D smartAci = forceMask ? GetOrCreateSmartAci(srcMat, MaxMainTexSize) : null;
                Texture2D lightMain = (bucket > 0) ? GetOrCreateLightenedMain(srcMat, bucket, MaxMainTexSize) : null;

                if (smartAci == null && lightMain == null)
                {
                    s_derivedMaterials[key] = null;
                    return null;
                }

                Material clone = new Material(srcMat);
                clone.name = srcMat.name + "_DP";
                if (smartAci != null && clone.HasProperty("_ACIMap"))
                {
                    clone.SetTexture("_ACIMap", smartAci);
                }
                if (lightMain != null && clone.HasProperty("_MainTex"))
                {
                    clone.SetTexture("_MainTex", lightMain);
                }
                s_ownedObjects.Add(clone);
                s_derivedMaterials[key] = clone;
                return clone;
            }
            catch (Exception e)
            {
                s_failedMatIds.Add(matId);
                Debug.LogWarning("[DistrictPainter] Failed to derive material for " + info.name + ": " + e.Message);
                return null;
            }
        }

        /// <summary>
        /// Applies or restores prefab-level LOD textures for a BuildingInfo according to ColorStore.PrefabRulesByName.
        /// Ensures forced prefabs (especially unique buildings/monuments) look right at all zoom levels.
        /// </summary>
        public static void ApplyPrefabVisualState(BuildingInfo info)
        {
            if (info == null)
            {
                return;
            }
            PrefabVisualRule rule = ColorStore.GetPrefabRule(info);
            bool wantMask = rule != null && rule.ForceMask;
            int lightBucket = (rule != null && rule.LightenEnabled)
                ? Mathf.Clamp(Mathf.RoundToInt(rule.LightenStrength * 10f), 0, 10)
                : 0;

            int infoId = info.GetInstanceID();

            if (!wantMask && lightBucket == 0)
            {
                RestoreLodMaterialsForInfo(info);
                s_lodUnlockedPrefabs.Remove(infoId);
                s_neutralizePrefabIds.Remove(infoId);
                MarkLayerDirty(info.m_prefabDataLayer);
                return;
            }

            if (wantMask)
            {
                NativeMaskStatus st = GetMaskStatus(info);
                bool shouldNeutralize = (st == NativeMaskStatus.None || !info.m_useColorVariations);
                UnlockLodMaskInternal(info, shouldNeutralize);
            }
            else
            {
                RestoreLodAciOnly(info);
            }

            if (lightBucket > 0)
            {
                ApplyLodLightenInternal(info, lightBucket);
            }
            else
            {
                RestoreLodMainOnly(info);
            }

            MarkLayerDirty(info.m_prefabDataLayer);
        }

        /// <summary>
        /// Scans all buildings inside a district or park and unlocks LOD smart masks for any prefabs
        /// that have no/partial color mask, ensuring zoomed-out aerial views stay pink too.
        /// </summary>
        public static int ApplySmartMaskToZone(bool isPark, byte zoneId)
        {
            if (zoneId == 0 || !Singleton<BuildingManager>.exists || !Singleton<DistrictManager>.exists)
            {
                return 0;
            }

            BuildingManager bm = Singleton<BuildingManager>.instance;
            DistrictManager dm = Singleton<DistrictManager>.instance;
            Building[] buf = bm.m_buildings.m_buffer;

            HashSet<BuildingInfo> prefabs = new HashSet<BuildingInfo>();
            for (int i = 1; i < buf.Length; i++)
            {
                if ((buf[i].m_flags & Building.Flags.Created) == 0)
                {
                    continue;
                }
                byte z = isPark ? dm.GetPark(buf[i].m_position) : dm.GetDistrict(buf[i].m_position);
                if (z != zoneId)
                {
                    continue;
                }
                BuildingInfo info = buf[i].Info;
                if (info != null)
                {
                    prefabs.Add(info);
                }
            }

            int updated = 0;
            HashSet<int> dirtyLayers = new HashSet<int>();
            foreach (BuildingInfo info in prefabs)
            {
                NativeMaskStatus st = GetMaskStatus(info);
                if (st == NativeMaskStatus.None || st == NativeMaskStatus.Partial || !info.m_useColorVariations)
                {
                    bool neutralize = (st == NativeMaskStatus.None || !info.m_useColorVariations);
                    if (UnlockLodMaskInternal(info, neutralize))
                    {
                        updated++;
                        dirtyLayers.Add(info.m_prefabDataLayer);
                    }
                }
            }

            foreach (int layer in dirtyLayers)
            {
                MarkLayerDirty(layer);
            }
            ColorStore.RefreshZoneBuildings(isPark, zoneId);
            return updated;
        }

        public static void ApplySavedRulesAfterLoad()
        {
            if (ColorStore.PrefabRulesByName.Count == 0)
            {
                return;
            }
            int count = PrefabCollection<BuildingInfo>.LoadedCount();
            for (int i = 0; i < count; i++)
            {
                BuildingInfo info = PrefabCollection<BuildingInfo>.GetLoaded((uint)i);
                if (info != null && !string.IsNullOrEmpty(info.name) && ColorStore.PrefabRulesByName.ContainsKey(info.name))
                {
                    ApplyPrefabVisualState(info);
                }
            }
        }

        public static void RestoreAll()
        {
            HashSet<int> dirtyLayers = new HashSet<int>();
            try
            {
                foreach (KeyValuePair<int, MaterialBackup> kv in s_lodBackups)
                {
                    MaterialBackup b = kv.Value;
                    if (b != null && b.Material != null)
                    {
                        if (b.Material.HasProperty("_ACIMap"))
                        {
                            b.Material.SetTexture("_ACIMap", b.OriginalAci);
                        }
                        if (b.Material.HasProperty("_MainTex"))
                        {
                            b.Material.SetTexture("_MainTex", b.OriginalMain);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DistrictPainter] Error restoring LOD materials: " + e.Message);
            }

            for (int i = 0; i < s_ownedObjects.Count; i++)
            {
                if (s_ownedObjects[i] != null)
                {
                    UnityEngine.Object.Destroy(s_ownedObjects[i]);
                }
            }

            s_ownedObjects.Clear();
            s_derivedMaterials.Clear();
            s_smartAciByMatId.Clear();
            s_lightMainByMatBucket.Clear();
            s_lodBackups.Clear();
            s_lodUnlockedPrefabs.Clear();
            s_neutralizePrefabIds.Clear();
            s_maskStatusCache.Clear();
            s_failedMatIds.Clear();

            if (Singleton<RenderManager>.exists && Singleton<BuildingManager>.exists)
            {
                try
                {
                    int bLayer = LayerMask.NameToLayer("Buildings");
                    if (bLayer >= 0)
                    {
                        dirtyLayers.Add(bLayer);
                    }
                    foreach (int layer in dirtyLayers)
                    {
                        MarkLayerDirty(layer);
                    }
                }
                catch
                {
                }
            }
        }

        private static bool UnlockLodMaskInternal(BuildingInfo info, bool neutralizeUnpainted)
        {
            if (info == null)
            {
                return false;
            }
            int infoId = info.GetInstanceID();
            bool any = false;
            any |= ApplySmartAciToLodMat(info.m_lodMaterial);
            any |= ApplySmartAciToLodMat(info.m_lodMaterialCombined);

            if (info.m_subMeshes != null)
            {
                for (int i = 0; i < info.m_subMeshes.Length; i++)
                {
                    BuildingInfoBase sub = info.m_subMeshes[i].m_subInfo;
                    if (sub != null)
                    {
                        any |= ApplySmartAciToLodMat(sub.m_lodMaterial);
                        any |= ApplySmartAciToLodMat(sub.m_lodMaterialCombined);
                    }
                }
            }

            if (any)
            {
                s_lodUnlockedPrefabs.Add(infoId);
                if (neutralizeUnpainted)
                {
                    s_neutralizePrefabIds.Add(infoId);
                }
            }
            return any;
        }

        private static void ApplyLodLightenInternal(BuildingInfo info, int bucket)
        {
            ApplyLightMainToLodMat(info.m_lodMaterial, bucket);
            ApplyLightMainToLodMat(info.m_lodMaterialCombined, bucket);
            if (info.m_subMeshes != null)
            {
                for (int i = 0; i < info.m_subMeshes.Length; i++)
                {
                    BuildingInfoBase sub = info.m_subMeshes[i].m_subInfo;
                    if (sub != null)
                    {
                        ApplyLightMainToLodMat(sub.m_lodMaterial, bucket);
                        ApplyLightMainToLodMat(sub.m_lodMaterialCombined, bucket);
                    }
                }
            }
        }

        private static bool ApplySmartAciToLodMat(Material mat)
        {
            if (mat == null || !mat.HasProperty("_ACIMap"))
            {
                return false;
            }
            MaterialBackup backup = EnsureLodBackup(mat);
            Texture2D smart = GetOrCreateSmartAciFromBackup(mat, backup.OriginalAci, MaxLodTexSize);
            if (smart == null)
            {
                return false;
            }
            mat.SetTexture("_ACIMap", smart);
            return true;
        }

        private static void ApplyLightMainToLodMat(Material mat, int bucket)
        {
            if (mat == null || !mat.HasProperty("_MainTex"))
            {
                return;
            }
            MaterialBackup backup = EnsureLodBackup(mat);
            Texture2D light = GetOrCreateLightenedMainFromBackup(mat, backup.OriginalMain, backup.OriginalAci, bucket, MaxLodTexSize);
            if (light != null)
            {
                mat.SetTexture("_MainTex", light);
            }
        }

        private static MaterialBackup EnsureLodBackup(Material mat)
        {
            int id = mat.GetInstanceID();
            MaterialBackup b;
            if (s_lodBackups.TryGetValue(id, out b))
            {
                return b;
            }
            b = new MaterialBackup
            {
                Material = mat,
                OriginalAci = mat.HasProperty("_ACIMap") ? mat.GetTexture("_ACIMap") : null,
                OriginalMain = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null
            };
            s_lodBackups[id] = b;
            return b;
        }

        private static void RestoreLodMaterialsForInfo(BuildingInfo info)
        {
            RestoreSingleLodMat(info.m_lodMaterial, true, true);
            RestoreSingleLodMat(info.m_lodMaterialCombined, true, true);
            if (info.m_subMeshes != null)
            {
                for (int i = 0; i < info.m_subMeshes.Length; i++)
                {
                    BuildingInfoBase sub = info.m_subMeshes[i].m_subInfo;
                    if (sub != null)
                    {
                        RestoreSingleLodMat(sub.m_lodMaterial, true, true);
                        RestoreSingleLodMat(sub.m_lodMaterialCombined, true, true);
                    }
                }
            }
        }

        private static void RestoreLodAciOnly(BuildingInfo info)
        {
            RestoreSingleLodMat(info.m_lodMaterial, true, false);
            RestoreSingleLodMat(info.m_lodMaterialCombined, true, false);
        }

        private static void RestoreLodMainOnly(BuildingInfo info)
        {
            RestoreSingleLodMat(info.m_lodMaterial, false, true);
            RestoreSingleLodMat(info.m_lodMaterialCombined, false, true);
        }

        private static void RestoreSingleLodMat(Material mat, bool restoreAci, bool restoreMain)
        {
            if (mat == null)
            {
                return;
            }
            MaterialBackup b;
            if (!s_lodBackups.TryGetValue(mat.GetInstanceID(), out b))
            {
                return;
            }
            if (restoreAci && mat.HasProperty("_ACIMap"))
            {
                mat.SetTexture("_ACIMap", b.OriginalAci);
            }
            if (restoreMain && mat.HasProperty("_MainTex"))
            {
                mat.SetTexture("_MainTex", b.OriginalMain);
            }
        }

        private static NativeMaskStatus AnalyzeMaterialMask(Material mat)
        {
            try
            {
                if (!mat.HasProperty("_ACIMap"))
                {
                    return NativeMaskStatus.None;
                }
                Texture aciTex = mat.GetTexture("_ACIMap");
                if (aciTex == null)
                {
                    return NativeMaskStatus.None;
                }
                Color32[] pixels = ReadPixelsSafe(aciTex, 64, 64, true);
                if (pixels == null || pixels.Length == 0)
                {
                    return NativeMaskStatus.Unknown;
                }
                int opaque = 0;
                int masked = 0;
                for (int i = 0; i < pixels.Length; i++)
                {
                    // _ACIMap.r is inverted alpha (0 = opaque, 255 = cutout)
                    if (pixels[i].r < 128)
                    {
                        opaque++;
                        // _ACIMap.g is inverted color mask (0 = 100% tintable, 255 = excluded)
                        if (pixels[i].g < 200)
                        {
                            masked++;
                        }
                    }
                }
                if (opaque == 0)
                {
                    return NativeMaskStatus.None;
                }
                float ratio = (float)masked / (float)opaque;
                if (ratio >= 0.45f) return NativeMaskStatus.Full;
                if (ratio >= 0.08f) return NativeMaskStatus.Partial;
                return NativeMaskStatus.None;
            }
            catch
            {
                return NativeMaskStatus.Unknown;
            }
        }

        private static Texture2D GetOrCreateSmartAci(Material mat, int maxSize)
        {
            Texture origAci = mat.HasProperty("_ACIMap") ? mat.GetTexture("_ACIMap") : null;
            return GetOrCreateSmartAciFromBackup(mat, origAci, maxSize);
        }

        private static Texture2D GetOrCreateSmartAciFromBackup(Material mat, Texture origAci, int maxSize)
        {
            int matId = mat.GetInstanceID();
            Texture2D cached;
            if (s_smartAciByMatId.TryGetValue(matId, out cached))
            {
                return cached;
            }

            if (origAci == null)
            {
                // Fallback 4x4 fully tintable opaque unlit ACI map (R=0 opaque, G=0 full mask, B=0 unlit)
                Texture2D solid = new Texture2D(4, 4, TextureFormat.RGBA32, false, true);
                Color32[] fill = new Color32[16];
                for (int i = 0; i < 16; i++) fill[i] = new Color32(0, 0, 0, 255);
                solid.SetPixels32(fill);
                solid.Apply(false, true);
                s_ownedObjects.Add(solid);
                s_smartAciByMatId[matId] = solid;
                return solid;
            }

            int w = Mathf.Min(Mathf.Max(4, origAci.width), maxSize);
            int h = Mathf.Min(Mathf.Max(4, origAci.height), maxSize);

            Color32[] aci = ReadPixelsSafe(origAci, w, h, true);
            if (aci == null)
            {
                return null;
            }

            Texture xysTex = mat.HasProperty("_XYSMap") ? mat.GetTexture("_XYSMap") : null;
            Color32[] xys = (xysTex != null) ? ReadPixelsSafe(xysTex, w, h, true) : null;

            for (int i = 0; i < aci.Length; i++)
            {
                byte r = aci[i].r; // inverted alpha - preserve
                byte b = aci[i].b; // illumination - preserve
                bool isWindow = IsWindowOrSignPixel(b, xys != null ? xys[i].b : (byte)255);
                // Keep windows untinted (g >= 240); unlock walls/roofs (g = 0 -> 100% tintable)
                byte g = isWindow ? (byte)Mathf.Max(aci[i].g, 240) : (byte)0;
                aci[i] = new Color32(r, g, b, 255);
            }

            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, true, true);
            tex.wrapMode = origAci.wrapMode;
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 4;
            tex.SetPixels32(aci);
            tex.Apply(true, true);

            s_ownedObjects.Add(tex);
            s_smartAciByMatId[matId] = tex;
            return tex;
        }

        private static Texture2D GetOrCreateLightenedMain(Material mat, int bucket, int maxSize)
        {
            Texture origMain = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
            Texture origAci = mat.HasProperty("_ACIMap") ? mat.GetTexture("_ACIMap") : null;
            return GetOrCreateLightenedMainFromBackup(mat, origMain, origAci, bucket, maxSize);
        }

        private static Texture2D GetOrCreateLightenedMainFromBackup(
            Material mat,
            Texture origMain,
            Texture origAci,
            int bucket,
            int maxSize)
        {
            if (origMain == null || bucket <= 0)
            {
                return null;
            }
            long key = ((long)mat.GetInstanceID() << 8) | (uint)bucket;
            Texture2D cached;
            if (s_lightMainByMatBucket.TryGetValue(key, out cached))
            {
                return cached;
            }

            int w = Mathf.Min(Mathf.Max(4, origMain.width), maxSize);
            int h = Mathf.Min(Mathf.Max(4, origMain.height), maxSize);

            Color32[] main = ReadPixelsSafe(origMain, w, h, false);
            if (main == null)
            {
                return null;
            }

            Texture xysTex = mat.HasProperty("_XYSMap") ? mat.GetTexture("_XYSMap") : null;
            Color32[] xys = (xysTex != null) ? ReadPixelsSafe(xysTex, w, h, true) : null;
            Color32[] aci = (origAci != null) ? ReadPixelsSafe(origAci, w, h, true) : null;

            float strength = Mathf.Clamp01(bucket / 10f);
            float satKeep = 1f - strength * 0.85f;

            for (int i = 0; i < main.Length; i++)
            {
                byte illum = aci != null ? aci[i].b : (byte)0;
                byte invSpec = xys != null ? xys[i].b : (byte)255;
                if (IsWindowOrSignPixel(illum, invSpec))
                {
                    continue;
                }

                float r = main[i].r / 255f;
                float g = main[i].g / 255f;
                float b = main[i].b / 255f;

                float lum = 0.299f * r + 0.587f * g + 0.114f * b;

                // Desaturate clashing hues so pastel/pink multiplication stays clean
                float dr = lum + (r - lum) * satKeep;
                float dg = lum + (g - lum) * satKeep;
                float db = lum + (b - lum) * satKeep;

                // Smooth gamma lift preserves brick/stone micro-contrast while lifting dark facades
                float targetLum = Mathf.Pow(Mathf.Clamp01(lum), 0.45f) * 0.86f + 0.14f;
                float newLum = Mathf.Lerp(lum, targetLum, strength);

                if (lum > 0.005f)
                {
                    float scale = newLum / lum;
                    dr = Mathf.Clamp01(dr * scale);
                    dg = Mathf.Clamp01(dg * scale);
                    db = Mathf.Clamp01(db * scale);
                }
                else
                {
                    dr = dg = db = newLum;
                }

                main[i] = new Color32(
                    (byte)Mathf.RoundToInt(dr * 255f),
                    (byte)Mathf.RoundToInt(dg * 255f),
                    (byte)Mathf.RoundToInt(db * 255f),
                    main[i].a);
            }

            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, true, false);
            tex.wrapMode = origMain.wrapMode;
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 4;
            tex.SetPixels32(main);
            tex.Apply(true, true);

            s_ownedObjects.Add(tex);
            s_lightMainByMatBucket[key] = tex;
            return tex;
        }

        /// <summary>
        /// Identifies reflective glass windows (from inverted specular _XYSMap.b) and glowing windows/signs
        /// (from _ACIMap.b illumination) with tolerance around 0 and 192 for DXT compression noise.
        /// </summary>
        private static bool IsWindowOrSignPixel(byte illum, byte invSpec)
        {
            // _XYSMap.b is inverted specular: < 64 means >= 75% specular (reflective window glass)
            if (invSpec < 64)
            {
                return true;
            }
            // _ACIMap.b: 0 = unlit, ~192 = neutral random-window baseline.
            // Fixed illumination (14..118) or active random night windows (126..182, 202..255)
            if (illum >= 14 && illum <= 118)
            {
                return true;
            }
            if (illum >= 126 && (illum <= 182 || illum >= 202))
            {
                return true;
            }
            return false;
        }

        private static Color32[] ReadPixelsSafe(Texture src, int width, int height, bool linear)
        {
            RenderTexture prev = RenderTexture.active;
            RenderTexture rt = null;
            Texture2D tmp = null;
            try
            {
                RenderTextureReadWrite rw = linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB;
                rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, rw);
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                tmp = new Texture2D(width, height, TextureFormat.RGBA32, false, linear);
                tmp.ReadPixels(new Rect(0f, 0f, width, height), 0, 0, false);
                tmp.Apply(false, false);
                return tmp.GetPixels32();
            }
            finally
            {
                RenderTexture.active = prev;
                if (rt != null)
                {
                    RenderTexture.ReleaseTemporary(rt);
                }
                if (tmp != null)
                {
                    UnityEngine.Object.Destroy(tmp);
                }
            }
        }

        private static void MarkLayerDirty(int layer)
        {
            if (layer < 0 || !Singleton<RenderManager>.exists)
            {
                return;
            }
            try
            {
                Singleton<RenderManager>.instance.UpdateGroups(layer);
            }
            catch
            {
            }
        }
    }
}
