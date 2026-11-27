using System;
using System.Collections;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;
#if LAZYCODER_GUI_URP
using UnityEngine.Rendering.Universal;
#endif

namespace LazyCoder.Gui
{
    // Blurs the screen once when the page opens and keeps that still image as the background.
    // Modal pages cover a game that barely changes behind them, so a per-frame back buffer copy
    // (what renderer-feature blurs do) would only cost bandwidth on tile-based mobile GPUs.
    [Serializable]
    public class GuiNavPageBackgroundBlur
    {
        public const string ShaderName = "Hidden/LazyCoder/UI/BlurDualKawase";

        private const int PassDown = 0;
        private const int PassUp = 1;
        private const int MaxIterations = 6;

        [Required]
        [SerializeField] private Shader _shader;

        [Tooltip("Downsample passes. The result always ends at a quarter of the screen resolution; more passes = wider blur")]
        [Range(2, MaxIterations)]
        [SerializeField] private int _iterations = 4;

        [Range(0.5f, 4f)]
        [SerializeField] private float _offset = 1.5f;

        [Tooltip("While the page is fully open, the main camera draws nothing: the blurred image hides it anyway")]
        [SerializeField] private bool _muteMainCamera = true;

        private static readonly int s_offsetId = Shader.PropertyToID("_Offset");
        private static readonly RenderTexture[] s_chain = new RenderTexture[MaxIterations];

        private static Material s_material;

        // Stacked blur pages share one muted camera
        private static int s_muteCount;
        private static Camera s_mutedCamera;
        private static int s_mutedCullingMask;
#if LAZYCODER_GUI_URP
        private static bool s_mutedPostProcessing;
#endif

        [NonSerialized] private MonoBehaviour _host;
        [NonSerialized] private RawImage _image;
        [NonSerialized] private CanvasGroup _pageCanvasGroup;
        [NonSerialized] private RenderTexture _result;
        [NonSerialized] private Coroutine _captureRoutine;
        [NonSerialized] private bool _isOpened;
        [NonSerialized] private bool _isMuting;

        #region Functions -> Private

        private IEnumerator CaptureRoutine()
        {
            // Hide the page for one frame so the capture holds only what is behind it
            float pageAlpha = _pageCanvasGroup.alpha;
            _pageCanvasGroup.alpha = 0f;

            yield return new WaitForEndOfFrame();

            RenderTexture screen = RenderTexture.GetTemporary(Screen.width, Screen.height, 0, RenderTextureFormat.Default);
            ScreenCapture.CaptureScreenshotIntoRenderTexture(screen);

            _pageCanvasGroup.alpha = pageAlpha;
            _captureRoutine = null;

            _result = Blur(screen);
            RenderTexture.ReleaseTemporary(screen);

            _image.texture = _result;

            // The back buffer comes back upside down where UVs start at the top (D3D, Metal, Vulkan)
            _image.uvRect = SystemInfo.graphicsUVStartsAtTop ? new Rect(0f, 1f, 1f, -1f) : new Rect(0f, 0f, 1f, 1f);

            // An open animation of 0s already reached Opened before the capture finished
            if (_isOpened)
                Mute();
        }

        private RenderTexture Blur(RenderTexture source)
        {
            if (s_material == null)
                s_material = new Material(GetShader()) { hideFlags = HideFlags.HideAndDontSave };

            s_material.SetFloat(s_offsetId, _offset);

            int width = source.width;
            int height = source.height;
            RenderTexture current = source;

            for (int i = 0; i < _iterations; i++)
            {
                width = Mathf.Max(1, width / 2);
                height = Mathf.Max(1, height / 2);

                RenderTexture next = RenderTexture.GetTemporary(width, height, 0, source.format);
                next.filterMode = FilterMode.Bilinear;
                next.wrapMode = TextureWrapMode.Clamp;

                Graphics.Blit(current, next, s_material, PassDown);

                s_chain[i] = next;
                current = next;
            }

            // Climb back up to the quarter-resolution level, reusing the chain as targets
            for (int i = _iterations - 2; i >= 1; i--)
            {
                Graphics.Blit(current, s_chain[i], s_material, PassUp);
                current = s_chain[i];
            }

            RenderTexture result = s_chain[1];

            for (int i = 0; i < _iterations; i++)
            {
                if (i != 1)
                    RenderTexture.ReleaseTemporary(s_chain[i]);

                s_chain[i] = null;
            }

            return result;
        }

        private Shader GetShader()
        {
            return _shader != null ? _shader : Shader.Find(ShaderName);
        }

        private void StopCapture()
        {
            if (_captureRoutine == null)
                return;

            if (_host != null)
                _host.StopCoroutine(_captureRoutine);

            _captureRoutine = null;

            // The page was hidden for the capture frame
            if (_pageCanvasGroup != null)
                _pageCanvasGroup.alpha = 1f;
        }

        private void ReleaseResult()
        {
            if (_result == null)
                return;

            if (_image != null)
                _image.texture = null;

            RenderTexture.ReleaseTemporary(_result);
            _result = null;
        }

        // Muting keeps the camera enabled: gameplay code often caches Camera.main lazily and would get null
        private void Mute()
        {
            if (!_muteMainCamera || _isMuting || _result == null)
                return;

            _isMuting = true;

            if (s_muteCount++ > 0)
                return;

            s_mutedCamera = Camera.main;

            if (s_mutedCamera == null)
                return;

            s_mutedCullingMask = s_mutedCamera.cullingMask;
            s_mutedCamera.cullingMask = 0;

#if LAZYCODER_GUI_URP
            if (s_mutedCamera.TryGetComponent(out UniversalAdditionalCameraData cameraData))
            {
                s_mutedPostProcessing = cameraData.renderPostProcessing;
                cameraData.renderPostProcessing = false;
            }
#endif
        }

        private void Unmute()
        {
            if (!_isMuting)
                return;

            _isMuting = false;

            if (--s_muteCount > 0 || s_mutedCamera == null)
                return;

            s_mutedCamera.cullingMask = s_mutedCullingMask;

#if LAZYCODER_GUI_URP
            if (s_mutedCamera.TryGetComponent(out UniversalAdditionalCameraData cameraData))
                cameraData.renderPostProcessing = s_mutedPostProcessing;
#endif

            s_mutedCamera = null;
        }

        #endregion

        #region Functions -> Public

        public bool IsSupported()
        {
            Shader shader = GetShader();

            return shader != null && shader.isSupported;
        }

        public void OnStateChanged(MonoBehaviour host, RawImage image, CanvasGroup pageCanvasGroup, GuiNavPage.State state)
        {
            _host = host;
            _image = image;
            _pageCanvasGroup = pageCanvasGroup;

            switch (state)
            {
                case GuiNavPage.State.Opening:
                    _isOpened = false;

                    StopCapture();
                    ReleaseResult();

                    _captureRoutine = host.StartCoroutine(CaptureRoutine());
                    break;

                case GuiNavPage.State.Opened:
                    _isOpened = true;
                    Mute();
                    break;

                case GuiNavPage.State.Closing:
                    // The background fades out over the live game
                    _isOpened = false;
                    Unmute();
                    break;

                case GuiNavPage.State.Closed:
                    StopCapture();
                    ReleaseResult();
                    break;
            }
        }

        public void Release()
        {
            _isOpened = false;

            StopCapture();
            Unmute();
            ReleaseResult();
        }

#if UNITY_EDITOR
        public void Editor_AssignShader()
        {
            if (_shader == null)
                _shader = Shader.Find(ShaderName);
        }
#endif

        #endregion
    }
}
