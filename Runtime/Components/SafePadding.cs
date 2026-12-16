using System;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR && UNITY_2021_2_OR_NEWER
using Screen = UnityEngine.Device.Screen;
#endif

// Adapted from https://github.com/5argon/NotchSolution
namespace MacacaGames.ViewSystem
{
    /// <summary>
    /// Stretches a page to its parent and insets the selected edges in canvas units.
    /// Use an axis-aligned parent under a full-window canvas. Keep full-bleed art outside.
    /// </summary>
    [DisallowMultipleComponent]
    [ExecuteInEditMode]
    [RequireComponent(typeof(RectTransform))]
    public class SafePadding : UnityEngine.EventSystems.UIBehaviour, ILayoutSelfController
    {
        [SerializeField] SupportedOrientations orientationType = SupportedOrientations.Single;
        [SerializeField] PerEdgeValues portraitOrDefaultPaddings = new PerEdgeValues();
        [SerializeField] PerEdgeValues landscapePaddings = new PerEdgeValues();
        [Tooltip("Swap left with right and top with bottom after applying edge settings.")]
        [SerializeField] bool flipPadding;

        DrivenRectTransformTracker tracker;
        RectTransform target;
        Rect lastArea;
        Vector2Int lastSize;
        bool dirty = true;
        bool applying;

        public void SetPaddingValue(PerEdgeValues _edgeValues)
        {
            portraitOrDefaultPaddings = _edgeValues;
            Refresh();
        }

        public void SetPaddingValue(PerEdgeValues edges, bool flip)
        {
            flipPadding = flip;
            SetPaddingValue(edges);
        }

        // The safe area is expressed in application window pixels, including in Split View.
        internal static Vector2Int WindowSize => new Vector2Int(Screen.width, Screen.height);

        protected virtual void ReadWindow(out Vector2Int size, out Rect area)
        {
            size = WindowSize;
            area = Screen.safeArea;
        }

        static bool TryNormalize(Vector2Int size, Rect area, out Rect normalized)
        {
            normalized = new Rect(0, 0, 1, 1);
            if (size.x <= 0 || size.y <= 0 || !(area.width > 0 && area.height > 0) ||
                float.IsInfinity(area.width) || float.IsInfinity(area.height))
                return false;

            float left = Mathf.Clamp01(area.xMin / size.x);
            float right = Mathf.Clamp01(area.xMax / size.x);
            float bottom = Mathf.Clamp01(area.yMin / size.y);
            float top = Mathf.Clamp01(area.yMax / size.y);
            if (!(left < right && bottom < top)) return false;
            normalized = Rect.MinMaxRect(left, bottom, right, top);
            return true;
        }

        protected Rect SafeAreaRelative
        {
            get
            {
                ReadWindow(out var size, out var area);
                TryNormalize(size, area, out var normalized);
                return normalized;
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            target = GetComponent<RectTransform>();
            tracker.Add(this, target, DrivenTransformProperties.Anchors |
                DrivenTransformProperties.SizeDelta | DrivenTransformProperties.AnchoredPosition);
            Refresh();
        }

        protected override void OnDisable()
        {
            tracker.Clear();
            base.OnDisable();
        }

        protected override void OnRectTransformDimensionsChange() => Refresh();
        protected override void OnTransformParentChanged() => Refresh();
        protected override void OnCanvasHierarchyChanged() => Refresh();
        void ILayoutController.SetLayoutHorizontal() => Refresh();
        void ILayoutController.SetLayoutVertical() => Refresh();

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            dirty = true;
        }
#endif

        void Refresh()
        {
            if (applying) return;
            dirty = true;
            if (target != null && isActiveAndEnabled) ApplyWindow();
        }

        // Insets can move without a resize (e.g. a 180 degree rotation).
        protected void Update() => ApplyWindow();

        void ApplyWindow()
        {
            if (applying || target == null) return;
            ReadWindow(out var size, out var area);
            if (!dirty && size == lastSize && area == lastArea) return;
            dirty = true;
            if (!TryNormalize(size, area, out var safe)) return;
            var parent = target.parent as RectTransform;
            if (parent == null || parent.rect.width <= 0 || parent.rect.height <= 0) return;

            var edges = orientationType == SupportedOrientations.Dual && size.x > size.y
                ? landscapePaddings : portraitOrDefaultPaddings;
            var min = Vector2.zero;
            var max = Vector2.zero;
#if (!UNITY_WEBGL && !UNITY_STANDALONE) || UNITY_EDITOR
            if (edges != null)
            {
                // Project into the immediate parent so an already inset root is not padded twice.
                var canvas = GetComponentInParent<Canvas>();
                if (canvas == null) return;
                var root = (RectTransform)canvas.rootCanvas.transform;
                var bounds = root.rect;
                if (bounds.width <= 0 || bounds.height <= 0) return;
                Vector2 lo = Rect.NormalizedToPoint(bounds, safe.min);
                Vector2 hi = Rect.NormalizedToPoint(bounds, safe.max);
                if (root != parent)
                {
                    lo = parent.InverseTransformPoint(root.TransformPoint(lo));
                    hi = parent.InverseTransformPoint(root.TransformPoint(hi));
                }

                Rect rect = parent.rect;
                if (edges.left == EdgeEvaluationMode.On)
                    min.x = Mathf.Clamp(lo.x - rect.xMin, 0, rect.width) * edges.influenceLeft;
                if (edges.bottom == EdgeEvaluationMode.On)
                    min.y = Mathf.Clamp(lo.y - rect.yMin, 0, rect.height) * edges.influenceBottom;
                if (edges.right == EdgeEvaluationMode.On)
                    max.x = Mathf.Clamp(rect.xMax - hi.x, 0, rect.width) * edges.influenceRight;
                if (edges.top == EdgeEvaluationMode.On)
                    max.y = Mathf.Clamp(rect.yMax - hi.y, 0, rect.height) * edges.influenceTop;
                min *= edges.influence;
                max *= edges.influence;
                if (flipPadding) (min, max) = (max, min);
            }
#endif
            applying = true;
            try
            {
                if (target.anchorMin != Vector2.zero) target.anchorMin = Vector2.zero;
                if (target.anchorMax != Vector2.one) target.anchorMax = Vector2.one;
                if (target.offsetMin != min) target.offsetMin = min;
                if (target.offsetMax != -max) target.offsetMax = -max;
                lastSize = size;
                lastArea = area;
                dirty = false;
            }
            finally { applying = false; }
        }

        public enum EdgeEvaluationMode
        {
            /// <summary>
            /// Do not use a value reported from that edge.
            /// </summary>
            Off,

            /// <summary>
            /// Use a value reported from that edge.
            /// </summary>
            On,
        }

        [Serializable]
        public class PerEdgeValues
        {
            public EdgeEvaluationMode left = EdgeEvaluationMode.Off;
            public EdgeEvaluationMode bottom = EdgeEvaluationMode.Off;
            public EdgeEvaluationMode top = EdgeEvaluationMode.Off;
            public EdgeEvaluationMode right = EdgeEvaluationMode.Off;
            public float influence = 1;
            public float influenceLeft = 1;
            public float influenceBottom = 1;
            public float influenceTop = 1;
            public float influenceRight = 1;
        }

        internal enum SupportedOrientations
        {
            /// <summary>
            /// The game is fixed on only portrait or landscape. Device rotation maybe possible to rotate 180 degree to the opposite side.
            /// </summary>
            Single,

            /// <summary>
            /// It is possible to rotate the screen between portrait and landscape. (90 degree rotation is possible)
            /// </summary>
            Dual,
        }
    }
}
