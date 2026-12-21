using System.Collections.Generic;
using LazyCoder.Core;
using LazyCoder.Inspector;
using UnityEngine;
using UnityEngine.UI;
#if LAZYCODER_GUI_URP
using UnityEngine.Rendering.Universal;
#endif

namespace LazyCoder.Gui
{
    /// <summary>
    /// Shows a 3D model in the RawImage beside it. Each instance owns a hidden stage placed far from
    /// the world (see <see cref="GuiSos"/>) with its own camera rendering into a RenderTexture that
    /// matches this rect's pixel size. The camera renders only after a change, or every frame while
    /// <see cref="RenderContinuously"/> is set. Runtime only: nothing is spawned in edit mode.
    /// The RawImage is hidden while there is no target or nothing has been rendered yet.
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    [DisallowMultipleComponent]
    public class GuiObject3D : MonoBase
    {
        public enum Msaa
        {
            None = 1,
            X2 = 2,
            X4 = 4,
            X8 = 8,
        }

        private const int MinTextureSize = 16;

        // Slot index -> owner. Destroyed owners compare equal to null, so their slots are reused
        private static readonly List<GuiObject3D> s_slots = new List<GuiObject3D>();

        [Title("Target")]
        [Tooltip("Spawned on Start when set. Use a model-only prefab: its scripts run on the stage like anywhere else")]
        [SerializeField] private GameObject _prefab;

        [Tooltip("Euler angles of the target, around the centre of its bounds")]
        [SerializeField] private Vector3 _rotation = Vector3.zero;

        [Tooltip("Render every frame, e.g. while the target plays an animation. Otherwise it renders only after a change")]
        [SerializeField] private bool _renderContinuously;

        [Title("Camera")]
        [Range(10f, 90f)]
        [SerializeField] private float _fieldOfView = 30f;

        [Tooltip("Degrees the camera looks down at the target, which faces the camera at rotation zero")]
        [Range(-89f, 89f)]
        [SerializeField] private float _cameraPitch = 10f;

        [Tooltip("Space around the target's bounding sphere, as a fraction of its radius")]
        [Min(0f)]
        [SerializeField] private float _padding = 0.05f;

        [SerializeField] private LayerMask _cullingMask = ~0;

        [Tooltip("URP renderer index in the pipeline asset, -1 for the default one. A plain renderer skips the game's renderer features")]
        [Min(-1)]
        [SerializeField] private int _rendererIndex = -1;

        [Title("Texture")]
        [Tooltip("Texture pixels per screen pixel of this rect")]
        [Range(0.25f, 2f)]
        [SerializeField] private float _resolutionScale = 1f;

        [Min(MinTextureSize)]
        [SerializeField] private int _maxTextureSize = 1024;

        [SerializeField] private Msaa _msaa = Msaa.X4;

        private RawImage _image;
        private Canvas _canvas;

        private Transform _stage;
        private Transform _pivot;
        private Camera _camera;
        private RenderTexture _texture;
        private int _slot = -1;

        private GameObject _target;
        private float _targetRadius = 0.5f;

        private bool _isDirty;
        private bool _isSizeDirty = true;

        // The camera was enabled in the last LateTick, so it rendered at the end of that frame
        private bool _isCameraOn;

        public GameObject Target => _target;

        public Camera Camera => _camera;

        public RenderTexture Texture => _texture;

        public Vector3 Rotation
        {
            get => _rotation;
            set
            {
                _rotation = value;

                if (_pivot)
                    _pivot.localRotation = Quaternion.Euler(_rotation);

                MarkDirty();
            }
        }

        public bool RenderContinuously
        {
            get => _renderContinuously;
            set
            {
                _renderContinuously = value;
                MarkDirty();
            }
        }

        #region MonoBehaviour

        private void Awake()
        {
            _image = GetComponent<RawImage>();
            _image.enabled = false;
        }

        protected override void Start()
        {
            base.Start();

            if (_prefab && !_target)
                SetTarget(_prefab);
        }

        protected override void OnEnable()
        {
            base.OnEnable();

            if (_stage)
                _stage.gameObject.SetActive(true);

            _isSizeDirty = true;
            MarkDirty();
        }

        protected override void OnDisable()
        {
            base.OnDisable();

            SetCamera(false);

            if (_stage)
                _stage.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            ReleaseTexture();

            if (_stage)
                Destroy(_stage.gameObject);

            if (_slot >= 0 && _slot < s_slots.Count && s_slots[_slot] == this)
                s_slots[_slot] = null;
        }

        private void OnRectTransformDimensionsChange()
        {
            _isSizeDirty = true;
        }

        private void OnTransformParentChanged()
        {
            _canvas = null;
            _isSizeDirty = true;
        }

        private void OnCanvasHierarchyChanged()
        {
            _canvas = null;
            _isSizeDirty = true;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (!Application.isPlaying || !_pivot)
                return;

            _pivot.localRotation = Quaternion.Euler(_rotation);
            ApplyCameraSettings();
            _isSizeDirty = true;
            MarkDirty();
        }
#endif

        // After every Tick, so changes made this frame are rendered this frame
        protected override void LateTick()
        {
            base.LateTick();

            if (!_target)
                return;

            if (_isSizeDirty)
            {
                _isSizeDirty = false;
                UpdateTexture();
            }

            if (!_texture)
                return;

            if (_isCameraOn)
                _image.enabled = true;

            bool render = _isDirty || _renderContinuously;
            _isDirty = false;

            if (render)
                FrameTarget();

            SetCamera(render);
        }

        #endregion

        #region Functions -> Private

        private static int AcquireSlot(GuiObject3D owner)
        {
            for (int i = 0; i < s_slots.Count; i++)
            {
                if (s_slots[i] != null)
                    continue;

                s_slots[i] = owner;
                return i;
            }

            s_slots.Add(owner);
            return s_slots.Count - 1;
        }

        private void EnsureStage()
        {
            if (_stage)
                return;

            _slot = AcquireSlot(this);

            // Lives outside any scene so a UI kept across scenes keeps its stage; OnDestroy removes it
            GameObject stage = new GameObject($"GuiObject3D Stage ({name})");
            DontDestroyOnLoad(stage);

            _stage = stage.transform;
            _stage.position = GuiSos.Object3DStageOrigin + Vector3.right * (_slot * GuiSos.Object3DStageSpacing);

            _pivot = new GameObject("Pivot").transform;
            _pivot.SetParent(_stage, false);

            GameObject cameraObject = new GameObject("Camera");
            cameraObject.transform.SetParent(_stage, false);

            _camera = cameraObject.AddComponent<Camera>();
            _camera.enabled = false;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.clear;
            _camera.allowHDR = false;
            _camera.useOcclusionCulling = false;
            _camera.targetTexture = _texture;

            ApplyCameraSettings();

            stage.SetActive(isActiveAndEnabled);
        }

        private void ApplyCameraSettings()
        {
            if (!_camera)
                return;

            _camera.cullingMask = _cullingMask;
            _camera.fieldOfView = _fieldOfView;
            _camera.allowMSAA = _msaa != Msaa.None;

#if LAZYCODER_GUI_URP
            UniversalAdditionalCameraData data = _camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.antialiasing = AntialiasingMode.None;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.Off;
            data.SetRenderer(_rendererIndex);
#endif
        }

        private void UpdateTexture()
        {
            Vector2 size = ((RectTransform)TransformCached).rect.size * (GetCanvasScale() * _resolutionScale);

            if (size.x <= 0f || size.y <= 0f)
                return;

            // Shrink both sides together so the texture keeps the rect's aspect
            float fit = Mathf.Min(1f, _maxTextureSize / Mathf.Max(size.x, size.y));
            int width = Mathf.Max(MinTextureSize, Mathf.RoundToInt(size.x * fit));
            int height = Mathf.Max(MinTextureSize, Mathf.RoundToInt(size.y * fit));

            if (_texture && _texture.width == width && _texture.height == height && _texture.antiAliasing == (int)_msaa)
                return;

            ReleaseTexture();

            _texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            {
                name = $"GuiObject3D ({name})",
                antiAliasing = (int)_msaa,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                useDynamicScale = false,
            };
            _texture.Create();

            _image.texture = _texture;

            if (_camera)
            {
                _camera.targetTexture = _texture;
                _camera.ResetAspect();
            }

            // A new texture holds nothing until the camera renders into it
            HideImage();
            MarkDirty();
        }

        private void ReleaseTexture()
        {
            if (!_texture)
                return;

            if (_camera)
                _camera.targetTexture = null;

            if (_image)
                _image.texture = null;

            _texture.Release();
            Destroy(_texture);
            _texture = null;
        }

        private float GetCanvasScale()
        {
            if (!_canvas)
                _canvas = GetComponentInParent<Canvas>();

            return _canvas ? _canvas.rootCanvas.scaleFactor : 1f;
        }

        // Fits the target's bounding sphere, so any rotation stays inside the frame
        private void FrameTarget()
        {
            float verticalHalf = _fieldOfView * 0.5f * Mathf.Deg2Rad;
            float horizontalHalf = Mathf.Atan(Mathf.Tan(verticalHalf) * _camera.aspect);
            float radius = _targetRadius * (1f + _padding);
            float distance = radius / Mathf.Sin(Mathf.Min(verticalHalf, horizontalHalf));

            // Yaw 180 puts the camera in front of a target facing +Z
            Quaternion look = Quaternion.Euler(_cameraPitch, 180f, 0f);
            _camera.transform.SetPositionAndRotation(_pivot.position - look * Vector3.forward * distance, look);

            _camera.nearClipPlane = Mathf.Max(0.01f, (distance - radius) * 0.9f);
            _camera.farClipPlane = (distance + radius) * 1.1f;
        }

        private void SetCamera(bool isOn)
        {
            _isCameraOn = isOn;

            if (_camera && _camera.enabled != isOn)
                _camera.enabled = isOn;
        }

        private void HideImage()
        {
            if (_image)
                _image.enabled = false;

            SetCamera(false);
        }

        private static Bounds CalculateBounds(GameObject target, Vector3 fallbackCenter)
        {
            Renderer[] renderers = target.GetComponentsInChildren<Renderer>();
            Bounds bounds = new Bounds(fallbackCenter, Vector3.zero);
            bool hasBounds = false;

            foreach (Renderer renderer in renderers)
            {
                if (!hasBounds)
                {
                    bounds = renderer.bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }

            return bounds;
        }

        #endregion

        #region Functions -> Public

        /// <summary>
        /// Spawns <paramref name="prefab"/> on the stage in place of the current target and frames it.
        /// Returns the spawned instance (e.g. to drive its Animator), or null when nothing was spawned.
        /// </summary>
        public GameObject SetTarget(GameObject prefab)
        {
            ClearTarget();

            if (!prefab)
                return null;

            if (!Application.isPlaying)
            {
                LzDebug.Log<GuiObject3D>($"{name}: SetTarget works only in Play mode");
                return null;
            }

            EnsureStage();

            // Measured unrotated, then centred on the pivot so rotations turn around the bounds centre
            _pivot.localRotation = Quaternion.identity;
            _target = Instantiate(prefab, _pivot, false);

            Bounds bounds = CalculateBounds(_target, _pivot.position);
            _target.transform.localPosition -= _pivot.InverseTransformPoint(bounds.center);
            _targetRadius = Mathf.Max(bounds.extents.magnitude, 0.01f);

            _pivot.localRotation = Quaternion.Euler(_rotation);

            _isSizeDirty = true;
            MarkDirty();

            return _target;
        }

        /// <summary>
        /// Destroys the current target and hides the image.
        /// </summary>
        public void ClearTarget()
        {
            if (_target)
                Destroy(_target);

            _target = null;
            HideImage();
        }

        /// <summary>
        /// Renders once more at the end of this frame. Call after changing the target yourself
        /// (pose, material, child objects) while <see cref="RenderContinuously"/> is off.
        /// </summary>
        public void MarkDirty()
        {
            _isDirty = true;
        }

        #endregion
    }
}
