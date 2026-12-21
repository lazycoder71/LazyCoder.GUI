using LazyCoder.Core;
using LazyCoder.Inspector;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LazyCoder.Gui
{
    /// <summary>
    /// Turns a <see cref="GuiObject3D"/> target around its vertical axis: by dragging (with inertia)
    /// and, optionally, a slow spin while nobody touches it. Needs a raycast target on this object,
    /// which the RawImage is by default. Runs on unscaled time so it works in a paused game.
    /// </summary>
    [RequireComponent(typeof(GuiObject3D))]
    public class GuiObject3DRotate : MonoBase, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [Title("Drag")]
        [SerializeField] private bool _isDragEnabled = true;

        [Tooltip("Degrees turned by a drag across the whole screen width")]
        [SerializeField] private float _degreesPerScreenWidth = 360f;

        [Tooltip("How fast the spin left by a flick slows down; 0 stops it at once")]
        [Min(0f)]
        [SerializeField] private float _inertiaDamping = 6f;

        [Title("Idle Spin")]
        [Tooltip("Degrees per second while idle; 0 disables it")]
        [SerializeField] private float _idleSpeed = 0f;

        [Tooltip("Seconds after a drag before the idle spin resumes")]
        [Min(0f)]
        [SerializeField] private float _idleDelay = 2f;

        private const float MinInertiaSpeed = 1f;

        private GuiObject3D _object3D;

        private bool _isDragging;
        private float _velocity;
        private float _lastDragTime = float.NegativeInfinity;

        public bool IsDragEnabled
        {
            get => _isDragEnabled;
            set => _isDragEnabled = value;
        }

        public float IdleSpeed
        {
            get => _idleSpeed;
            set => _idleSpeed = value;
        }

        #region MonoBehaviour

        private void Awake()
        {
            _object3D = GetComponent<GuiObject3D>();
        }

        protected override void OnDisable()
        {
            base.OnDisable();

            _isDragging = false;
            _velocity = 0f;
        }

        protected override void Tick()
        {
            base.Tick();

            if (_isDragging)
                return;

            float deltaTime = Time.unscaledDeltaTime;

            if (_velocity != 0f)
            {
                Turn(_velocity * deltaTime);

                _velocity *= Mathf.Exp(-_inertiaDamping * deltaTime);

                if (_inertiaDamping <= 0f || Mathf.Abs(_velocity) < MinInertiaSpeed)
                    _velocity = 0f;
            }
            else if (_idleSpeed != 0f && Time.unscaledTime - _lastDragTime >= _idleDelay)
            {
                Turn(_idleSpeed * deltaTime);
            }
        }

        #endregion

        #region Functions -> Private

        private void Turn(float degrees)
        {
            Vector3 rotation = _object3D.Rotation;
            rotation.y = Mathf.Repeat(rotation.y + degrees, 360f);
            _object3D.Rotation = rotation;
        }

        #endregion

        #region IDrag interfaces implement

        void IBeginDragHandler.OnBeginDrag(PointerEventData eventData)
        {
            if (!_isDragEnabled)
                return;

            _isDragging = true;
            _velocity = 0f;
        }

        void IDragHandler.OnDrag(PointerEventData eventData)
        {
            if (!_isDragging)
                return;

            // The camera faces the target's front, so the front follows the finger with a negative yaw
            float degrees = -eventData.delta.x / Mathf.Max(1, Screen.width) * _degreesPerScreenWidth;
            Turn(degrees);

            float deltaTime = Time.unscaledDeltaTime;

            if (deltaTime > 0f)
                _velocity = Mathf.Lerp(_velocity, degrees / deltaTime, 0.5f);

            _lastDragTime = Time.unscaledTime;
        }

        void IEndDragHandler.OnEndDrag(PointerEventData eventData)
        {
            if (!_isDragging)
                return;

            _isDragging = false;
            _lastDragTime = Time.unscaledTime;

            if (_inertiaDamping <= 0f)
                _velocity = 0f;
        }

        #endregion
    }
}
