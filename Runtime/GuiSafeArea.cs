using LazyCoder.Core;
using LazyCoder.Inspector;
using UnityEngine;

namespace LazyCoder.Gui
{
    /// <summary>
    /// Ensures UI panels respect the device's safe area (e.g., notches, rounded corners).
    /// Attach to a direct child of the Canvas (or of any rect covering the whole screen):
    /// anchors are computed against the screen size, and offsets are reset to zero.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class GuiSafeArea : MonoBase
    {
        [Title("Config")]
        [SerializeField] private bool _conformX = true;

        [SerializeField] private bool _conformY = true;

        [Space]
        [SerializeField] private bool _refreshOnUpdate = false;

        [Space]
        [SerializeField] private bool _logging = false;

        private RectTransform _rectTransform = null!;

        private Rect _lastSafeArea = Rect.zero;

        private Vector2Int _lastScreenSize = Vector2Int.zero;

        private ScreenOrientation _lastOrientation = ScreenOrientation.AutoRotation;

        private bool _isRetryPending;

        /// <summary>
        /// The RectTransform this component is attached to.
        /// </summary>
        public RectTransform RectTransform
        {
            get
            {
                if (!_rectTransform)
                    _rectTransform = GetComponent<RectTransform>();

                return _rectTransform;
            }
        }

        private void Awake()
        {
            // Cache RectTransform for performance
            _rectTransform = GetComponent<RectTransform>();
        }

        protected override void OnEnable()
        {
            base.OnEnable();

            Refresh();
        }

        protected override void Tick()
        {
            base.Tick();

            if (_refreshOnUpdate || _isRetryPending)
                Refresh();
        }

        // The Canvas resizes on rotation / window resize, which stretches this rect with it,
        // so this catches those changes without polling every frame
        private void OnRectTransformDimensionsChange()
        {
            if (isActiveAndEnabled)
                Refresh();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (!Application.isPlaying)
                return;

            // Changing the conform flags leaves the screen unchanged, so the cache would skip them.
            // Anchors can't be set from OnValidate itself, hence the delay
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (!this || !isActiveAndEnabled)
                    return;

                _lastSafeArea = Rect.zero;
                Refresh();
            };
        }
#endif

        /// <summary>
        /// Refreshes the safe area if screen or orientation has changed.
        /// </summary>
        private void Refresh()
        {
            Rect safeArea = Screen.safeArea;

            if (IsSafeAreaUnchanged(safeArea))
                return;

            // Cached before applying: setting the anchors calls OnRectTransformDimensionsChange,
            // which must find the state unchanged instead of re-entering
            _lastSafeArea = safeArea;
            _lastScreenSize.x = Screen.width;
            _lastScreenSize.y = Screen.height;
            _lastOrientation = Screen.orientation;

            // On the first frame of Play mode the editor can report Screen from another view
            // (e.g. 2880x72) while safeArea already matches the simulated device. The Canvas
            // does not resize when Screen catches up, so retry from Tick until they agree
            _isRetryPending = !ApplySafeArea(safeArea);

            if (_isRetryPending)
                _lastScreenSize = Vector2Int.zero;
        }

        /// <summary>
        /// Applies the safe area to the RectTransform.
        /// </summary>
        /// <param name="r">The safe area rectangle.</param>
        /// <returns>False when the safe area does not fit the screen and nothing was applied.</returns>
        private bool ApplySafeArea(Rect r)
        {
            if (Screen.width <= 0 || Screen.height <= 0)
                return false;

            if (!_conformX)
            {
                r.x = 0;
                r.width = Screen.width;
            }

            if (!_conformY)
            {
                r.y = 0;
                r.height = Screen.height;
            }

            Vector2 anchorMin = r.position;
            Vector2 anchorMax = r.position + r.size;
            anchorMin.x /= Screen.width;
            anchorMin.y /= Screen.height;
            anchorMax.x /= Screen.width;
            anchorMax.y /= Screen.height;

            if (!IsAnchorValid(anchorMin) || !IsAnchorValid(anchorMax))
            {
                if (_logging)
                {
                    LzDebug.Log<GuiSafeArea>(
                        $"Safe area of {name} (x={r.x}, y={r.y}, w={r.width}, h={r.height}) does not fit the screen w={Screen.width}, h={Screen.height}, retrying next frame");
                }

                return false;
            }

            RectTransform.anchorMin = Vector2Clamp01(anchorMin);
            RectTransform.anchorMax = Vector2Clamp01(anchorMax);
            RectTransform.offsetMin = Vector2.zero;
            RectTransform.offsetMax = Vector2.zero;

            if (_logging)
            {
                LzDebug.Log<GuiSafeArea>(
                    $"New safe area applied to {name}: x={r.x}, y={r.y}, w={r.width}, h={r.height} on full extents w={Screen.width}, h={Screen.height}");
            }

            return true;
        }

        /// <summary>
        /// Checks if the safe area and screen state are unchanged.
        /// </summary>
        private bool IsSafeAreaUnchanged(Rect safeArea)
        {
            return safeArea == _lastSafeArea
                   && Screen.width == _lastScreenSize.x
                   && Screen.height == _lastScreenSize.y
                   && Screen.orientation == _lastOrientation;
        }

        // Small slack for float rounding of a safe area touching the screen edge
        private const float AnchorTolerance = 0.001f;

        /// <summary>
        /// Validates anchor values: inside [0, 1], so the safe area actually fits the screen.
        /// </summary>
        private static bool IsAnchorValid(Vector2 anchor)
        {
            return anchor.x >= -AnchorTolerance && anchor.x <= 1f + AnchorTolerance
                   && anchor.y >= -AnchorTolerance && anchor.y <= 1f + AnchorTolerance;
        }

        private static Vector2 Vector2Clamp01(Vector2 v)
        {
            return new Vector2(Mathf.Clamp01(v.x), Mathf.Clamp01(v.y));
        }
    }
}