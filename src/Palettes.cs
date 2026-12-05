using System;
using UnityEngine;

namespace DistrictPainter
{
    /// <summary>Built-in curated color palettes and fast color helper math.</summary>
    internal static class Palettes
    {
        public sealed class Preset
        {
            public readonly string NameEs;
            public readonly string NameEn;
            public readonly Color32[] Colors;

            public Preset(string nameEs, string nameEn, params Color32[] colors)
            {
                NameEs = nameEs;
                NameEn = nameEn;
                Colors = colors;
            }

            public string DisplayName
            {
                get { return Loc.T("tab.zones") == "Zonas" ? NameEs : NameEn; }
            }
        }

        public static readonly Preset[] All = new Preset[]
        {
            new Preset(
                "Mediterráneo",
                "Mediterranean",
                Hex("E6A984"), // Warm terracotta
                Hex("F2DFC4"), // Limewash cream
                Hex("DFBE7E"), // Sunlit ochre
                Hex("89B6CC"), // Aegean blue
                Hex("D89278"), // Clay plaster
                Hex("E8E2D4")  // Warm limestone
            ),
            new Preset(
                "Nórdico Costero",
                "Nordic Coastal",
                Hex("9EB3C2"), // Fjord blue-grey
                Hex("E8DFD1"), // Birch cream
                Hex("C76B5E"), // Falun red
                Hex("7F9A95"), // Muted sea pine
                Hex("D9C5A0"), // Pale sand
                Hex("B6BCC2")  // Nordic slate
            ),
            new Preset(
                "Pueblo Colonial",
                "Colonial Town",
                Hex("E5A952"), // Colonial ochre
                Hex("D96B6B"), // Bougainvillea coral
                Hex("F5E6CC"), // Warm stucco
                Hex("5B8FB9"), // Cobalt accent
                Hex("D9825B"), // Sunbaked terracotta
                Hex("E8C872")  // Mustard gold
            ),
            new Preset(
                "Ladrillo Histórico",
                "Historic Brick",
                Hex("B86F5E"), // Aged brick
                Hex("D4BE9E"), // Sandstone
                Hex("9A8F86"), // Warm taupe
                Hex("C9977E"), // Dusty terracotta
                Hex("7E8690"), // Slate grey
                Hex("E2D8C8")  // Limestone
            ),
            new Preset(
                "Jardín y Salvia",
                "Garden Sage",
                Hex("A3BFA8"), // Soft sage
                Hex("E9E6D8"), // Warm ivory
                Hex("7FA692"), // Muted jade
                Hex("C7D3BA"), // Pale lichen
                Hex("CBBFA6"), // Garden stone
                Hex("8FB29E")  // Botanical green
            ),
            new Preset(
                "Puerto y Brisa",
                "Coastal Harbor",
                Hex("8BB8D6"), // Harbor sky
                Hex("EFF3F5"), // Lighthouse white
                Hex("9CC8C2"), // Seafoam
                Hex("6F8FAF"), // Muted navy
                Hex("E3D5BE"), // Driftwood sand
                Hex("B5D1E2")  // Mist blue
            ),
            new Preset(
                "Jaipur Terracota",
                "Jaipur Terracotta",
                Hex("E89A8C"),
                Hex("DF8578"),
                Hex("F0B5A4"),
                Hex("D67872"),
                Hex("F4CDBB")
            ),
            new Preset(
                "Crema & Dorado",
                "Warm Cream",
                Hex("FAE8D2"),
                Hex("F4D6B0"),
                Hex("EBC396"),
                Hex("FFF3E2"),
                Hex("E6B88A")
            ),
            new Preset(
                "Sakura Pastel",
                "Sakura Pastel",
                Hex("FFD1DC"),
                Hex("FFE4EC"),
                Hex("F9B4C4"),
                Hex("FDE2D8"),
                Hex("F5A3B7")
            ),
            new Preset(
                "Corazón Rosa",
                "Pink Heart",
                Hex("F4A6BA"),
                Hex("F6BEA9"),
                Hex("EA8AA4"),
                Hex("FBE0E6"),
                Hex("E07693"),
                Hex("F2B8B5")
            ),
            new Preset(
                "Lavanda & Rosa",
                "Lavender Rose",
                Hex("E4B4E6"),
                Hex("F2B8D8"),
                Hex("D4A5E5"),
                Hex("F8D4EC"),
                Hex("C997DC")
            ),
            new Preset(
                "Fucsia & Magenta",
                "Fuchsia Pop",
                Hex("F26CA7"),
                Hex("FF8CC6"),
                Hex("E04F8B"),
                Hex("FFA8D0"),
                Hex("D96B9F")
            )
        };

        public static Color32 Hex(string hex)
        {
            Color32 c;
            if (TryParseHex(hex, out c))
            {
                return c;
            }
            return new Color32(244, 166, 186, 255);
        }

        public static bool TryParseHex(string input, out Color32 color)
        {
            color = new Color32(255, 255, 255, 255);
            if (string.IsNullOrEmpty(input))
            {
                return false;
            }
            string s = input.Trim();
            if (s.StartsWith("#"))
            {
                s = s.Substring(1);
            }
            if (s.Length != 6)
            {
                return false;
            }
            int r = HexByte(s[0], s[1]);
            int g = HexByte(s[2], s[3]);
            int b = HexByte(s[4], s[5]);
            if (r < 0 || g < 0 || b < 0)
            {
                return false;
            }
            color = new Color32((byte)r, (byte)g, (byte)b, 255);
            return true;
        }

        public static string ToHex(Color32 c)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}", c.r, c.g, c.b);
        }

        /// <summary>Blends a color with white according to intensity (0 = white/neutral, 1 = full color).</summary>
        public static Color ApplyIntensity(Color32 c, float intensity)
        {
            float t = Mathf.Clamp01(intensity);
            float r = 1f + (c.r / 255f - 1f) * t;
            float g = 1f + (c.g / 255f - 1f) * t;
            float b = 1f + (c.b / 255f - 1f) * t;
            return new Color(r, g, b, 1f);
        }

        /// <summary>Deterministic well-distributed hash picking a palette slot for a buildingID and seed.</summary>
        public static int PickIndex(ushort buildingID, int seed, int count)
        {
            if (count <= 1)
            {
                return 0;
            }
            unchecked
            {
                uint h = (uint)buildingID * 2654435761u ^ (uint)(seed * 2246822519);
                h ^= h >> 16;
                h *= 0x7feb352du;
                h ^= h >> 15;
                h *= 0x846ca68bu;
                h ^= h >> 16;
                return (int)(h % (uint)count);
            }
        }

        private static int HexByte(char hi, char lo)
        {
            int a = HexNibble(hi);
            int b = HexNibble(lo);
            return (a < 0 || b < 0) ? -1 : ((a << 4) | b);
        }

        private static int HexNibble(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }
    }
}
