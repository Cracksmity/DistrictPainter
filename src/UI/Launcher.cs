using System;
using ColossalFramework.UI;
using UnityEngine;

namespace DistrictPainter
{
    /// <summary>
    /// On-screen launcher button. Left click toggles the District Painter panel;
    /// right click + drag repositions it (saved in DistrictPainter.xml).
    /// </summary>
    internal sealed class Launcher
    {
        private const float ButtonSize = 46f;
        private UIButton m_button;
        private bool m_dragging;
        private bool m_active;

        public Action OnToggleClicked;

        public void Create()
        {
            UIView view = UIView.GetAView();
            m_button = (UIButton)view.AddUIComponent(typeof(UIButton));
            m_button.name = "DistrictPainterLauncher";
            m_button.atlas = IconAtlas.Get();
            m_button.size = new Vector2(ButtonSize, ButtonSize);
            m_button.tooltip = Loc.T("tip.launcher");
            m_button.playAudioEvents = true;
            m_button.canFocus = false;
            ApplySprites();

            m_button.eventClicked += delegate(UIComponent c, UIMouseEventParameter p)
            {
                if ((p.buttons & UIMouseButton.Left) != 0 && OnToggleClicked != null)
                {
                    OnToggleClicked();
                }
            };
            m_button.eventMouseDown += delegate(UIComponent c, UIMouseEventParameter p)
            {
                if ((p.buttons & UIMouseButton.Right) != 0)
                {
                    m_dragging = true;
                }
            };
            m_button.eventMouseMove += delegate(UIComponent c, UIMouseEventParameter p)
            {
                if (m_dragging && (p.buttons & UIMouseButton.Right) != 0)
                {
                    float ratio = UIView.GetAView().ratio;
                    Vector3 pos = m_button.position;
                    pos.x += p.moveDelta.x * ratio;
                    pos.y += p.moveDelta.y * ratio;
                    m_button.position = pos;
                }
            };
            m_button.eventMouseUp += delegate(UIComponent c, UIMouseEventParameter p)
            {
                if (m_dragging)
                {
                    m_dragging = false;
                    ClampToScreen();
                    Settings.Data.ButtonX = m_button.absolutePosition.x;
                    Settings.Data.ButtonY = m_button.absolutePosition.y;
                    Settings.Save();
                }
            };

            if (Settings.Data.ButtonX >= 0f && Settings.Data.ButtonY >= 0f)
            {
                m_button.absolutePosition = new Vector3(Settings.Data.ButtonX, Settings.Data.ButtonY);
                ClampToScreen();
            }
            else
            {
                ResetPosition();
            }
        }

        public void SetActive(bool active)
        {
            if (m_button == null || m_active == active)
            {
                return;
            }
            m_active = active;
            ApplySprites();
        }

        public void ResetPosition()
        {
            if (m_button == null)
            {
                return;
            }
            UIView view = UIView.GetAView();
            // Place cleanly near the bottom-left toolbar area
            m_button.absolutePosition = new Vector3(134f, view.GetScreenResolution().y - 122f);
            ClampToScreen();
        }

        public void Destroy()
        {
            if (m_button != null)
            {
                UnityEngine.Object.Destroy(m_button.gameObject);
                m_button = null;
            }
        }

        private void ApplySprites()
        {
            if (m_button == null)
            {
                return;
            }
            m_button.normalBgSprite = m_active ? IconAtlas.Active : IconAtlas.Normal;
            m_button.hoveredBgSprite = m_active ? IconAtlas.Active : IconAtlas.Hovered;
            m_button.pressedBgSprite = IconAtlas.Pressed;
            m_button.focusedBgSprite = m_button.normalBgSprite;
        }

        private void ClampToScreen()
        {
            Vector2 res = UIView.GetAView().GetScreenResolution();
            Vector3 p = m_button.absolutePosition;
            p.x = Mathf.Clamp(p.x, 4f, Mathf.Max(4f, res.x - m_button.width - 4f));
            p.y = Mathf.Clamp(p.y, 4f, Mathf.Max(4f, res.y - m_button.height - 4f));
            m_button.absolutePosition = p;
        }
    }
}
