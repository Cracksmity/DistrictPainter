using System;
using ColossalFramework.UI;
using UnityEngine;

namespace DistrictPainter
{
    /// <summary>Per-level MonoBehaviour: owns PaintTool, Launcher, MainPanel, Alt+P shortcut, and deferred refresh flushes.</summary>
    public sealed class ModController : MonoBehaviour
    {
        private static ModController s_instance;

        private PaintTool m_tool;
        private Launcher m_launcher;
        private MainPanel m_panel;
        private bool m_loggedError;

        public static void ResetPositions()
        {
            if (s_instance == null) return;
            if (s_instance.m_launcher != null) s_instance.m_launcher.ResetPosition();
            if (s_instance.m_panel != null) s_instance.m_panel.ResetPosition();
        }

        private void Awake()
        {
            s_instance = this;
        }

        private void Start()
        {
            try
            {
                ToolController tc = ToolsModifierControl.toolController;
                m_tool = tc.gameObject.GetComponent<PaintTool>();
                if (m_tool == null)
                {
                    m_tool = tc.gameObject.AddComponent<PaintTool>();
                }
                m_tool.enabled = false;

                m_panel = new MainPanel();
                m_panel.Create();

                m_tool.OnZonePicked = delegate(bool isPark, byte id)
                {
                    if (m_panel != null)
                    {
                        m_panel.SelectZoneFromMap(isPark, id);
                    }
                };

                m_launcher = new Launcher();
                m_launcher.Create();
                m_launcher.OnToggleClicked = delegate
                {
                    if (m_panel != null)
                    {
                        m_panel.ToggleVisible();
                    }
                };
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        private void Update()
        {
            try
            {
                // Flush queued district/park area refreshes and deferred LOD dirty layers cleanly on main thread
                ColorStore.FlushQueuedRefreshes();
                SmartMaskEngine.FlushPendingDirtyLayers();

                // Alt+P hotkey to toggle panel (skip if user is typing in a UI text field)
                if (Settings.Data.EnableHotkey
                    && !(UIView.activeComponent is UITextField)
                    && (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt))
                    && Input.GetKeyDown(KeyCode.P))
                {
                    if (m_panel != null)
                    {
                        m_panel.ToggleVisible();
                    }
                }

                if (m_launcher != null && m_panel != null)
                {
                    m_launcher.SetActive(m_panel.IsVisible || PaintTool.IsActive);
                }

                if (m_panel != null)
                {
                    m_panel.UpdatePanel();
                }
            }
            catch (Exception e)
            {
                if (!m_loggedError)
                {
                    m_loggedError = true;
                    Debug.LogException(e);
                }
            }
        }

        private void OnDestroy()
        {
            Settings.Flush();

            if (m_panel != null)
            {
                m_panel.Destroy();
                m_panel = null;
            }
            if (m_launcher != null)
            {
                m_launcher.Destroy();
                m_launcher = null;
            }
            if (m_tool != null)
            {
                try
                {
                    ToolController tc = ToolsModifierControl.toolController;
                    if (tc != null && tc.CurrentTool == m_tool)
                    {
                        ToolsModifierControl.SetTool<DefaultTool>();
                    }
                }
                catch
                {
                }
                Destroy(m_tool);
                m_tool = null;
            }
            if (s_instance == this)
            {
                s_instance = null;
            }
        }
    }
}
