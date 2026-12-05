using ColossalFramework.UI;
using UnityEngine;

namespace DistrictPainter
{
    /// <summary>
    /// Procedural UI texture atlas with a crisp painter's palette launcher icon (4 states)
    /// plus a clean solid white sprite ("DpSolid") for color swatches and slider bars.
    /// </summary>
    internal static class IconAtlas
    {
        public const string Normal = "DpNormal";
        public const string Hovered = "DpHovered";
        public const string Pressed = "DpPressed";
        public const string Active = "DpActive";
        public const string Solid = "DpSolid";

        private const int Size = 64;
        private static UITextureAtlas s_atlas;

        public static UITextureAtlas Get()
        {
            if (s_atlas != null)
            {
                return s_atlas;
            }

            string[] names = { Normal, Hovered, Pressed, Active, Solid };
            Color[] backgrounds =
            {
                new Color32(46, 36, 48, 238),
                new Color32(72, 50, 74, 246),
                new Color32(158, 72, 108, 255),
                new Color32(204, 96, 138, 255),
                Color.white
            };

            Texture2D atlasTexture = new Texture2D(Size * names.Length, Size, TextureFormat.ARGB32, false);
            atlasTexture.filterMode = FilterMode.Bilinear;
            atlasTexture.wrapMode = TextureWrapMode.Clamp;

            s_atlas = ScriptableObject.CreateInstance<UITextureAtlas>();
            s_atlas.name = "DistrictPainterAtlas";
            Material material = Object.Instantiate(UIView.GetAView().defaultAtlas.material);
            material.mainTexture = atlasTexture;
            s_atlas.material = material;

            for (int i = 0; i < names.Length; i++)
            {
                Color[] pixels = (names[i] == Solid) ? DrawSolidWhite() : DrawPaletteIcon(backgrounds[i]);
                atlasTexture.SetPixels(i * Size, 0, Size, Size, pixels);

                Texture2D sprite = new Texture2D(Size, Size, TextureFormat.ARGB32, false);
                sprite.SetPixels(pixels);
                sprite.Apply();

                UITextureAtlas.SpriteInfo info = new UITextureAtlas.SpriteInfo();
                info.name = names[i];
                info.texture = sprite;
                info.region = new Rect(i / (float)names.Length, 0f, 1f / names.Length, 1f);
                s_atlas.AddSprite(info);
            }
            atlasTexture.Apply();
            return s_atlas;
        }

        private static Color[] DrawSolidWhite()
        {
            Color[] pixels = new Color[Size * Size];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = Color.white;
            }
            return pixels;
        }

        private static Color[] DrawPaletteIcon(Color background)
        {
            Color border = new Color(1f, 0.85f, 0.92f, 0.45f);
            Color paletteBody = new Color(0.97f, 0.94f, 0.95f, 1f);
            Color dot1 = new Color(0.96f, 0.58f, 0.72f, 1f); // pink
            Color dot2 = new Color(0.98f, 0.74f, 0.62f, 1f); // peach
            Color dot3 = new Color(0.92f, 0.42f, 0.62f, 1f); // rose
            Color dot4 = new Color(0.84f, 0.64f, 0.92f, 1f); // lavender

            Color[] pixels = new Color[Size * Size];
            float half = Size * 0.5f;

            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float px = x + 0.5f;
                    float py = y + 0.5f;

                    float d = RoundedBox(px - half, py - half, half - 1f, half - 1f, 12f);
                    float cov = Mathf.Clamp01(0.5f - d);
                    if (cov <= 0f)
                    {
                        pixels[y * Size + x] = new Color(0f, 0f, 0f, 0f);
                        continue;
                    }

                    Color c = background;
                    c = Color.Lerp(c, border, Mathf.Clamp01(1.5f - Mathf.Abs(d + 1.5f)) * border.a);

                    // Artist palette oval with thumb notch on bottom-right
                    float ox = (px - 32f) / 19f;
                    float oy = (py - 32f) / 17.5f;
                    float outerDist = (Mathf.Sqrt(ox * ox + oy * oy) - 1f) * 18f;
                    float notchDist = Vector2.Distance(new Vector2(px, py), new Vector2(43f, 22f)) - 7.5f;
                    float palDist = Mathf.Max(outerDist, -notchDist);
                    float palCov = Mathf.Clamp01(0.5f - palDist);
                    if (palCov > 0f)
                    {
                        c = Color.Lerp(c, paletteBody, palCov);
                    }

                    // Four pastel paint dots on the palette
                    c = BlendCircle(c, px, py, 22f, 36f, 4.3f, dot1);
                    c = BlendCircle(c, px, py, 30f, 43f, 4.3f, dot2);
                    c = BlendCircle(c, px, py, 40f, 40f, 4.3f, dot3);
                    c = BlendCircle(c, px, py, 25f, 25f, 4.0f, dot4);

                    c.a *= cov;
                    pixels[y * Size + x] = c;
                }
            }
            return pixels;
        }

        private static Color BlendCircle(Color dst, float px, float py, float cx, float cy, float r, Color fill)
        {
            float d = Vector2.Distance(new Vector2(px, py), new Vector2(cx, cy)) - r;
            float cov = Mathf.Clamp01(0.5f - d);
            if (cov <= 0f) return dst;
            Color res = Color.Lerp(dst, fill, cov);
            res.a = Mathf.Max(dst.a, cov);
            return res;
        }

        private static float RoundedBox(float x, float y, float halfW, float halfH, float radius)
        {
            float qx = Mathf.Abs(x) - (halfW - radius);
            float qy = Mathf.Abs(y) - (halfH - radius);
            float ox = Mathf.Max(qx, 0f);
            float oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        }
    }
}
