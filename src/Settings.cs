using System;
using System.IO;
using System.Xml.Serialization;
using ColossalFramework.IO;
using UnityEngine;

namespace DistrictPainter
{
    [XmlRoot("DistrictPainterSettings")]
    public sealed class SettingsData
    {
        public float ButtonX = -1f;
        public float ButtonY = -1f;
        public float PanelX = -1f;
        public float PanelY = -1f;
        public bool EnableHotkey = true;
        public float BrushRadius = 0f;
        public bool IncludeSubBuildings = true;
        public bool BrushUsePalette = false;
        public string BrushColorHex = "#F4A6BA";
    }

    internal static class Settings
    {
        private static SettingsData s_data;
        private static bool s_dirty;

        public static SettingsData Data
        {
            get
            {
                EnsureLoaded();
                return s_data;
            }
        }

        private static string FilePath
        {
            get { return Path.Combine(DataLocation.localApplicationData, "DistrictPainter.xml"); }
        }

        public static void EnsureLoaded()
        {
            if (s_data != null)
            {
                return;
            }
            s_data = new SettingsData();
            try
            {
                if (File.Exists(FilePath))
                {
                    XmlSerializer xs = new XmlSerializer(typeof(SettingsData));
                    using (FileStream fs = File.OpenRead(FilePath))
                    {
                        SettingsData loaded = xs.Deserialize(fs) as SettingsData;
                        if (loaded != null)
                        {
                            s_data = loaded;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DistrictPainter] Failed to read settings: " + e.Message);
            }
        }

        public static void MarkDirty()
        {
            s_dirty = true;
        }

        public static void Flush()
        {
            if (s_dirty)
            {
                Save();
            }
        }

        public static void Save()
        {
            EnsureLoaded();
            s_dirty = false;
            try
            {
                string dir = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                XmlSerializer xs = new XmlSerializer(typeof(SettingsData));
                using (FileStream fs = File.Create(FilePath))
                {
                    xs.Serialize(fs, s_data);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DistrictPainter] Failed to save settings: " + e.Message);
            }
        }
    }
}
