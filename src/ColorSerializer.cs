using System;
using System.Collections.Generic;
using System.IO;
using ICities;
using UnityEngine;

namespace DistrictPainter
{
    /// <summary>
    /// Persists district/park palettes, manual building overrides, and prefab visual rules
    /// directly inside the Cities: Skylines savegame (.crp) safely.
    /// </summary>
    public sealed class ColorSerializer : SerializableDataExtensionBase
    {
        private const string DataKey = "DistrictPainter_v1";
        private const int FormatVersion = 1;

        public override void OnLoadData()
        {
            ColorStore.Reset();
            try
            {
                byte[] bytes = serializableDataManager.LoadData(DataKey);
                if (bytes == null || bytes.Length == 0)
                {
                    return;
                }
                using (MemoryStream ms = new MemoryStream(bytes))
                using (BinaryReader br = new BinaryReader(ms))
                {
                    int version = br.ReadInt32();
                    if (version != FormatVersion)
                    {
                        Debug.LogWarning("[DistrictPainter] Unsupported save format version: " + version);
                        return;
                    }

                    ReadZones(br, ColorStore.Districts);
                    ReadZones(br, ColorStore.Parks);

                    int bCount = br.ReadInt32();
                    for (int i = 0; i < bCount; i++)
                    {
                        ushort id = br.ReadUInt16();
                        byte flags = br.ReadByte();
                        byte r = br.ReadByte();
                        byte g = br.ReadByte();
                        byte b = br.ReadByte();
                        byte lighten = br.ReadByte();
                        if (id > 0 && id < ColorStore.MaxBuildings)
                        {
                            ColorStore.BuildingFlags[id] = flags;
                            ColorStore.BuildingColors[id] = new Color32(r, g, b, 255);
                            ColorStore.BuildingLighten[id] = lighten;
                        }
                    }

                    int pCount = br.ReadInt32();
                    for (int i = 0; i < pCount; i++)
                    {
                        string name = br.ReadString();
                        bool forceMask = br.ReadBoolean();
                        bool lightenOn = br.ReadBoolean();
                        float lightenVal = br.ReadSingle();
                        if (!string.IsNullOrEmpty(name))
                        {
                            ColorStore.PrefabRulesByName[name] = new PrefabVisualRule
                            {
                                ForceMask = forceMask,
                                LightenEnabled = lightenOn,
                                LightenStrength = Mathf.Clamp01(lightenVal)
                            };
                        }
                    }

                    ColorStore.Version++;
                    Debug.Log(string.Format("[DistrictPainter] Loaded save data: {0} building overrides, {1} prefab rules.", bCount, pCount));
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        public override void OnSaveData()
        {
            try
            {
                using (MemoryStream ms = new MemoryStream())
                using (BinaryWriter bw = new BinaryWriter(ms))
                {
                    bw.Write(FormatVersion);
                    WriteZones(bw, ColorStore.Districts);
                    WriteZones(bw, ColorStore.Parks);

                    // Count active building overrides
                    int bCount = 0;
                    for (int i = 1; i < ColorStore.MaxBuildings; i++)
                    {
                        if (ColorStore.BuildingFlags[i] != 0)
                        {
                            bCount++;
                        }
                    }
                    bw.Write(bCount);
                    for (int i = 1; i < ColorStore.MaxBuildings; i++)
                    {
                        byte flags = ColorStore.BuildingFlags[i];
                        if (flags == 0)
                        {
                            continue;
                        }
                        Color32 c = ColorStore.BuildingColors[i];
                        bw.Write((ushort)i);
                        bw.Write(flags);
                        bw.Write(c.r);
                        bw.Write(c.g);
                        bw.Write(c.b);
                        bw.Write(ColorStore.BuildingLighten[i]);
                    }

                    bw.Write(ColorStore.PrefabRulesByName.Count);
                    foreach (KeyValuePair<string, PrefabVisualRule> kv in ColorStore.PrefabRulesByName)
                    {
                        bw.Write(kv.Key);
                        bw.Write(kv.Value.ForceMask);
                        bw.Write(kv.Value.LightenEnabled);
                        bw.Write(kv.Value.LightenStrength);
                    }

                    serializableDataManager.SaveData(DataKey, ms.ToArray());
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        private static void WriteZones(BinaryWriter bw, ZonePalette[] arr)
        {
            int count = 0;
            for (int i = 1; i < arr.Length; i++)
            {
                if (arr[i] != null)
                {
                    count++;
                }
            }
            bw.Write(count);
            for (int i = 1; i < arr.Length; i++)
            {
                ZonePalette z = arr[i];
                if (z == null)
                {
                    continue;
                }
                bw.Write((byte)i);
                bw.Write(z.Enabled);
                bw.Write(z.Intensity);
                bw.Write(z.Seed);
                bw.Write(z.ForceMask);
                bw.Write(z.LightenEnabled);
                bw.Write(z.LightenStrength);
                int cLen = z.Colors != null ? z.Colors.Length : 0;
                bw.Write(cLen);
                for (int c = 0; c < cLen; c++)
                {
                    bw.Write(z.Colors[c].r);
                    bw.Write(z.Colors[c].g);
                    bw.Write(z.Colors[c].b);
                }
            }
        }

        private static void ReadZones(BinaryReader br, ZonePalette[] arr)
        {
            int count = br.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                byte id = br.ReadByte();
                ZonePalette z = new ZonePalette();
                z.Enabled = br.ReadBoolean();
                z.Intensity = Mathf.Clamp01(br.ReadSingle());
                z.Seed = br.ReadInt32();
                z.ForceMask = br.ReadBoolean();
                z.LightenEnabled = br.ReadBoolean();
                z.LightenStrength = Mathf.Clamp01(br.ReadSingle());
                int cLen = br.ReadInt32();
                if (cLen > 0 && cLen <= ZonePalette.MaxColors)
                {
                    z.Colors = new Color32[cLen];
                    for (int c = 0; c < cLen; c++)
                    {
                        byte r = br.ReadByte();
                        byte g = br.ReadByte();
                        byte b = br.ReadByte();
                        z.Colors[c] = new Color32(r, g, b, 255);
                    }
                }
                if (id > 0 && id < arr.Length)
                {
                    arr[id] = z;
                }
            }
        }
    }
}
