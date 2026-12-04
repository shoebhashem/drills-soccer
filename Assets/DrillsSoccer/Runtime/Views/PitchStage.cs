using System;
using DrillsSoccer.Core;
using DrillsSoccer.Core.Drills;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DrillsSoccer.Runtime.Views
{
    /// <summary>A drill area on screen: rounded grass, the pitch picture, and a drawing layer in metres,
    /// with zoom (pinch, wheel, buttons) and pan. Area metre (0,0) is the area's bottom-left corner.</summary>
    public class PitchStage
    {
        public const float MaxZoom = 4f;

        public RectTransform Box { get; }
        public RectTransform Viewport { get; }
        public RectTransform Origin { get; }
        public DrillCanvas Canvas { get; }
        public float Zoom { get; private set; } = 1f;
        public float PointsPerMetre { get; private set; } = 1f;
        public DrillArea Area { get; private set; }
        /// <summary>Called after zoom or pan changes.</summary>
        public event Action ZoomChanged;

        readonly RectTransform _content;
        readonly RawImage _pitch;
        readonly float _margin;
        Vector2 _pan;
        string _builtKey;

        public PitchStage(RectTransform parent, string name, float margin = DrillArea.Margin)
        {
            _margin = margin;
            Box = UiKit.Node(parent, name);
            Image vp = UiKit.Box(Box, "Viewport", AreaTexture.Grass, 22f);
            vp.raycastTarget = true;
            Viewport = vp.rectTransform;
            Viewport.anchorMin = Viewport.anchorMax = new Vector2(0.5f, 0.5f);
            Viewport.pivot = new Vector2(0.5f, 0.5f);
            vp.gameObject.AddComponent<Mask>().showMaskGraphic = true;

            _content = UiKit.Node(Viewport, "Content");
            _content.anchorMin = _content.anchorMax = new Vector2(0.5f, 0.5f);
            _content.pivot = new Vector2(0.5f, 0.5f);
            RectTransform pitchRt = UiKit.Fill(UiKit.Node(_content, "Pitch"));
            _pitch = pitchRt.gameObject.AddComponent<RawImage>();
            _pitch.raycastTarget = false;

            Origin = UiKit.Node(_content, "Origin");
            Origin.anchorMin = Origin.anchorMax = new Vector2(0.5f, 0.5f);
            Origin.pivot = new Vector2(0f, 0f);
            Origin.sizeDelta = Vector2.zero;
            RectTransform shapes = UiKit.Node(Origin, "Shapes");
            shapes.anchorMin = shapes.anchorMax = Vector2.zero;
            shapes.pivot = Vector2.zero;
            shapes.sizeDelta = Vector2.zero;
            VectorGraphic g = shapes.gameObject.AddComponent<VectorGraphic>();
            RectTransform labels = UiKit.Node(Origin, "Labels");
            labels.anchorMin = labels.anchorMax = Vector2.zero;
            labels.pivot = Vector2.zero;
            labels.sizeDelta = Vector2.zero;
            Canvas = new DrillCanvas(g, labels, 1f);
        }

        /// <summary>Makes the next <see cref="Show"/> reset the zoom.</summary>
        public void ForgetArea() => _builtKey = null;

        /// <summary>Sets the area and fits it into <paramref name="size"/> points. Keeps the zoom unless the area changed.</summary>
        public void Show(DrillArea area, Vector2 size, int maxPixels = 1400)
        {
            Area = area;
            float w = area.W + 2f * _margin, l = area.L + 2f * _margin;
            PointsPerMetre = Mathf.Max(0.01f, Mathf.Min(size.x / w, size.y / l));
            Viewport.sizeDelta = new Vector2(Mathf.Floor(w * PointsPerMetre), Mathf.Floor(l * PointsPerMetre));
            Viewport.anchoredPosition = Vector2.zero;
            _content.sizeDelta = new Vector2(w, l);
            Origin.anchoredPosition = new Vector2(-area.W / 2f, -area.L / 2f);
            Canvas.R = area.R;
            string key = area.kind + area.W + "x" + area.L + "@" + area.off + "," + area.xo;
            if (key != _builtKey)
            {
                _builtKey = key;
                _pitch.texture = _margin == DrillArea.Margin ? AreaTexture.Get(area, maxPixels) : AreaTexture.Get(area, maxPixels, _margin);
                Zoom = 1f;
                _pan = Vector2.zero;
            }
            Apply();
        }

        public Vector2 ScreenToMetres(Vector2 screen)
        {
            Vector2 lp;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Origin, screen, null, out lp);
            return lp;
        }

        public Vec2 ScreenToVec(Vector2 screen)
        {
            Vector2 m = ScreenToMetres(screen);
            return new Vec2(m.x, m.y);
        }

        public Vector2 MetresToScreen(Vec2 p) => RectTransformUtility.WorldToScreenPoint(null, Origin.TransformPoint(new Vector3(p.x, p.y, 0f)));

        public bool Contains(Vector2 screen) => RectTransformUtility.RectangleContainsScreenPoint(Viewport, screen, null);

        public void SetZoom(float z)
        {
            Zoom = Mathf.Clamp(z, 1f, MaxZoom);
            Apply();
        }

        public void Fit()
        {
            Zoom = 1f;
            _pan = Vector2.zero;
            Apply();
        }

        /// <summary>Zooms keeping the point under <paramref name="screen"/> still.</summary>
        public void ZoomAround(Vector2 screen, float zoom)
        {
            zoom = Mathf.Clamp(zoom, 1f, MaxZoom);
            Vector2 lp;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Viewport, screen, null, out lp);
            // Point on the content under the finger, before and after: keep it at lp.
            Vector2 onContent = (lp - _pan) / Zoom;
            Zoom = zoom;
            _pan = lp - onContent * Zoom;
            Apply();
        }

        public void ZoomCentre(float factor)
        {
            Vector2 c = RectTransformUtility.WorldToScreenPoint(null, Viewport.position);
            ZoomAround(c, Zoom * factor);
        }

        /// <summary>Pans by a screen delta (pixels).</summary>
        public void Pan(Vector2 screenDelta)
        {
            if (Zoom <= 1.001f) return;
            _pan += screenDelta / Mathf.Max(0.01f, AppUI.Scale);
            Apply();
        }

        /// <summary>A second drawing layer above the first, with its own opacity (for blinking suggestions).</summary>
        public class Overlay
        {
            public DrillCanvas Canvas;
            public CanvasGroup Group;
        }

        public Overlay AddOverlay(string name)
        {
            RectTransform layer = UiKit.Node(Origin, name);
            layer.anchorMin = layer.anchorMax = Vector2.zero;
            layer.pivot = Vector2.zero;
            layer.sizeDelta = Vector2.zero;
            CanvasGroup group = layer.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            RectTransform shapes = UiKit.Node(layer, "Shapes");
            shapes.anchorMin = shapes.anchorMax = Vector2.zero;
            shapes.pivot = Vector2.zero;
            shapes.sizeDelta = Vector2.zero;
            VectorGraphic g = shapes.gameObject.AddComponent<VectorGraphic>();
            RectTransform labels = UiKit.Node(layer, "Labels");
            labels.anchorMin = labels.anchorMax = Vector2.zero;
            labels.pivot = Vector2.zero;
            labels.sizeDelta = Vector2.zero;
            return new Overlay { Canvas = new DrillCanvas(g, labels, Canvas.R), Group = group };
        }

        /// <summary>A ring that grows and fades over and over, to draw the eye (the ball, a line's handle).</summary>
        public Image AddPulse(string name)
        {
            Image ring = UiKit.Box(Origin, name, Color.white);
            ring.sprite = UiKit.RingSprite;
            ring.rectTransform.anchorMin = ring.rectTransform.anchorMax = Vector2.zero;
            ring.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            ring.gameObject.SetActive(false);
            return ring;
        }

        /// <summary>Shows a pulse at <paramref name="at"/> (metres) with radius and line width, or hides it when null.</summary>
        public void PlacePulse(Image ring, Vector2? at, float radius, float width)
        {
            ring.gameObject.SetActive(at.HasValue);
            if (!at.HasValue) return;
            ring.transform.SetAsLastSibling();
            ring.rectTransform.anchoredPosition = at.Value;
            ring.rectTransform.sizeDelta = new Vector2(radius * 2f, radius * 2f);
        }

        public static void AnimatePulse(Image ring, float time)
        {
            if (!ring.gameObject.activeSelf) return;
            float k = (time % 1.2f) / 1.2f;
            ring.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1.6f, k);
            ring.color = new Color(DrillCanvas.GhostColor.r, DrillCanvas.GhostColor.g, DrillCanvas.GhostColor.b, 0.9f * (1f - k));
        }

        void Apply()
        {
            Vector2 view = Viewport.sizeDelta;
            float mx = Mathf.Max(0f, (view.x * Zoom - view.x) / 2f), my = Mathf.Max(0f, (view.y * Zoom - view.y) / 2f);
            _pan = new Vector2(Mathf.Clamp(_pan.x, -mx, mx), Mathf.Clamp(_pan.y, -my, my));
            if (Zoom <= 1.001f) _pan = Vector2.zero;
            float s = PointsPerMetre * Zoom;
            _content.localScale = new Vector3(s, s, 1f);
            _content.anchoredPosition = _pan;
            if (ZoomChanged != null) ZoomChanged();
        }
    }

    /// <summary>Sends a stage's pointer events to a handler, with no drag threshold (the handler decides).</summary>
    public class StageInput : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler, IScrollHandler
    {
        public Action<PointerEventData> down, move, up;
        public Action<PointerEventData> scroll;

        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
        public void OnPointerDown(PointerEventData e) { if (down != null) down(e); }
        public void OnDrag(PointerEventData e) { if (move != null) move(e); }
        public void OnPointerUp(PointerEventData e) { if (up != null) up(e); }
        public void OnScroll(PointerEventData e) { if (scroll != null) scroll(e); }
    }
}
