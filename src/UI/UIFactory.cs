using ColossalFramework.UI;
using UnityEngine;

namespace DistrictPainter
{
    /// <summary>Compact helpers to build consistent ColossalFramework UI controls.</summary>
    internal static class UIFactory
    {
        public static readonly Color32 White = new Color32(255, 255, 255, 255);
        public static readonly Color32 Dim = new Color32(180, 180, 188, 255);
        public static readonly Color32 DarkTrack = new Color32(34, 38, 46, 235);
        public static readonly Color32 PinkActive = new Color32(226, 118, 158, 255);
        public static readonly Color32 PinkSoft = new Color32(246, 180, 202, 255);
        public static readonly Color32 GreenActive = new Color32(105, 205, 130, 255);
        public static readonly Color32 TabIdle = new Color32(150, 155, 165, 255);
        public static readonly Color32 DangerTint = new Color32(220, 105, 100, 255);
        public static readonly Color32 ErrorText = new Color32(255, 130, 115, 255);

        public static UIButton Button(UIComponent parent, string text, string tooltip, float width, float height)
        {
            UIButton b = parent.AddUIComponent<UIButton>();
            b.size = new Vector2(width, height);
            b.text = text;
            b.tooltip = tooltip;
            b.textScale = 0.78f;
            b.normalBgSprite = "ButtonMenu";
            b.hoveredBgSprite = "ButtonMenuHovered";
            b.pressedBgSprite = "ButtonMenuPressed";
            b.focusedBgSprite = "ButtonMenu";
            b.disabledBgSprite = "ButtonMenuDisabled";
            b.canFocus = false;
            b.playAudioEvents = true;
            b.textVerticalAlignment = UIVerticalAlignment.Middle;
            b.textHorizontalAlignment = UIHorizontalAlignment.Center;
            b.textPadding = new RectOffset(2, 2, 3, 0);
            SetTint(b, White, White);
            return b;
        }

        public static void SetTint(UIButton b, Color32 background, Color32 text)
        {
            b.color = background;
            b.hoveredColor = background;
            b.pressedColor = background;
            b.focusedColor = background;
            b.textColor = text;
            b.hoveredTextColor = White;
            b.pressedTextColor = text;
            b.focusedTextColor = text;
        }

        public static UILabel Label(UIComponent parent, string text, float scale, bool interactive)
        {
            UILabel l = parent.AddUIComponent<UILabel>();
            l.text = text;
            l.textScale = scale;
            l.textColor = White;
            l.isInteractive = interactive;
            return l;
        }

        public static UISprite SolidBox(UIComponent parent, float width, float height, Color32 color)
        {
            UISprite s = parent.AddUIComponent<UISprite>();
            s.atlas = IconAtlas.Get();
            s.spriteName = IconAtlas.Solid;
            s.size = new Vector2(width, height);
            s.color = color;
            s.isInteractive = false;
            return s;
        }

        public static UIButton SwatchButton(UIComponent parent, float size)
        {
            UIButton b = parent.AddUIComponent<UIButton>();
            b.atlas = IconAtlas.Get();
            b.normalBgSprite = IconAtlas.Solid;
            b.hoveredBgSprite = IconAtlas.Solid;
            b.pressedBgSprite = IconAtlas.Solid;
            b.focusedBgSprite = IconAtlas.Solid;
            b.size = new Vector2(size, size);
            b.canFocus = false;
            b.playAudioEvents = true;
            return b;
        }

        public static UISlider Slider(
            UIComponent parent,
            float width,
            float min,
            float max,
            float step,
            Color32 fillColor)
        {
            UISlider slider = parent.AddUIComponent<UISlider>();
            slider.size = new Vector2(width, 14f);
            slider.minValue = min;
            slider.maxValue = max;
            slider.stepSize = step;
            slider.orientation = UIOrientation.Horizontal;
            slider.canFocus = false;

            UISprite bg = slider.AddUIComponent<UISprite>();
            bg.atlas = IconAtlas.Get();
            bg.spriteName = IconAtlas.Solid;
            bg.size = new Vector2(width, 6f);
            bg.relativePosition = new Vector3(0f, 4f);
            bg.color = DarkTrack;

            UISprite fill = slider.AddUIComponent<UISprite>();
            fill.atlas = IconAtlas.Get();
            fill.spriteName = IconAtlas.Solid;
            fill.size = new Vector2(width, 6f);
            fill.relativePosition = new Vector3(0f, 4f);
            fill.color = fillColor;
            slider.fillIndicatorObject = fill;
            slider.fillMode = UIFillMode.Fill;

            UISprite thumb = slider.AddUIComponent<UISprite>();
            thumb.atlas = IconAtlas.Get();
            thumb.spriteName = IconAtlas.Solid;
            thumb.size = new Vector2(10f, 14f);
            thumb.color = White;
            slider.thumbObject = thumb;

            return slider;
        }

        public static UITextField TextField(UIComponent parent, float width, float height, int maxLength)
        {
            UITextField tf = parent.AddUIComponent<UITextField>();
            tf.size = new Vector2(width, height);
            tf.normalBgSprite = "TextFieldPanel";
            tf.hoveredBgSprite = "TextFieldPanelHovered";
            tf.focusedBgSprite = "TextFieldPanel";
            tf.selectionSprite = "EmptySprite";
            tf.selectionBackgroundColor = new Color32(200, 100, 145, 255);
            tf.textColor = White;
            tf.textScale = 0.8f;
            tf.padding = new RectOffset(6, 6, 4, 2);
            tf.horizontalAlignment = UIHorizontalAlignment.Left;
            tf.verticalAlignment = UIVerticalAlignment.Middle;
            tf.maxLength = maxLength;
            tf.builtinKeyNavigation = true;
            tf.submitOnFocusLost = true;
            tf.selectOnFocus = true;
            return tf;
        }
    }
}
