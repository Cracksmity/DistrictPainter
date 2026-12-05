using System;
using System.Collections.Generic;
using ColossalFramework;
using ColossalFramework.UI;
using UnityEngine;

namespace DistrictPainter
{
    /// <summary>
    /// Compact two-tab control panel:
    ///   - Zones tab: assign palettes, intensity, smart mask, and dark-facade lightening to Districts & Park Areas.
    ///   - Brush tab: interactive 3D tool for single/radius painting, eyedropper, erasing, and building/prefab inspection.
    /// </summary>
    internal sealed class MainPanel
    {
        private const float Width = 344f;
        private const float Pad = 10f;
        private const float InnerW = Width - 2f * Pad;

        private struct ZoneEntry
        {
            public byte Id;
            public string Name;
        }

        private UIPanel m_panel;
        private UIButton m_tabZonesBtn;
        private UIButton m_tabBrushBtn;
        private UIPanel m_zonesContainer;
        private UIPanel m_brushContainer;

        // Zones tab controls
        private UIButton m_typeDistrictBtn;
        private UIButton m_typeParkBtn;
        private UIButton m_zonePrevBtn;
        private UILabel m_zoneNameLabel;
        private UIButton m_zoneNextBtn;
        private UIButton m_zonePickBtn;
        private UIButton m_zoneEnableBtn;
        private UIButton m_presetPrevBtn;
        private UILabel m_presetNameLabel;
        private UIButton m_presetNextBtn;
        private UIButton[] m_swatchButtons;
        private UISprite[] m_swatchBorders;
        private UIButton m_addColorBtn;
        private UIButton m_remColorBtn;
        private UISlider m_zoneR;
        private UISlider m_zoneG;
        private UISlider m_zoneB;
        private UILabel m_zoneRVal;
        private UILabel m_zoneGVal;
        private UILabel m_zoneBVal;
        private UITextField m_zoneHex;
        private UISlider m_intensitySlider;
        private UILabel m_intensityVal;
        private UIButton m_shuffleBtn;
        private UIButton m_zoneForceMaskBtn;
        private UIButton m_zoneLightenBtn;
        private UISlider m_zoneLightenSlider;
        private UILabel m_zoneLightenVal;
        private UIButton m_zoneApplySmartBtn;
        private UIButton m_zoneClearBtn;

        // Brush tab controls
        private UIButton m_brushToggleToolBtn;
        private UIButton[] m_modeBtns;
        private UIButton m_radiusPrevBtn;
        private UILabel m_radiusValLabel;
        private UIButton m_radiusNextBtn;
        private UIButton m_subBuildingsBtn;
        private UIPanel m_brushPaintSection;
        private UIButton m_brushUsePaletteBtn;
        private UIButton m_brushPresetPrevBtn;
        private UILabel m_brushPresetLabel;
        private UIButton m_brushPresetNextBtn;
        private UISprite m_brushPreview;
        private UISlider m_brushR;
        private UISlider m_brushG;
        private UISlider m_brushB;
        private UILabel m_brushRVal;
        private UILabel m_brushGVal;
        private UILabel m_brushBVal;
        private UITextField m_brushHex;
        private UIButton[] m_quickSwatches;

        // Inspect section (inside Brush tab)
        private UIPanel m_inspectSection;
        private UILabel m_inspectTitle;
        private UILabel m_inspectMaskLabel;
        private UILabel m_inspectSourceLabel;
        private UIButton m_inspectForceBldgBtn;
        private UIButton m_inspectForcePrefabBtn;
        private UIButton m_inspectLightBldgBtn;
        private UISlider m_inspectLightSlider;
        private UILabel m_inspectLightVal;
        private UIButton m_inspectLightPrefabBtn;
        private UIButton m_inspectClearBtn;

        // Footer
        private UILabel m_statusLabel;
        private UILabel m_hintLabel;

        // Panel state
        private bool m_visible;
        private bool m_onBrushTab;
        private bool m_isParkMode;
        private byte m_selectedZoneId;
        private int m_selectedPresetIndex;
        private int m_selectedSwatchIndex;
        private bool m_suppressEvents;

        private readonly List<ZoneEntry> m_zoneList = new List<ZoneEntry>();
        private int m_lastStoreVersion = -1;
        private int m_lastToolVersion = -1;
        private bool m_lastToolActive;
        private float m_zonePollTimer;

        public bool IsVisible
        {
            get { return m_visible; }
        }

        public void Create()
        {
            UIView view = UIView.GetAView();
            m_panel = (UIPanel)view.AddUIComponent(typeof(UIPanel));
            m_panel.name = "DistrictPainterPanel";
            m_panel.backgroundSprite = "UnlockingPanel2";
            m_panel.width = Width;
            m_panel.height = 510f;
            m_panel.isInteractive = true;
            m_panel.canFocus = true;

            UIDragHandle drag = m_panel.AddUIComponent<UIDragHandle>();
            drag.target = m_panel;
            drag.relativePosition = Vector3.zero;
            drag.size = new Vector2(Width - 40f, 34f);

            UILabel title = UIFactory.Label(m_panel, Loc.T("title"), 0.95f, false);
            title.textColor = UIFactory.PinkSoft;
            title.relativePosition = new Vector3(12f, 10f);

            UIButton close = UIFactory.Button(m_panel, "X", Loc.T("tip.close"), 28f, 22f);
            close.relativePosition = new Vector3(Width - 36f, 6f);
            close.eventClicked += delegate { SetVisible(false); };

            // Main tab bar
            float tabW = (InnerW - 6f) * 0.5f;
            m_tabZonesBtn = UIFactory.Button(m_panel, Loc.T("tab.zones"), "", tabW, 26f);
            m_tabZonesBtn.relativePosition = new Vector3(Pad, 38f);
            m_tabZonesBtn.eventClicked += delegate { SelectTab(false); };

            m_tabBrushBtn = UIFactory.Button(m_panel, Loc.T("tab.brush"), "", tabW, 26f);
            m_tabBrushBtn.relativePosition = new Vector3(Pad + tabW + 6f, 38f);
            m_tabBrushBtn.eventClicked += delegate { SelectTab(true); };

            BuildZonesTab(70f);
            BuildBrushTab(70f);

            // Footer
            m_statusLabel = UIFactory.Label(m_panel, string.Empty, 0.72f, false);
            m_statusLabel.autoSize = false;
            m_statusLabel.wordWrap = true;
            m_statusLabel.autoHeight = true;
            m_statusLabel.width = InnerW;

            m_hintLabel = UIFactory.Label(m_panel, string.Empty, 0.65f, false);
            m_hintLabel.textColor = UIFactory.Dim;
            m_hintLabel.autoSize = false;
            m_hintLabel.wordWrap = true;
            m_hintLabel.autoHeight = true;
            m_hintLabel.width = InnerW;

            m_panel.eventPositionChanged += delegate
            {
                if (m_panel != null)
                {
                    Settings.Data.PanelX = m_panel.absolutePosition.x;
                    Settings.Data.PanelY = m_panel.absolutePosition.y;
                    Settings.MarkDirty();
                }
            };

            if (Settings.Data.PanelX >= 0f && Settings.Data.PanelY >= 0f)
            {
                m_panel.absolutePosition = new Vector3(Settings.Data.PanelX, Settings.Data.PanelY);
                ClampToScreen();
            }
            else
            {
                ResetPosition();
            }

            SelectTab(false);
            m_panel.isVisible = false;
            m_visible = false;
        }

        private void BuildZonesTab(float topY)
        {
            m_zonesContainer = m_panel.AddUIComponent<UIPanel>();
            m_zonesContainer.relativePosition = new Vector3(Pad, topY);
            m_zonesContainer.size = new Vector2(InnerW, 382f);

            float y = 0f;
            float halfW = (InnerW - 6f) * 0.5f;

            // Districts | Parks switch
            m_typeDistrictBtn = UIFactory.Button(m_zonesContainer, Loc.T("zone.districts"), "", halfW, 24f);
            m_typeDistrictBtn.relativePosition = new Vector3(0f, y);
            m_typeDistrictBtn.eventClicked += delegate { SetParkMode(false); };

            m_typeParkBtn = UIFactory.Button(m_zonesContainer, Loc.T("zone.parks"), "", halfW, 24f);
            m_typeParkBtn.relativePosition = new Vector3(halfW + 6f, y);
            m_typeParkBtn.eventClicked += delegate { SetParkMode(true); };
            y += 30f;

            // Zone selector row: < [Zone Name] > [Pick]
            m_zonePrevBtn = UIFactory.Button(m_zonesContainer, "<", "", 24f, 24f);
            m_zonePrevBtn.relativePosition = new Vector3(0f, y);
            m_zonePrevBtn.eventClicked += delegate { StepZone(-1); };

            float pickW = 66f;
            float nameW = InnerW - 24f - 24f - pickW - 12f;
            m_zoneNameLabel = UIFactory.Label(m_zonesContainer, Loc.T("zone.none"), 0.8f, false);
            m_zoneNameLabel.autoSize = false;
            m_zoneNameLabel.size = new Vector2(nameW, 24f);
            m_zoneNameLabel.textAlignment = UIHorizontalAlignment.Center;
            m_zoneNameLabel.verticalAlignment = UIVerticalAlignment.Middle;
            m_zoneNameLabel.relativePosition = new Vector3(28f, y);

            m_zoneNextBtn = UIFactory.Button(m_zonesContainer, ">", "", 24f, 24f);
            m_zoneNextBtn.relativePosition = new Vector3(28f + nameW + 4f, y);
            m_zoneNextBtn.eventClicked += delegate { StepZone(1); };

            m_zonePickBtn = UIFactory.Button(m_zonesContainer, Loc.T("zone.pick"), Loc.T("zone.pick.tip"), pickW, 24f);
            m_zonePickBtn.relativePosition = new Vector3(InnerW - pickW, y);
            m_zonePickBtn.eventClicked += delegate { StartPickZone(); };
            y += 30f;

            // Enable/Disable palette toggle
            m_zoneEnableBtn = UIFactory.Button(m_zonesContainer, Loc.T("zone.disabled"), "", InnerW, 26f);
            m_zoneEnableBtn.relativePosition = new Vector3(0f, y);
            m_zoneEnableBtn.eventClicked += delegate { ToggleZoneEnabled(); };
            y += 32f;

            // Preset selector
            UILabel presetLbl = UIFactory.Label(m_zonesContainer, Loc.T("zone.preset"), 0.75f, false);
            presetLbl.relativePosition = new Vector3(0f, y + 4f);

            m_presetPrevBtn = UIFactory.Button(m_zonesContainer, "<", "", 24f, 22f);
            m_presetPrevBtn.relativePosition = new Vector3(58f, y);
            m_presetPrevBtn.eventClicked += delegate { ApplyPresetOffset(-1); };

            float pNameW = InnerW - 58f - 24f - 24f - 8f;
            m_presetNameLabel = UIFactory.Label(m_zonesContainer, Palettes.All[0].DisplayName, 0.78f, false);
            m_presetNameLabel.autoSize = false;
            m_presetNameLabel.size = new Vector2(pNameW, 22f);
            m_presetNameLabel.textAlignment = UIHorizontalAlignment.Center;
            m_presetNameLabel.verticalAlignment = UIVerticalAlignment.Middle;
            m_presetNameLabel.relativePosition = new Vector3(86f, y);

            m_presetNextBtn = UIFactory.Button(m_zonesContainer, ">", "", 24f, 22f);
            m_presetNextBtn.relativePosition = new Vector3(InnerW - 24f, y);
            m_presetNextBtn.eventClicked += delegate { ApplyPresetOffset(1); };
            y += 28f;

            // Swatches label + 6 swatches + +/- buttons
            UILabel swLbl = UIFactory.Label(m_zonesContainer, Loc.T("zone.colors"), 0.72f, false);
            swLbl.textColor = UIFactory.Dim;
            swLbl.relativePosition = new Vector3(0f, y);
            y += 16f;

            m_swatchButtons = new UIButton[ZonePalette.MaxColors];
            m_swatchBorders = new UISprite[ZonePalette.MaxColors];
            float swSize = 32f;
            float swGap = 8f;
            for (int i = 0; i < ZonePalette.MaxColors; i++)
            {
                int idx = i;
                float x = i * (swSize + swGap);
                UISprite border = UIFactory.SolidBox(m_zonesContainer, swSize + 4f, swSize + 4f, UIFactory.White);
                border.relativePosition = new Vector3(x - 2f, y - 2f);
                m_swatchBorders[i] = border;

                UIButton sb = UIFactory.SwatchButton(m_zonesContainer, swSize);
                sb.relativePosition = new Vector3(x, y);
                sb.eventClicked += delegate
                {
                    m_selectedSwatchIndex = idx;
                    RefreshZoneUI();
                };
                m_swatchButtons[i] = sb;
            }

            m_remColorBtn = UIFactory.Button(m_zonesContainer, "-", "", 26f, 32f);
            m_remColorBtn.relativePosition = new Vector3(InnerW - 56f, y);
            m_remColorBtn.eventClicked += delegate { RemoveZoneColor(); };

            m_addColorBtn = UIFactory.Button(m_zonesContainer, "+", "", 26f, 32f);
            m_addColorBtn.relativePosition = new Vector3(InnerW - 26f, y);
            m_addColorBtn.eventClicked += delegate { AddZoneColor(); };
            y += 40f;

            // RGB Sliders + HEX field for active swatch
            BuildRgbPicker(m_zonesContainer, y, out m_zoneR, out m_zoneG, out m_zoneB, out m_zoneRVal, out m_zoneGVal, out m_zoneBVal, out m_zoneHex, OnZoneColorSliderChanged, OnZoneHexSubmitted);
            y += 62f;

            // Intensity slider + Shuffle button
            UILabel intLbl = UIFactory.Label(m_zonesContainer, Loc.T("zone.intensity"), 0.75f, false);
            intLbl.relativePosition = new Vector3(0f, y + 3f);
            m_intensityVal = UIFactory.Label(m_zonesContainer, "100%", 0.72f, false);
            m_intensityVal.relativePosition = new Vector3(72f, y + 3f);

            m_intensitySlider = UIFactory.Slider(m_zonesContainer, 128f, 0f, 100f, 2f, UIFactory.PinkActive);
            m_intensitySlider.relativePosition = new Vector3(114f, y + 4f);
            m_intensitySlider.eventValueChanged += delegate(UIComponent c, float val)
            {
                if (m_suppressEvents) return;
                ZonePalette z = GetCurrentZonePalette(false);
                if (z == null) return;
                z.Intensity = val / 100f;
                m_intensityVal.text = Mathf.RoundToInt(val) + "%";
                ColorStore.RefreshZoneBuildings(m_isParkMode, m_selectedZoneId);
            };

            m_shuffleBtn = UIFactory.Button(m_zonesContainer, Loc.T("zone.shuffle"), Loc.T("zone.shuffle.tip"), 72f, 22f);
            m_shuffleBtn.relativePosition = new Vector3(InnerW - 72f, y);
            m_shuffleBtn.eventClicked += delegate
            {
                ZonePalette z = GetCurrentZonePalette(false);
                if (z == null) return;
                z.Seed++;
                ColorStore.RefreshZoneBuildings(m_isParkMode, m_selectedZoneId);
            };
            y += 28f;

            // Smart Mask + Lighten Dark toggles
            m_zoneForceMaskBtn = UIFactory.Button(m_zonesContainer, Loc.T("zone.forcemask"), Loc.T("zone.forcemask.tip"), halfW, 24f);
            m_zoneForceMaskBtn.relativePosition = new Vector3(0f, y);
            m_zoneForceMaskBtn.eventClicked += delegate { ToggleZoneForceMask(); };

            m_zoneLightenBtn = UIFactory.Button(m_zonesContainer, Loc.T("zone.lighten"), Loc.T("zone.lighten.tip"), halfW, 24f);
            m_zoneLightenBtn.relativePosition = new Vector3(halfW + 6f, y);
            m_zoneLightenBtn.eventClicked += delegate { ToggleZoneLighten(); };
            y += 28f;

            // Lighten strength slider
            UILabel lLbl = UIFactory.Label(m_zonesContainer, Loc.T("zone.lighten") + ":", 0.72f, false);
            lLbl.textColor = UIFactory.Dim;
            lLbl.relativePosition = new Vector3(0f, y + 2f);
            m_zoneLightenSlider = UIFactory.Slider(m_zonesContainer, 155f, 10f, 100f, 10f, UIFactory.PinkSoft);
            m_zoneLightenSlider.relativePosition = new Vector3(114f, y + 2f);
            m_zoneLightenSlider.eventValueChanged += delegate(UIComponent c, float val)
            {
                if (m_suppressEvents) return;
                ZonePalette z = GetCurrentZonePalette(false);
                if (z == null) return;
                z.LightenStrength = val / 100f;
                z.LightenEnabled = true;
                m_zoneLightenVal.text = Mathf.RoundToInt(val) + "%";
                RefreshZoneUI();
                ColorStore.RefreshZoneBuildings(m_isParkMode, m_selectedZoneId);
            };
            m_zoneLightenVal = UIFactory.Label(m_zonesContainer, "55%", 0.72f, false);
            m_zoneLightenVal.relativePosition = new Vector3(InnerW - 40f, y + 2f);
            y += 24f;

            // Apply smart LOD mask to zone + Reset zone
            m_zoneApplySmartBtn = UIFactory.Button(m_zonesContainer, Loc.T("zone.applysmart"), Loc.T("zone.forcemask.tip"), InnerW - 110f, 24f);
            m_zoneApplySmartBtn.relativePosition = new Vector3(0f, y);
            m_zoneApplySmartBtn.eventClicked += delegate
            {
                if (m_selectedZoneId == 0) return;
                ZonePalette z = GetCurrentZonePalette(true);
                z.Enabled = true;
                z.ForceMask = true;
                int n = SmartMaskEngine.ApplySmartMaskToZone(m_isParkMode, m_selectedZoneId);
                if (PaintTool.Instance != null)
                {
                    PaintTool.Instance.SetStatus(Loc.F("status.smart_done", n), false);
                }
                RefreshZoneUI();
            };

            m_zoneClearBtn = UIFactory.Button(m_zonesContainer, Loc.T("zone.clear"), "", 104f, 24f);
            m_zoneClearBtn.relativePosition = new Vector3(InnerW - 104f, y);
            UIFactory.SetTint(m_zoneClearBtn, UIFactory.DangerTint, UIFactory.White);
            m_zoneClearBtn.eventClicked += delegate
            {
                if (m_selectedZoneId == 0) return;
                ColorStore.ClearZone(m_isParkMode, m_selectedZoneId);
                RefreshZoneUI();
            };
            y += 28f;

            m_zonesContainer.height = y;
        }

        private void BuildBrushTab(float topY)
        {
            m_brushContainer = m_panel.AddUIComponent<UIPanel>();
            m_brushContainer.relativePosition = new Vector3(Pad, topY);
            m_brushContainer.size = new Vector2(InnerW, 382f);

            float y = 0f;

            // Activate/deactivate 3D tool button
            m_brushToggleToolBtn = UIFactory.Button(m_brushContainer, Loc.T("brush.tool.off"), "", InnerW, 26f);
            m_brushToggleToolBtn.relativePosition = new Vector3(0f, y);
            m_brushToggleToolBtn.eventClicked += delegate
            {
                if (PaintTool.IsActive)
                {
                    PaintTool.Deactivate();
                }
                else
                {
                    PaintTool.Activate(PaintTool.Instance != null ? PaintTool.Instance.Mode : PaintToolMode.Paint);
                }
                RefreshBrushUI();
            };
            y += 32f;

            // 4 mode buttons: Paint | Pick | Erase | Inspect
            m_modeBtns = new UIButton[4];
            string[] modeKeys = { "brush.mode.paint", "brush.mode.pick", "brush.mode.erase", "brush.mode.inspect" };
            float mW = (InnerW - 12f) / 4f;
            for (int i = 0; i < 4; i++)
            {
                PaintToolMode m = (PaintToolMode)i;
                UIButton b = UIFactory.Button(m_brushContainer, Loc.T(modeKeys[i]), "", mW, 24f);
                b.relativePosition = new Vector3(i * (mW + 4f), y);
                b.eventClicked += delegate
                {
                    PaintTool.Activate(m);
                    RefreshBrushUI();
                };
                m_modeBtns[i] = b;
            }
            y += 30f;

            // Brush radius + Include sub-buildings row
            UILabel rLbl = UIFactory.Label(m_brushContainer, Loc.T("brush.radius") + ":", 0.72f, false);
            rLbl.relativePosition = new Vector3(0f, y + 4f);

            m_radiusPrevBtn = UIFactory.Button(m_brushContainer, "-", "", 22f, 22f);
            m_radiusPrevBtn.relativePosition = new Vector3(84f, y);
            m_radiusPrevBtn.eventClicked += delegate
            {
                if (PaintTool.Instance != null) PaintTool.Instance.StepRadius(-1);
                RefreshBrushUI();
            };

            m_radiusValLabel = UIFactory.Label(m_brushContainer, Loc.T("brush.single"), 0.74f, false);
            m_radiusValLabel.autoSize = false;
            m_radiusValLabel.size = new Vector2(46f, 22f);
            m_radiusValLabel.textAlignment = UIHorizontalAlignment.Center;
            m_radiusValLabel.verticalAlignment = UIVerticalAlignment.Middle;
            m_radiusValLabel.relativePosition = new Vector3(108f, y);

            m_radiusNextBtn = UIFactory.Button(m_brushContainer, "+", "", 22f, 22f);
            m_radiusNextBtn.relativePosition = new Vector3(156f, y);
            m_radiusNextBtn.eventClicked += delegate
            {
                if (PaintTool.Instance != null) PaintTool.Instance.StepRadius(1);
                RefreshBrushUI();
            };

            m_subBuildingsBtn = UIFactory.Button(m_brushContainer, Loc.T("brush.subbuildings"), "", InnerW - 186f, 22f);
            m_subBuildingsBtn.textScale = 0.68f;
            m_subBuildingsBtn.relativePosition = new Vector3(186f, y);
            m_subBuildingsBtn.eventClicked += delegate
            {
                if (PaintTool.Instance != null) PaintTool.Instance.IncludeSubBuildings = !PaintTool.Instance.IncludeSubBuildings;
                RefreshBrushUI();
            };
            y += 30f;

            // Paint / Pick / Erase sub-section
            m_brushPaintSection = m_brushContainer.AddUIComponent<UIPanel>();
            m_brushPaintSection.relativePosition = new Vector3(0f, y);
            m_brushPaintSection.size = new Vector2(InnerW, 210f);

            float py = 0f;
            m_brushUsePaletteBtn = UIFactory.Button(m_brushPaintSection, Loc.T("brush.usesingle"), "", InnerW, 24f);
            m_brushUsePaletteBtn.relativePosition = new Vector3(0f, py);
            m_brushUsePaletteBtn.eventClicked += delegate
            {
                if (PaintTool.Instance != null) PaintTool.Instance.UsePalette = !PaintTool.Instance.UsePalette;
                RefreshBrushUI();
            };
            py += 30f;

            // Brush preset switcher (for quick swatches & random palette brush)
            UILabel bpLbl = UIFactory.Label(m_brushPaintSection, Loc.T("zone.preset"), 0.74f, false);
            bpLbl.relativePosition = new Vector3(0f, py + 4f);

            m_brushPresetPrevBtn = UIFactory.Button(m_brushPaintSection, "<", "", 24f, 22f);
            m_brushPresetPrevBtn.relativePosition = new Vector3(58f, py);
            m_brushPresetPrevBtn.eventClicked += delegate
            {
                if (PaintTool.Instance != null) PaintTool.Instance.BrushPresetIndex--;
                RefreshBrushUI();
            };

            float bpW = InnerW - 58f - 24f - 24f - 8f;
            m_brushPresetLabel = UIFactory.Label(m_brushPaintSection, Palettes.All[0].DisplayName, 0.76f, false);
            m_brushPresetLabel.autoSize = false;
            m_brushPresetLabel.size = new Vector2(bpW, 22f);
            m_brushPresetLabel.textAlignment = UIHorizontalAlignment.Center;
            m_brushPresetLabel.verticalAlignment = UIVerticalAlignment.Middle;
            m_brushPresetLabel.relativePosition = new Vector3(86f, py);

            m_brushPresetNextBtn = UIFactory.Button(m_brushPaintSection, ">", "", 24f, 22f);
            m_brushPresetNextBtn.relativePosition = new Vector3(InnerW - 24f, py);
            m_brushPresetNextBtn.eventClicked += delegate
            {
                if (PaintTool.Instance != null) PaintTool.Instance.BrushPresetIndex++;
                RefreshBrushUI();
            };
            py += 28f;

            // Quick swatches from current preset
            UILabel qLbl = UIFactory.Label(m_brushPaintSection, Loc.T("brush.quick"), 0.72f, false);
            qLbl.textColor = UIFactory.Dim;
            qLbl.relativePosition = new Vector3(0f, py);
            py += 16f;

            m_quickSwatches = new UIButton[ZonePalette.MaxColors];
            for (int i = 0; i < ZonePalette.MaxColors; i++)
            {
                int idx = i;
                UIButton q = UIFactory.SwatchButton(m_brushPaintSection, 28f);
                q.relativePosition = new Vector3(i * 34f, py);
                q.eventClicked += delegate
                {
                    if (PaintTool.Instance == null) return;
                    Palettes.Preset pr = Palettes.All[PaintTool.Instance.BrushPresetIndex];
                    if (idx < pr.Colors.Length)
                    {
                        PaintTool.Instance.BrushColor = pr.Colors[idx];
                        PaintTool.Instance.UsePalette = false;
                        RefreshBrushUI();
                    }
                };
                m_quickSwatches[i] = q;
            }

            // Live brush swatch preview on the right
            m_brushPreview = UIFactory.SolidBox(m_brushPaintSection, 66f, 28f, new Color32(244, 166, 186, 255));
            m_brushPreview.relativePosition = new Vector3(InnerW - 66f, py);
            py += 36f;

            // Brush RGB + HEX
            BuildRgbPicker(m_brushPaintSection, py, out m_brushR, out m_brushG, out m_brushB, out m_brushRVal, out m_brushGVal, out m_brushBVal, out m_brushHex, OnBrushColorSliderChanged, OnBrushHexSubmitted);
            py += 64f;
            m_brushPaintSection.height = py;

            // Inspect sub-section (shown when Mode == Inspect)
            m_inspectSection = m_brushContainer.AddUIComponent<UIPanel>();
            m_inspectSection.relativePosition = new Vector3(0f, y);
            m_inspectSection.size = new Vector2(InnerW, 210f);

            float iy = 0f;
            m_inspectTitle = UIFactory.Label(m_inspectSection, Loc.T("brush.inspect.empty"), 0.78f, false);
            m_inspectTitle.autoSize = false;
            m_inspectTitle.wordWrap = true;
            m_inspectTitle.autoHeight = true;
            m_inspectTitle.width = InnerW;
            m_inspectTitle.relativePosition = new Vector3(0f, iy);
            iy += 32f;

            m_inspectMaskLabel = UIFactory.Label(m_inspectSection, "", 0.74f, false);
            m_inspectMaskLabel.textColor = UIFactory.PinkSoft;
            m_inspectMaskLabel.relativePosition = new Vector3(0f, iy);
            iy += 18f;

            m_inspectSourceLabel = UIFactory.Label(m_inspectSection, "", 0.74f, false);
            m_inspectSourceLabel.textColor = UIFactory.Dim;
            m_inspectSourceLabel.relativePosition = new Vector3(0f, iy);
            iy += 24f;

            float halfW = (InnerW - 6f) * 0.5f;
            m_inspectForceBldgBtn = UIFactory.Button(m_inspectSection, Loc.T("brush.force_building"), "", halfW, 24f);
            m_inspectForceBldgBtn.textScale = 0.68f;
            m_inspectForceBldgBtn.relativePosition = new Vector3(0f, iy);
            m_inspectForceBldgBtn.eventClicked += delegate { ToggleInspectBuildingForceMask(); };

            m_inspectForcePrefabBtn = UIFactory.Button(m_inspectSection, Loc.T("brush.force_prefab"), "", halfW, 24f);
            m_inspectForcePrefabBtn.textScale = 0.68f;
            m_inspectForcePrefabBtn.relativePosition = new Vector3(halfW + 6f, iy);
            m_inspectForcePrefabBtn.eventClicked += delegate { ToggleInspectPrefabForceMask(); };
            iy += 30f;

            m_inspectLightBldgBtn = UIFactory.Button(m_inspectSection, Loc.T("brush.lighten_building"), "", halfW, 24f);
            m_inspectLightBldgBtn.textScale = 0.68f;
            m_inspectLightBldgBtn.relativePosition = new Vector3(0f, iy);
            m_inspectLightBldgBtn.eventClicked += delegate { ToggleInspectBuildingLighten(); };

            m_inspectLightPrefabBtn = UIFactory.Button(m_inspectSection, Loc.T("brush.lighten_prefab"), "", halfW, 24f);
            m_inspectLightPrefabBtn.textScale = 0.68f;
            m_inspectLightPrefabBtn.relativePosition = new Vector3(halfW + 6f, iy);
            m_inspectLightPrefabBtn.eventClicked += delegate { ToggleInspectPrefabLighten(); };
            iy += 30f;

            UILabel ilLbl = UIFactory.Label(m_inspectSection, Loc.T("zone.lighten") + ":", 0.72f, false);
            ilLbl.textColor = UIFactory.Dim;
            ilLbl.relativePosition = new Vector3(0f, iy + 2f);
            m_inspectLightSlider = UIFactory.Slider(m_inspectSection, 155f, 0f, 100f, 10f, UIFactory.PinkSoft);
            m_inspectLightSlider.relativePosition = new Vector3(114f, iy + 2f);
            m_inspectLightSlider.eventValueChanged += delegate(UIComponent c, float val)
            {
                if (m_suppressEvents) return;
                ApplyInspectLightenValue(val / 100f);
            };
            m_inspectLightVal = UIFactory.Label(m_inspectSection, "0%", 0.72f, false);
            m_inspectLightVal.relativePosition = new Vector3(InnerW - 40f, iy + 2f);
            iy += 26f;

            m_inspectClearBtn = UIFactory.Button(m_inspectSection, Loc.T("brush.clear_building"), "", InnerW, 24f);
            UIFactory.SetTint(m_inspectClearBtn, UIFactory.DangerTint, UIFactory.White);
            m_inspectClearBtn.relativePosition = new Vector3(0f, iy);
            m_inspectClearBtn.eventClicked += delegate
            {
                if (PaintTool.Instance == null || PaintTool.Instance.InspectedBuilding == 0) return;
                ColorStore.ClearBuildingAllOverrides(PaintTool.Instance.InspectedBuilding, PaintTool.Instance.IncludeSubBuildings);
                RefreshBrushUI();
            };
            iy += 28f;
            m_inspectSection.height = iy;

            m_brushContainer.height = y + Mathf.Max(m_brushPaintSection.height, m_inspectSection.height);
        }

        private void BuildRgbPicker(
            UIComponent parent,
            float topY,
            out UISlider rSlider,
            out UISlider gSlider,
            out UISlider bSlider,
            out UILabel rVal,
            out UILabel gVal,
            out UILabel bVal,
            out UITextField hexField,
            PropertyChangedEventHandler<float> onSlider,
            PropertyChangedEventHandler<string> onHex)
        {
            float sliderW = 166f;
            float valX = 190f;

            UILabel rl = UIFactory.Label(parent, "R", 0.75f, false);
            rl.textColor = new Color32(255, 130, 130, 255);
            rl.relativePosition = new Vector3(0f, topY + 1f);
            rSlider = UIFactory.Slider(parent, sliderW, 0f, 255f, 1f, new Color32(235, 95, 105, 255));
            rSlider.relativePosition = new Vector3(18f, topY + 2f);
            rSlider.eventValueChanged += onSlider;
            rVal = UIFactory.Label(parent, "244", 0.72f, false);
            rVal.relativePosition = new Vector3(valX, topY + 1f);

            UILabel gl = UIFactory.Label(parent, "G", 0.75f, false);
            gl.textColor = new Color32(135, 235, 150, 255);
            gl.relativePosition = new Vector3(0f, topY + 20f);
            gSlider = UIFactory.Slider(parent, sliderW, 0f, 255f, 1f, new Color32(105, 215, 130, 255));
            gSlider.relativePosition = new Vector3(18f, topY + 21f);
            gSlider.eventValueChanged += onSlider;
            gVal = UIFactory.Label(parent, "166", 0.72f, false);
            gVal.relativePosition = new Vector3(valX, topY + 20f);

            UILabel bl = UIFactory.Label(parent, "B", 0.75f, false);
            bl.textColor = new Color32(130, 185, 255, 255);
            bl.relativePosition = new Vector3(0f, topY + 39f);
            bSlider = UIFactory.Slider(parent, sliderW, 0f, 255f, 1f, new Color32(105, 165, 240, 255));
            bSlider.relativePosition = new Vector3(18f, topY + 40f);
            bSlider.eventValueChanged += onSlider;
            bVal = UIFactory.Label(parent, "186", 0.72f, false);
            bVal.relativePosition = new Vector3(valX, topY + 39f);

            UILabel hl = UIFactory.Label(parent, Loc.T("hex"), 0.72f, false);
            hl.textColor = UIFactory.Dim;
            hl.relativePosition = new Vector3(230f, topY + 2f);

            hexField = UIFactory.TextField(parent, 92f, 24f, 7);
            hexField.relativePosition = new Vector3(230f, topY + 20f);
            hexField.text = "#F4A6BA";
            hexField.eventTextSubmitted += onHex;
        }

        public void SetVisible(bool visible)
        {
            if (m_panel == null) return;
            m_visible = visible;
            m_panel.isVisible = visible;
            if (visible)
            {
                RefreshZoneList();
                RefreshAllUI();
                LayoutFooter();
            }
            else
            {
                PaintTool.Deactivate();
                Settings.Flush();
            }
        }

        public void ToggleVisible()
        {
            SetVisible(!m_visible);
        }

        public void SelectZoneFromMap(bool isPark, byte id)
        {
            m_isParkMode = isPark;
            m_selectedZoneId = id;
            m_onBrushTab = false;
            RefreshZoneList();
            SelectTab(false);
            RefreshAllUI();
        }

        public void UpdatePanel()
        {
            if (m_panel == null || !m_visible)
            {
                return;
            }

            m_zonePollTimer += Time.unscaledDeltaTime;
            bool needRefresh = false;

            if (m_zonePollTimer >= 0.6f)
            {
                m_zonePollTimer = 0f;
                int prevCount = m_zoneList.Count;
                RefreshZoneList();
                if (m_zoneList.Count != prevCount)
                {
                    needRefresh = true;
                }
            }

            if (ColorStore.Version != m_lastStoreVersion)
            {
                m_lastStoreVersion = ColorStore.Version;
                needRefresh = true;
            }

            int tv = PaintTool.Instance != null ? PaintTool.Instance.UiVersion : 0;
            bool ta = PaintTool.IsActive;
            if (tv != m_lastToolVersion || ta != m_lastToolActive)
            {
                m_lastToolVersion = tv;
                m_lastToolActive = ta;
                needRefresh = true;
            }

            if (needRefresh)
            {
                RefreshAllUI();
            }
        }

        public void ResetPosition()
        {
            if (m_panel == null) return;
            m_panel.absolutePosition = new Vector3(92f, 92f);
            ClampToScreen();
        }

        public void Destroy()
        {
            if (m_panel != null)
            {
                UnityEngine.Object.Destroy(m_panel.gameObject);
                m_panel = null;
            }
        }

        // ---- Tab & Zone helpers -----------------------------------------------------------------------

        private void SelectTab(bool brushTab)
        {
            m_onBrushTab = brushTab;
            m_zonesContainer.isVisible = !brushTab;
            m_brushContainer.isVisible = brushTab;

            UIFactory.SetTint(m_tabZonesBtn, !brushTab ? UIFactory.PinkActive : UIFactory.TabIdle, UIFactory.White);
            UIFactory.SetTint(m_tabBrushBtn, brushTab ? UIFactory.PinkActive : UIFactory.TabIdle, UIFactory.White);

            if (!brushTab && PaintTool.IsActive && PaintTool.Instance != null && PaintTool.Instance.Mode != PaintToolMode.PickZone)
            {
                PaintTool.Deactivate();
            }

            RefreshAllUI();
            LayoutFooter();
        }

        private void SetParkMode(bool isPark)
        {
            if (m_isParkMode == isPark) return;
            m_isParkMode = isPark;
            m_selectedZoneId = 0;
            RefreshZoneList();
            RefreshZoneUI();
        }

        private void RefreshZoneList()
        {
            m_zoneList.Clear();
            if (!Singleton<DistrictManager>.exists)
            {
                m_selectedZoneId = 0;
                return;
            }
            DistrictManager dm = Singleton<DistrictManager>.instance;
            if (!m_isParkMode)
            {
                District[] buf = dm.m_districts.m_buffer;
                for (int i = 1; i < buf.Length; i++)
                {
                    if ((buf[i].m_flags & District.Flags.Created) != 0)
                    {
                        m_zoneList.Add(new ZoneEntry { Id = (byte)i, Name = dm.GetDistrictName(i) });
                    }
                }
            }
            else
            {
                DistrictPark[] buf = dm.m_parks.m_buffer;
                for (int i = 1; i < buf.Length; i++)
                {
                    if ((buf[i].m_flags & DistrictPark.Flags.Created) != 0)
                    {
                        m_zoneList.Add(new ZoneEntry { Id = (byte)i, Name = dm.GetParkName(i) });
                    }
                }
            }

            bool found = false;
            for (int i = 0; i < m_zoneList.Count; i++)
            {
                if (m_zoneList[i].Id == m_selectedZoneId)
                {
                    found = true;
                    break;
                }
            }
            if (!found)
            {
                m_selectedZoneId = m_zoneList.Count > 0 ? m_zoneList[0].Id : (byte)0;
            }
        }

        private void StepZone(int delta)
        {
            RefreshZoneList();
            if (m_zoneList.Count == 0) return;
            int idx = 0;
            for (int i = 0; i < m_zoneList.Count; i++)
            {
                if (m_zoneList[i].Id == m_selectedZoneId) { idx = i; break; }
            }
            idx = ((idx + delta) % m_zoneList.Count + m_zoneList.Count) % m_zoneList.Count;
            m_selectedZoneId = m_zoneList[idx].Id;
            RefreshZoneUI();
        }

        private void StartPickZone()
        {
            if (PaintTool.IsActive && PaintTool.Instance != null && PaintTool.Instance.Mode == PaintToolMode.PickZone)
            {
                PaintTool.Deactivate();
            }
            else
            {
                PaintTool.Activate(PaintToolMode.PickZone);
            }
            RefreshZoneUI();
        }

        private ZonePalette GetCurrentZonePalette(bool createIfMissing)
        {
            if (m_selectedZoneId == 0) return null;
            return createIfMissing
                ? ColorStore.GetOrCreateZone(m_isParkMode, m_selectedZoneId)
                : ColorStore.GetZone(m_isParkMode, m_selectedZoneId);
        }

        private void ToggleZoneEnabled()
        {
            if (m_selectedZoneId == 0) return;
            ZonePalette z = GetCurrentZonePalette(true);
            z.Enabled = !z.Enabled;
            ColorStore.Version++;
            ColorStore.RefreshZoneBuildings(m_isParkMode, m_selectedZoneId);
            RefreshZoneUI();
        }

        private void ApplyPresetOffset(int delta)
        {
            int len = Palettes.All.Length;
            m_selectedPresetIndex = ((m_selectedPresetIndex + delta) % len + len) % len;
            Palettes.Preset p = Palettes.All[m_selectedPresetIndex];
            m_presetNameLabel.text = p.DisplayName;

            if (m_selectedZoneId != 0)
            {
                ZonePalette z = GetCurrentZonePalette(true);
                z.ApplyPreset(p);
                z.Enabled = true;
                m_selectedSwatchIndex = 0;
                ColorStore.Version++;
                ColorStore.RefreshZoneBuildings(m_isParkMode, m_selectedZoneId);
            }
            RefreshZoneUI();
        }

        private void AddZoneColor()
        {
            if (m_selectedZoneId == 0) return;
            ZonePalette z = GetCurrentZonePalette(true);
            if (z.Colors.Length >= ZonePalette.MaxColors) return;
            Color32[] arr = new Color32[z.Colors.Length + 1];
            Array.Copy(z.Colors, arr, z.Colors.Length);
            arr[arr.Length - 1] = z.Colors[Mathf.Clamp(m_selectedSwatchIndex, 0, z.Colors.Length - 1)];
            z.Colors = arr;
            m_selectedSwatchIndex = arr.Length - 1;
            z.Enabled = true;
            ColorStore.Version++;
            ColorStore.RefreshZoneBuildings(m_isParkMode, m_selectedZoneId);
            RefreshZoneUI();
        }

        private void RemoveZoneColor()
        {
            if (m_selectedZoneId == 0) return;
            ZonePalette z = GetCurrentZonePalette(false);
            if (z == null || z.Colors.Length <= 1) return;
            int rem = Mathf.Clamp(m_selectedSwatchIndex, 0, z.Colors.Length - 1);
            Color32[] arr = new Color32[z.Colors.Length - 1];
            int k = 0;
            for (int i = 0; i < z.Colors.Length; i++)
            {
                if (i != rem) arr[k++] = z.Colors[i];
            }
            z.Colors = arr;
            m_selectedSwatchIndex = Mathf.Clamp(m_selectedSwatchIndex, 0, arr.Length - 1);
            ColorStore.Version++;
            ColorStore.RefreshZoneBuildings(m_isParkMode, m_selectedZoneId);
            RefreshZoneUI();
        }

        private void OnZoneColorSliderChanged(UIComponent c, float val)
        {
            if (m_suppressEvents || m_selectedZoneId == 0) return;
            ZonePalette z = GetCurrentZonePalette(true);
            int idx = Mathf.Clamp(m_selectedSwatchIndex, 0, z.Colors.Length - 1);
            Color32 col = new Color32(
                (byte)Mathf.RoundToInt(m_zoneR.value),
                (byte)Mathf.RoundToInt(m_zoneG.value),
                (byte)Mathf.RoundToInt(m_zoneB.value),
                255);
            z.Colors[idx] = col;
            z.Enabled = true;
            m_suppressEvents = true;
            m_zoneRVal.text = col.r.ToString();
            m_zoneGVal.text = col.g.ToString();
            m_zoneBVal.text = col.b.ToString();
            m_zoneHex.text = Palettes.ToHex(col);
            ApplySwatchColor(m_swatchButtons[idx], col);
            m_suppressEvents = false;
            ColorStore.RefreshZoneBuildings(m_isParkMode, m_selectedZoneId);
        }

        private void OnZoneHexSubmitted(UIComponent c, string text)
        {
            if (m_suppressEvents || m_selectedZoneId == 0) return;
            Color32 parsed;
            if (!Palettes.TryParseHex(text, out parsed)) return;
            ZonePalette z = GetCurrentZonePalette(true);
            int idx = Mathf.Clamp(m_selectedSwatchIndex, 0, z.Colors.Length - 1);
            z.Colors[idx] = parsed;
            z.Enabled = true;
            ColorStore.RefreshZoneBuildings(m_isParkMode, m_selectedZoneId);
            RefreshZoneUI();
        }

        private void ToggleZoneForceMask()
        {
            if (m_selectedZoneId == 0) return;
            ZonePalette z = GetCurrentZonePalette(true);
            z.ForceMask = !z.ForceMask;
            if (z.ForceMask)
            {
                z.Enabled = true;
            }
            ColorStore.Version++;
            ColorStore.RefreshZoneBuildings(m_isParkMode, m_selectedZoneId);
            RefreshZoneUI();
        }

        private void ToggleZoneLighten()
        {
            if (m_selectedZoneId == 0) return;
            ZonePalette z = GetCurrentZonePalette(true);
            z.LightenEnabled = !z.LightenEnabled;
            if (z.LightenEnabled)
            {
                z.Enabled = true;
                if (z.LightenStrength < 0.1f) z.LightenStrength = 0.55f;
            }
            ColorStore.Version++;
            ColorStore.RefreshZoneBuildings(m_isParkMode, m_selectedZoneId);
            RefreshZoneUI();
        }

        // ---- Brush & Inspect handlers -----------------------------------------------------------------

        private void OnBrushColorSliderChanged(UIComponent c, float val)
        {
            if (m_suppressEvents || PaintTool.Instance == null) return;
            Color32 col = new Color32(
                (byte)Mathf.RoundToInt(m_brushR.value),
                (byte)Mathf.RoundToInt(m_brushG.value),
                (byte)Mathf.RoundToInt(m_brushB.value),
                255);
            PaintTool.Instance.BrushColor = col;
            m_suppressEvents = true;
            m_brushRVal.text = col.r.ToString();
            m_brushGVal.text = col.g.ToString();
            m_brushBVal.text = col.b.ToString();
            m_brushHex.text = Palettes.ToHex(col);
            m_brushPreview.color = col;
            m_suppressEvents = false;
        }

        private void OnBrushHexSubmitted(UIComponent c, string text)
        {
            if (m_suppressEvents || PaintTool.Instance == null) return;
            Color32 parsed;
            if (!Palettes.TryParseHex(text, out parsed)) return;
            PaintTool.Instance.BrushColor = parsed;
            RefreshBrushUI();
        }

        private void ToggleInspectBuildingForceMask()
        {
            if (PaintTool.Instance == null || PaintTool.Instance.InspectedBuilding == 0) return;
            ushort id = PaintTool.Instance.InspectedBuilding;
            bool cur = (ColorStore.BuildingFlags[id] & ColorStore.FlagForceMaskVal) != 0;
            ColorStore.SetBuildingForceMask(id, !cur, PaintTool.Instance.IncludeSubBuildings);
            RefreshBrushUI();
        }

        private void ToggleInspectPrefabForceMask()
        {
            BuildingInfo info = GetInspectedPrefab();
            if (info == null) return;
            PrefabVisualRule cur = ColorStore.GetPrefabRule(info);
            bool nextMask = !(cur != null && cur.ForceMask);
            bool curLight = cur != null && cur.LightenEnabled;
            float curStrength = cur != null ? cur.LightenStrength : 0.55f;
            ColorStore.SetPrefabRule(info, nextMask, curLight, curStrength);
            RefreshBrushUI();
        }

        private void ToggleInspectBuildingLighten()
        {
            if (PaintTool.Instance == null || PaintTool.Instance.InspectedBuilding == 0) return;
            ushort id = PaintTool.Instance.InspectedBuilding;
            bool on = (ColorStore.BuildingFlags[id] & ColorStore.FlagLightenSet) != 0 && ColorStore.BuildingLighten[id] > 5;
            ColorStore.SetBuildingLighten(id, on ? 0f : 0.6f, PaintTool.Instance.IncludeSubBuildings);
            RefreshBrushUI();
        }

        private void ToggleInspectPrefabLighten()
        {
            BuildingInfo info = GetInspectedPrefab();
            if (info == null) return;
            PrefabVisualRule cur = ColorStore.GetPrefabRule(info);
            bool curMask = cur != null && cur.ForceMask;
            bool nextLight = !(cur != null && cur.LightenEnabled);
            float str = (cur != null && cur.LightenStrength > 0.05f) ? cur.LightenStrength : 0.6f;
            ColorStore.SetPrefabRule(info, curMask, nextLight, str);
            RefreshBrushUI();
        }

        private void ApplyInspectLightenValue(float strength)
        {
            if (PaintTool.Instance == null || PaintTool.Instance.InspectedBuilding == 0) return;
            ushort id = PaintTool.Instance.InspectedBuilding;
            BuildingInfo info = GetInspectedPrefab();
            PrefabVisualRule rule = info != null ? ColorStore.GetPrefabRule(info) : null;

            if (rule != null && rule.LightenEnabled)
            {
                ColorStore.SetPrefabRule(info, rule.ForceMask, strength > 0.01f, strength);
            }
            else
            {
                ColorStore.SetBuildingLighten(id, strength, PaintTool.Instance.IncludeSubBuildings);
            }
            m_inspectLightVal.text = Mathf.RoundToInt(strength * 100f) + "%";
        }

        private BuildingInfo GetInspectedPrefab()
        {
            if (PaintTool.Instance == null || PaintTool.Instance.InspectedBuilding == 0 || !Singleton<BuildingManager>.exists)
            {
                return null;
            }
            Building[] buf = Singleton<BuildingManager>.instance.m_buildings.m_buffer;
            ushort id = PaintTool.Instance.InspectedBuilding;
            if (id >= buf.Length || (buf[id].m_flags & Building.Flags.Created) == 0)
            {
                return null;
            }
            return buf[id].Info;
        }

        // ---- UI Synchronization -----------------------------------------------------------------------

        private void RefreshAllUI()
        {
            RefreshZoneUI();
            RefreshBrushUI();
            RefreshFooter();
        }

        private void RefreshZoneUI()
        {
            if (m_zonesContainer == null) return;
            m_suppressEvents = true;
            try
            {
                UIFactory.SetTint(m_typeDistrictBtn, !m_isParkMode ? UIFactory.PinkActive : UIFactory.TabIdle, UIFactory.White);
                UIFactory.SetTint(m_typeParkBtn, m_isParkMode ? UIFactory.PinkActive : UIFactory.TabIdle, UIFactory.White);

                string zName = Loc.T("zone.none");
                for (int i = 0; i < m_zoneList.Count; i++)
                {
                    if (m_zoneList[i].Id == m_selectedZoneId) { zName = m_zoneList[i].Name; break; }
                }
                m_zoneNameLabel.text = zName;

                bool pickingZone = PaintTool.IsActive && PaintTool.Instance != null && PaintTool.Instance.Mode == PaintToolMode.PickZone;
                m_zonePickBtn.text = pickingZone ? Loc.T("zone.pick.active") : Loc.T("zone.pick");
                UIFactory.SetTint(m_zonePickBtn, pickingZone ? UIFactory.GreenActive : UIFactory.White, UIFactory.White);

                bool hasZone = m_selectedZoneId != 0;
                ZonePalette z = GetCurrentZonePalette(false);
                bool enabled = z != null && z.Enabled;

                m_zoneEnableBtn.isEnabled = hasZone;
                m_zoneEnableBtn.text = enabled ? Loc.T("zone.enabled") : Loc.T("zone.disabled");
                UIFactory.SetTint(m_zoneEnableBtn, enabled ? UIFactory.GreenActive : UIFactory.TabIdle, UIFactory.White);

                m_presetNameLabel.text = Palettes.All[m_selectedPresetIndex].DisplayName;

                Color32[] cols = (z != null && z.Colors != null && z.Colors.Length > 0)
                    ? z.Colors
                    : Palettes.All[m_selectedPresetIndex].Colors;

                m_selectedSwatchIndex = Mathf.Clamp(m_selectedSwatchIndex, 0, cols.Length - 1);
                for (int i = 0; i < ZonePalette.MaxColors; i++)
                {
                    bool vis = i < cols.Length;
                    m_swatchButtons[i].isVisible = vis;
                    m_swatchBorders[i].isVisible = vis && (i == m_selectedSwatchIndex);
                    if (vis)
                    {
                        ApplySwatchColor(m_swatchButtons[i], cols[i]);
                    }
                }
                m_addColorBtn.isEnabled = hasZone && cols.Length < ZonePalette.MaxColors;
                m_remColorBtn.isEnabled = hasZone && cols.Length > 1;

                Color32 activeCol = cols[m_selectedSwatchIndex];
                m_zoneR.value = activeCol.r;
                m_zoneG.value = activeCol.g;
                m_zoneB.value = activeCol.b;
                m_zoneRVal.text = activeCol.r.ToString();
                m_zoneGVal.text = activeCol.g.ToString();
                m_zoneBVal.text = activeCol.b.ToString();
                if (!m_zoneHex.hasFocus)
                {
                    m_zoneHex.text = Palettes.ToHex(activeCol);
                }

                float intensityPct = (z != null ? z.Intensity : 1f) * 100f;
                m_intensitySlider.value = intensityPct;
                m_intensityVal.text = Mathf.RoundToInt(intensityPct) + "%";

                bool fm = z != null && z.ForceMask;
                UIFactory.SetTint(m_zoneForceMaskBtn, fm ? UIFactory.PinkActive : UIFactory.TabIdle, UIFactory.White);

                bool li = z != null && z.LightenEnabled;
                UIFactory.SetTint(m_zoneLightenBtn, li ? UIFactory.PinkActive : UIFactory.TabIdle, UIFactory.White);

                float lightPct = (z != null ? z.LightenStrength : 0.55f) * 100f;
                m_zoneLightenSlider.value = lightPct;
                m_zoneLightenVal.text = Mathf.RoundToInt(lightPct) + "%";
            }
            finally
            {
                m_suppressEvents = false;
            }
        }

        private void RefreshBrushUI()
        {
            if (m_brushContainer == null || PaintTool.Instance == null) return;
            m_suppressEvents = true;
            try
            {
                PaintTool t = PaintTool.Instance;
                bool active = PaintTool.IsActive;
                m_brushToggleToolBtn.text = active ? Loc.T("brush.tool.on") : Loc.T("brush.tool.off");
                UIFactory.SetTint(m_brushToggleToolBtn, active ? UIFactory.GreenActive : UIFactory.TabIdle, UIFactory.White);

                for (int i = 0; i < m_modeBtns.Length; i++)
                {
                    bool sel = (int)t.Mode == i;
                    UIFactory.SetTint(m_modeBtns[i], sel ? UIFactory.PinkActive : UIFactory.TabIdle, UIFactory.White);
                }

                m_radiusValLabel.text = t.Radius < 0.5f ? Loc.T("brush.single") : (Mathf.RoundToInt(t.Radius) + " m");
                UIFactory.SetTint(m_subBuildingsBtn, t.IncludeSubBuildings ? UIFactory.GreenActive : UIFactory.TabIdle, UIFactory.White);

                bool isInspect = t.Mode == PaintToolMode.Inspect;
                m_brushPaintSection.isVisible = !isInspect;
                m_inspectSection.isVisible = isInspect;

                if (!isInspect)
                {
                    m_brushUsePaletteBtn.text = t.UsePalette ? Loc.T("brush.usepalette") : Loc.T("brush.usesingle");
                    UIFactory.SetTint(m_brushUsePaletteBtn, t.UsePalette ? UIFactory.PinkActive : UIFactory.TabIdle, UIFactory.White);

                    Palettes.Preset pr = Palettes.All[t.BrushPresetIndex];
                    m_brushPresetLabel.text = pr.DisplayName;
                    for (int i = 0; i < m_quickSwatches.Length; i++)
                    {
                        bool vis = i < pr.Colors.Length;
                        m_quickSwatches[i].isVisible = vis;
                        if (vis) ApplySwatchColor(m_quickSwatches[i], pr.Colors[i]);
                    }

                    Color32 col = t.BrushColor;
                    m_brushPreview.color = col;
                    m_brushR.value = col.r;
                    m_brushG.value = col.g;
                    m_brushB.value = col.b;
                    m_brushRVal.text = col.r.ToString();
                    m_brushGVal.text = col.g.ToString();
                    m_brushBVal.text = col.b.ToString();
                    if (!m_brushHex.hasFocus)
                    {
                        m_brushHex.text = Palettes.ToHex(col);
                    }
                }
                else
                {
                    RefreshInspectSection();
                }
            }
            finally
            {
                m_suppressEvents = false;
            }
        }

        private void RefreshInspectSection()
        {
            ushort id = PaintTool.Instance.InspectedBuilding;
            BuildingInfo info = GetInspectedPrefab();
            if (id == 0 || info == null)
            {
                m_inspectTitle.text = Loc.T("brush.inspect.empty");
                m_inspectMaskLabel.text = "";
                m_inspectSourceLabel.text = "";
                m_inspectForceBldgBtn.isEnabled = false;
                m_inspectForcePrefabBtn.isEnabled = false;
                m_inspectLightBldgBtn.isEnabled = false;
                m_inspectLightPrefabBtn.isEnabled = false;
                m_inspectClearBtn.isEnabled = false;
                return;
            }

            m_inspectForceBldgBtn.isEnabled = true;
            m_inspectForcePrefabBtn.isEnabled = true;
            m_inspectLightBldgBtn.isEnabled = true;
            m_inspectLightPrefabBtn.isEnabled = true;
            m_inspectClearBtn.isEnabled = true;

            m_inspectTitle.text = string.Format("{0} (#{1})", info.GetUncheckedLocalizedTitle(), id);

            NativeMaskStatus st = SmartMaskEngine.GetMaskStatus(info);
            if (st == NativeMaskStatus.Full) m_inspectMaskLabel.text = Loc.T("brush.inspect.mask_yes");
            else if (st == NativeMaskStatus.Partial) m_inspectMaskLabel.text = Loc.T("brush.inspect.mask_partial");
            else m_inspectMaskLabel.text = Loc.T("brush.inspect.mask_no");

            Building[] buf = Singleton<BuildingManager>.instance.m_buildings.m_buffer;
            Color resolved;
            ColorSource src;
            ColorResolver.TryResolveColor(id, ref buf[id], out resolved, out src);
            string srcKey = "brush.inspect.src_vanilla";
            if (src == ColorSource.Manual) srcKey = "brush.inspect.src_override";
            else if (src == ColorSource.Park) srcKey = "brush.inspect.src_park";
            else if (src == ColorSource.District) srcKey = "brush.inspect.src_district";
            m_inspectSourceLabel.text = Loc.T(srcKey);

            bool bForce = (ColorStore.BuildingFlags[id] & ColorStore.FlagForceMaskVal) != 0;
            bool bLight = (ColorStore.BuildingFlags[id] & ColorStore.FlagLightenSet) != 0 && ColorStore.BuildingLighten[id] > 5;
            PrefabVisualRule pr = ColorStore.GetPrefabRule(info);
            bool pForce = pr != null && pr.ForceMask;
            bool pLight = pr != null && pr.LightenEnabled;

            UIFactory.SetTint(m_inspectForceBldgBtn, bForce ? UIFactory.PinkActive : UIFactory.TabIdle, UIFactory.White);
            UIFactory.SetTint(m_inspectForcePrefabBtn, pForce ? UIFactory.PinkActive : UIFactory.TabIdle, UIFactory.White);
            UIFactory.SetTint(m_inspectLightBldgBtn, bLight ? UIFactory.PinkActive : UIFactory.TabIdle, UIFactory.White);
            UIFactory.SetTint(m_inspectLightPrefabBtn, pLight ? UIFactory.PinkActive : UIFactory.TabIdle, UIFactory.White);

            float effLight = pLight ? pr.LightenStrength : (bLight ? ColorStore.BuildingLighten[id] / 255f : 0f);
            m_inspectLightSlider.value = effLight * 100f;
            m_inspectLightVal.text = Mathf.RoundToInt(effLight * 100f) + "%";
        }

        private void RefreshFooter()
        {
            if (m_statusLabel == null || m_hintLabel == null) return;

            if (!Patches.IsPatched)
            {
                m_statusLabel.text = Loc.T("status.no_harmony");
                m_statusLabel.textColor = UIFactory.ErrorText;
                m_statusLabel.isVisible = true;
            }
            else if (PaintTool.Instance != null && !string.IsNullOrEmpty(PaintTool.Instance.StatusMessage))
            {
                m_statusLabel.text = PaintTool.Instance.StatusMessage;
                m_statusLabel.textColor = PaintTool.Instance.StatusIsError ? UIFactory.ErrorText : UIFactory.PinkSoft;
                m_statusLabel.isVisible = true;
            }
            else
            {
                m_statusLabel.isVisible = false;
            }

            string hintKey = "hint.paint";
            if (PaintTool.Instance != null)
            {
                switch (PaintTool.Instance.Mode)
                {
                    case PaintToolMode.PickColor: hintKey = "hint.pick"; break;
                    case PaintToolMode.Erase: hintKey = "hint.erase"; break;
                    case PaintToolMode.Inspect: hintKey = "hint.inspect"; break;
                    case PaintToolMode.PickZone: hintKey = "hint.pickzone"; break;
                }
            }
            m_hintLabel.text = Loc.T(hintKey);
            LayoutFooter();
        }

        private void LayoutFooter()
        {
            float contentBottom = 70f + (m_onBrushTab ? m_brushContainer.height : m_zonesContainer.height);
            float y = contentBottom + 6f;
            if (m_statusLabel.isVisible)
            {
                m_statusLabel.relativePosition = new Vector3(Pad, y);
                y += Mathf.Max(16f, m_statusLabel.height) + 4f;
            }
            m_hintLabel.relativePosition = new Vector3(Pad, y);
            y += Mathf.Max(22f, m_hintLabel.height) + 8f;
            m_panel.height = y;
        }

        private static void ApplySwatchColor(UIButton btn, Color32 col)
        {
            btn.color = col;
            btn.hoveredColor = col;
            btn.pressedColor = col;
            btn.focusedColor = col;
        }

        private void ClampToScreen()
        {
            Vector2 res = UIView.GetAView().GetScreenResolution();
            Vector3 p = m_panel.absolutePosition;
            p.x = Mathf.Clamp(p.x, 4f, Mathf.Max(4f, res.x - m_panel.width - 4f));
            p.y = Mathf.Clamp(p.y, 4f, Mathf.Max(4f, res.y - m_panel.height - 4f));
            m_panel.absolutePosition = p;
        }
    }
}
