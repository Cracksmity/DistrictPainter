using System;
using System.Collections.Generic;
using ColossalFramework;
using UnityEngine;

namespace DistrictPainter
{
    public enum PaintToolMode
    {
        Paint = 0,
        PickColor = 1,
        Erase = 2,
        Inspect = 3,
        PickZone = 4
    }

    /// <summary>
    /// 3D world interaction tool for single-building and radius-brush painting,
    /// color sampling (eyedropper), erasing, inspecting/forcing masks, and picking districts/parks on the map.
    /// </summary>
    public sealed class PaintTool : ToolBase
    {
        public static readonly float[] RadiusPresets = new float[] { 0f, 20f, 45f, 80f, 120f };

        private static readonly Color HoverPaintOverlay = new Color(0.98f, 0.55f, 0.72f, 0.85f);
        private static readonly Color HoverEraseOverlay = new Color(1f, 0.35f, 0.3f, 0.85f);
        private static readonly Color HoverPickOverlay = new Color(0.45f, 0.85f, 1f, 0.85f);
        private static readonly Color HoverInspectOverlay = new Color(1f, 0.85f, 0.35f, 0.9f);

        public static PaintTool Instance { get; private set; }

        private PaintToolMode m_mode = PaintToolMode.Paint;
        private PaintToolMode m_returnMode = PaintToolMode.Paint;
        private Color32 m_brushColor = new Color32(244, 166, 186, 255);
        private int m_brushPresetIndex = 0;
        private bool m_usePalette = false;
        private bool m_includeSubBuildings = true;
        private float m_radius = 0f;

        private Ray m_mouseRay;
        private float m_mouseRayLength;
        private volatile bool m_mouseRayValid;
        private Vector3 m_mousePos;
        private volatile bool m_mousePosValid;
        private volatile ushort m_hoverBuilding;

        private bool m_leftDragging;
        private bool m_rightDragging;
        private readonly HashSet<ushort> m_strokeVisited = new HashSet<ushort>();
        private readonly List<ushort> m_radiusScratch = new List<ushort>();
        private int m_strokeSeed = 1;

        public ushort InspectedBuilding { get; private set; }
        public string StatusMessage { get; private set; }
        public bool StatusIsError { get; private set; }
        public int UiVersion { get; private set; }

        public Action<bool, byte> OnZonePicked;

        public PaintToolMode Mode
        {
            get { return m_mode; }
            set
            {
                if (m_mode != value)
                {
                    if (value != PaintToolMode.PickZone)
                    {
                        m_returnMode = value;
                    }
                    m_mode = value;
                    UiVersion++;
                }
            }
        }

        public Color32 BrushColor
        {
            get { return m_brushColor; }
            set
            {
                m_brushColor = value;
                Settings.Data.BrushColorHex = Palettes.ToHex(value);
                Settings.MarkDirty();
                UiVersion++;
            }
        }

        public int BrushPresetIndex
        {
            get { return m_brushPresetIndex; }
            set
            {
                int len = Palettes.All.Length;
                m_brushPresetIndex = ((value % len) + len) % len;
                UiVersion++;
            }
        }

        public bool UsePalette
        {
            get { return m_usePalette; }
            set
            {
                m_usePalette = value;
                Settings.Data.BrushUsePalette = value;
                Settings.MarkDirty();
                UiVersion++;
            }
        }

        public bool IncludeSubBuildings
        {
            get { return m_includeSubBuildings; }
            set
            {
                m_includeSubBuildings = value;
                Settings.Data.IncludeSubBuildings = value;
                Settings.MarkDirty();
                UiVersion++;
            }
        }

        public float Radius
        {
            get { return m_radius; }
            set
            {
                m_radius = Mathf.Clamp(value, 0f, 160f);
                Settings.Data.BrushRadius = m_radius;
                Settings.MarkDirty();
                UiVersion++;
            }
        }

        public static bool IsActive
        {
            get
            {
                ToolController tc = ToolsModifierControl.toolController;
                return Instance != null && tc != null && tc.CurrentTool == Instance;
            }
        }

        public static void Activate(PaintToolMode mode)
        {
            ToolController tc = ToolsModifierControl.toolController;
            if (Instance == null || tc == null)
            {
                return;
            }
            Instance.Mode = mode;
            if (tc.CurrentTool != Instance)
            {
                tc.CurrentTool = Instance;
            }
        }

        public static void Deactivate()
        {
            ToolController tc = ToolsModifierControl.toolController;
            if (Instance != null && tc != null && tc.CurrentTool == Instance)
            {
                ToolsModifierControl.SetTool<DefaultTool>();
            }
        }

        public void SetStatus(string message, bool isError)
        {
            StatusMessage = message;
            StatusIsError = isError;
            UiVersion++;
        }

        public void StepRadius(int dir)
        {
            int closest = 0;
            float best = float.MaxValue;
            for (int i = 0; i < RadiusPresets.Length; i++)
            {
                float d = Mathf.Abs(RadiusPresets[i] - m_radius);
                if (d < best)
                {
                    best = d;
                    closest = i;
                }
            }
            int next = Mathf.Clamp(closest + dir, 0, RadiusPresets.Length - 1);
            Radius = RadiusPresets[next];
        }

        protected override void Awake()
        {
            base.Awake();
            Instance = this;
            Settings.EnsureLoaded();
            Color32 saved;
            if (Palettes.TryParseHex(Settings.Data.BrushColorHex, out saved))
            {
                m_brushColor = saved;
            }
            m_radius = Mathf.Clamp(Settings.Data.BrushRadius, 0f, 160f);
            m_includeSubBuildings = Settings.Data.IncludeSubBuildings;
            m_usePalette = Settings.Data.BrushUsePalette;
        }

        protected override void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            base.OnDestroy();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            m_hoverBuilding = 0;
            m_leftDragging = false;
            m_rightDragging = false;
            m_strokeVisited.Clear();
            UiVersion++;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            m_hoverBuilding = 0;
            m_leftDragging = false;
            m_rightDragging = false;
            m_mouseRayValid = false;
            m_strokeVisited.Clear();
            try
            {
                ShowToolInfo(false, null, Vector3.zero);
            }
            catch
            {
            }
            UiVersion++;
        }

        protected override void OnToolUpdate()
        {
            base.OnToolUpdate();

            Camera cam = Camera.main;
            if (cam != null)
            {
                m_mouseRay = cam.ScreenPointToRay(Input.mousePosition);
                m_mouseRayLength = cam.farClipPlane;
            }
            m_mouseRayValid = cam != null && !m_toolController.IsInsideUI && Cursor.visible;

            // Validate inspected building still exists
            if (InspectedBuilding != 0 && Singleton<BuildingManager>.exists)
            {
                Building[] buf = Singleton<BuildingManager>.instance.m_buildings.m_buffer;
                if (InspectedBuilding >= buf.Length || (buf[InspectedBuilding].m_flags & Building.Flags.Created) == 0)
                {
                    InspectedBuilding = 0;
                    UiVersion++;
                }
            }

            UpdateTooltip();
        }

        public override void SimulationStep()
        {
            base.SimulationStep();
            if (!m_mouseRayValid)
            {
                m_hoverBuilding = 0;
                return;
            }

            RaycastInput input = new RaycastInput(m_mouseRay, m_mouseRayLength);
            input.m_buildingService = new RaycastService(ItemClass.Service.None, ItemClass.SubService.None, ItemClass.Layer.Default);
            input.m_ignoreBuildingFlags = Building.Flags.None;
            input.m_ignoreTerrain = false;

            RaycastOutput output;
            if (RayCast(input, out output))
            {
                m_hoverBuilding = output.m_building;
                m_mousePos = output.m_hitPos;
                m_mousePosValid = true;
            }
            else
            {
                m_hoverBuilding = 0;
                m_mousePosValid = false;
            }
        }

        protected override void OnToolGUI(Event e)
        {
            base.OnToolGUI(e);

            if (e.type == EventType.KeyDown)
            {
                if (e.keyCode == KeyCode.Escape)
                {
                    if (m_mode == PaintToolMode.PickZone)
                    {
                        Mode = m_returnMode;
                        Deactivate();
                    }
                    else
                    {
                        Deactivate();
                    }
                    e.Use();
                    return;
                }
                if (e.keyCode == KeyCode.LeftBracket || e.keyCode == KeyCode.Minus || e.keyCode == KeyCode.KeypadMinus)
                {
                    StepRadius(-1);
                    e.Use();
                    return;
                }
                if (e.keyCode == KeyCode.RightBracket || e.keyCode == KeyCode.Equals || e.keyCode == KeyCode.KeypadPlus)
                {
                    StepRadius(1);
                    e.Use();
                    return;
                }
            }

            if (m_toolController.IsInsideUI)
            {
                if (e.type == EventType.MouseUp)
                {
                    EndStroke();
                }
                return;
            }

            if (e.type == EventType.MouseDown)
            {
                if (e.button == 0)
                {
                    m_leftDragging = true;
                    m_strokeVisited.Clear();
                    m_strokeSeed++;
                    HandlePrimaryAction(true);
                    e.Use();
                }
                else if (e.button == 1 && (m_mode == PaintToolMode.Paint || m_mode == PaintToolMode.Erase))
                {
                    m_rightDragging = true;
                    m_strokeVisited.Clear();
                    HandleEraseAction();
                    e.Use();
                }
            }
            else if (e.type == EventType.MouseDrag)
            {
                if (m_leftDragging && (m_mode == PaintToolMode.Paint || m_mode == PaintToolMode.Erase))
                {
                    HandlePrimaryAction(false);
                    e.Use();
                }
                else if (m_rightDragging && (m_mode == PaintToolMode.Paint || m_mode == PaintToolMode.Erase))
                {
                    HandleEraseAction();
                    e.Use();
                }
            }
            else if (e.type == EventType.MouseUp)
            {
                if (e.button == 0 || e.button == 1)
                {
                    EndStroke();
                }
            }
        }

        public override void RenderOverlay(RenderManager.CameraInfo cameraInfo)
        {
            base.RenderOverlay(cameraInfo);
            if (!m_mouseRayValid || !m_mousePosValid || !Singleton<BuildingManager>.exists)
            {
                return;
            }

            try
            {
                Building[] buf = Singleton<BuildingManager>.instance.m_buildings.m_buffer;

                // Show brush circle when radius > 0 in Paint / Erase modes
                if ((m_mode == PaintToolMode.Paint || m_mode == PaintToolMode.Erase) && m_radius > 0.5f)
                {
                    Color circleCol = (m_mode == PaintToolMode.Erase || m_rightDragging)
                        ? HoverEraseOverlay
                        : (m_usePalette ? HoverPaintOverlay : new Color(m_brushColor.r / 255f, m_brushColor.g / 255f, m_brushColor.b / 255f, 0.85f));
                    Singleton<RenderManager>.instance.OverlayEffect.DrawCircle(
                        cameraInfo,
                        circleCol,
                        m_mousePos,
                        m_radius * 2f,
                        -1f,
                        1280f,
                        false,
                        true);

                    CollectBuildingsInRadius(m_mousePos, m_radius, m_radiusScratch);
                    int cap = Mathf.Min(m_radiusScratch.Count, 80);
                    for (int i = 0; i < cap; i++)
                    {
                        ushort id = m_radiusScratch[i];
                        BuildingTool.RenderOverlay(cameraInfo, ref buf[id], circleCol, circleCol);
                    }
                    return;
                }

                // Single building highlight
                ushort hover = m_hoverBuilding;
                if (hover != 0 && hover < buf.Length && (buf[hover].m_flags & Building.Flags.Created) != 0)
                {
                    Color col = HoverPaintOverlay;
                    if (m_mode == PaintToolMode.Erase) col = HoverEraseOverlay;
                    else if (m_mode == PaintToolMode.PickColor) col = HoverPickOverlay;
                    else if (m_mode == PaintToolMode.Inspect) col = HoverInspectOverlay;
                    else if (m_mode == PaintToolMode.Paint && !m_usePalette)
                    {
                        col = new Color(m_brushColor.r / 255f, m_brushColor.g / 255f, m_brushColor.b / 255f, 0.9f);
                    }
                    BuildingTool.RenderOverlay(cameraInfo, ref buf[hover], col, col);
                }
                else if (m_mode == PaintToolMode.PickZone)
                {
                    Singleton<RenderManager>.instance.OverlayEffect.DrawCircle(
                        cameraInfo,
                        HoverPickOverlay,
                        m_mousePos,
                        24f,
                        -1f,
                        1280f,
                        false,
                        true);
                }

                // Persistent golden outline around currently inspected building
                if (m_mode == PaintToolMode.Inspect && InspectedBuilding != 0 && InspectedBuilding < buf.Length
                    && (buf[InspectedBuilding].m_flags & Building.Flags.Created) != 0)
                {
                    BuildingTool.RenderOverlay(cameraInfo, ref buf[InspectedBuilding], HoverInspectOverlay, HoverInspectOverlay);
                }
            }
            catch
            {
            }
        }

        private void EndStroke()
        {
            m_leftDragging = false;
            m_rightDragging = false;
            m_strokeVisited.Clear();
        }

        private void HandlePrimaryAction(bool isClick)
        {
            if (m_mode == PaintToolMode.PickZone)
            {
                if (isClick && m_mousePosValid)
                {
                    TryPickZoneAt(m_mousePos);
                }
                return;
            }

            if (m_mode == PaintToolMode.PickColor)
            {
                if (isClick && m_hoverBuilding != 0)
                {
                    TrySampleBuildingColor(m_hoverBuilding);
                }
                return;
            }

            if (m_mode == PaintToolMode.Inspect)
            {
                if (isClick && m_hoverBuilding != 0)
                {
                    InspectedBuilding = m_includeSubBuildings
                        ? ColorStore.GetRootBuilding(m_hoverBuilding)
                        : m_hoverBuilding;
                    UiVersion++;
                }
                return;
            }

            if (m_mode == PaintToolMode.Erase)
            {
                HandleEraseAction();
                return;
            }

            // Paint mode
            if (m_radius > 0.5f && m_mousePosValid)
            {
                CollectBuildingsInRadius(m_mousePos, m_radius, m_radiusScratch);
                for (int i = 0; i < m_radiusScratch.Count; i++)
                {
                    PaintSingleBuilding(m_radiusScratch[i]);
                }
            }
            else if (m_hoverBuilding != 0)
            {
                PaintSingleBuilding(m_hoverBuilding);
            }
        }

        private void HandleEraseAction()
        {
            if (m_radius > 0.5f && m_mousePosValid)
            {
                CollectBuildingsInRadius(m_mousePos, m_radius, m_radiusScratch);
                for (int i = 0; i < m_radiusScratch.Count; i++)
                {
                    EraseSingleBuilding(m_radiusScratch[i]);
                }
            }
            else if (m_hoverBuilding != 0)
            {
                EraseSingleBuilding(m_hoverBuilding);
            }
        }

        private void PaintSingleBuilding(ushort id)
        {
            ushort key = m_includeSubBuildings ? ColorStore.GetRootBuilding(id) : id;
            if (!m_strokeVisited.Add(key))
            {
                return;
            }
            Color32 col = m_brushColor;
            if (m_usePalette)
            {
                Palettes.Preset p = Palettes.All[m_brushPresetIndex];
                if (p.Colors != null && p.Colors.Length > 0)
                {
                    int idx = Palettes.PickIndex(key, m_strokeSeed, p.Colors.Length);
                    col = p.Colors[idx];
                }
            }
            ColorStore.SetBuildingColor(key, col, m_includeSubBuildings);
        }

        private void EraseSingleBuilding(ushort id)
        {
            ushort key = m_includeSubBuildings ? ColorStore.GetRootBuilding(id) : id;
            if (!m_strokeVisited.Add(key))
            {
                return;
            }
            ColorStore.ClearBuildingColor(key, m_includeSubBuildings);
        }

        private void TrySampleBuildingColor(ushort id)
        {
            if (!Singleton<BuildingManager>.exists)
            {
                return;
            }
            Building[] buf = Singleton<BuildingManager>.instance.m_buildings.m_buffer;
            if (id == 0 || id >= buf.Length || (buf[id].m_flags & Building.Flags.Created) == 0)
            {
                return;
            }
            BuildingInfo info = buf[id].Info;
            if (info == null || info.m_buildingAI == null)
            {
                return;
            }
            Color c = info.m_buildingAI.GetColor(id, ref buf[id], InfoManager.InfoMode.None, InfoManager.SubInfoMode.Default);
            BrushColor = (Color32)c;
            UsePalette = false;
            SetStatus(Loc.F("status.picked_color", info.GetUncheckedLocalizedTitle()), false);
            Mode = PaintToolMode.Paint;
        }

        private void TryPickZoneAt(Vector3 pos)
        {
            if (!Singleton<DistrictManager>.exists)
            {
                return;
            }
            DistrictManager dm = Singleton<DistrictManager>.instance;
            byte park = dm.GetPark(pos);
            if (park > 0)
            {
                string name = dm.GetParkName(park);
                SetStatus(Loc.F("status.picked_zone", name), false);
                if (OnZonePicked != null) OnZonePicked(true, park);
                Mode = m_returnMode;
                Deactivate();
                return;
            }
            byte dist = dm.GetDistrict(pos);
            if (dist > 0)
            {
                string name = dm.GetDistrictName(dist);
                SetStatus(Loc.F("status.picked_zone", name), false);
                if (OnZonePicked != null) OnZonePicked(false, dist);
                Mode = m_returnMode;
                Deactivate();
                return;
            }
            SetStatus(Loc.T("status.no_zone_here"), true);
        }

        private void UpdateTooltip()
        {
            if (!m_mouseRayValid || !m_mousePosValid)
            {
                ShowToolInfo(false, null, Vector3.zero);
                return;
            }

            if (m_mode == PaintToolMode.PickZone && Singleton<DistrictManager>.exists)
            {
                DistrictManager dm = Singleton<DistrictManager>.instance;
                byte park = dm.GetPark(m_mousePos);
                if (park > 0)
                {
                    ShowToolInfo(true, dm.GetParkName(park), m_mousePos);
                    return;
                }
                byte dist = dm.GetDistrict(m_mousePos);
                if (dist > 0)
                {
                    ShowToolInfo(true, dm.GetDistrictName(dist), m_mousePos);
                    return;
                }
                ShowToolInfo(false, null, Vector3.zero);
                return;
            }

            if (m_hoverBuilding != 0 && Singleton<BuildingManager>.exists)
            {
                Building[] buf = Singleton<BuildingManager>.instance.m_buildings.m_buffer;
                if (m_hoverBuilding < buf.Length && (buf[m_hoverBuilding].m_flags & Building.Flags.Created) != 0)
                {
                    BuildingInfo info = buf[m_hoverBuilding].Info;
                    if (info != null)
                    {
                        ShowToolInfo(true, info.GetUncheckedLocalizedTitle(), m_mousePos);
                        return;
                    }
                }
            }
            ShowToolInfo(false, null, Vector3.zero);
        }

        /// <summary>Fast spatial query using BuildingManager.m_buildingGrid (64 m cells, 270x270).</summary>
        private static void CollectBuildingsInRadius(Vector3 center, float radius, List<ushort> results)
        {
            results.Clear();
            if (!Singleton<BuildingManager>.exists)
            {
                return;
            }
            BuildingManager bm = Singleton<BuildingManager>.instance;
            ushort[] grid = bm.m_buildingGrid;
            Building[] buf = bm.m_buildings.m_buffer;
            if (grid == null || buf == null)
            {
                return;
            }

            const float cellSize = BuildingManager.BUILDINGGRID_CELL_SIZE; // 64
            const int res = BuildingManager.BUILDINGGRID_RESOLUTION;       // 270
            float halfMap = res * cellSize * 0.5f;
            float rSq = radius * radius;

            int minX = Mathf.Clamp(Mathf.FloorToInt((center.x - radius + halfMap) / cellSize), 0, res - 1);
            int maxX = Mathf.Clamp(Mathf.FloorToInt((center.x + radius + halfMap) / cellSize), 0, res - 1);
            int minZ = Mathf.Clamp(Mathf.FloorToInt((center.z - radius + halfMap) / cellSize), 0, res - 1);
            int maxZ = Mathf.Clamp(Mathf.FloorToInt((center.z + radius + halfMap) / cellSize), 0, res - 1);

            for (int gz = minZ; gz <= maxZ; gz++)
            {
                int row = gz * res;
                for (int gx = minX; gx <= maxX; gx++)
                {
                    ushort id = grid[row + gx];
                    int guard = 0;
                    while (id != 0 && guard++ < 512)
                    {
                        if ((buf[id].m_flags & Building.Flags.Created) != 0)
                        {
                            float dx = buf[id].m_position.x - center.x;
                            float dz = buf[id].m_position.z - center.z;
                            if (dx * dx + dz * dz <= rSq)
                            {
                                results.Add(id);
                            }
                        }
                        id = buf[id].m_nextGridBuilding;
                    }
                }
            }
        }
    }
}
