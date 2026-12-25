using LazyCoder.Inspector;
using UnityEngine;
using UnityEngine.UI;

namespace LazyCoder.Gui
{
    /// <summary>
    /// Fills its rect with a blurred copy of a picture, cropped rather than stretched. Blurred once into a small texture
    /// when shown, so a picture needs no second, blurred asset; the texture goes away when the object is disabled.
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    public class GuiImageBlur : MonoBehaviour
    {
        private const int PassDown = 0;
        private const int PassUp = 1;

        private static readonly int OffsetId = Shader.PropertyToID("_Offset");

        [Title("Reference")]
        [Tooltip("This package's BlurDualKawase. Referenced here so builds keep it.")]
        [SerializeField, Required] private Shader _shader;

        [Title("Config")]
        [Tooltip("Times the picture is halved, more = wider blur.")]
        [SerializeField, Range(2, 6)] private int _iterations = 4;

        [SerializeField, Range(0.5f, 4f)] private float _offset = 1.5f;

        private RawImage _image;
        private RenderTexture _result;

        private RawImage Image => _image != null ? _image : _image = GetComponent<RawImage>();

        #region MonoBehaviour

        private void OnDisable()
        {
            Release();
        }

        // The canvas may get its size only after the picture is shown
        private void OnRectTransformDimensionsChange()
        {
            Crop();
        }

        #endregion

        #region Functions -> Private

        private RenderTexture Blur(Texture source)
        {
            var material = new Material(_shader) { hideFlags = HideFlags.HideAndDontSave };
            material.SetFloat(OffsetId, _offset);

            var chain = new RenderTexture[_iterations];
            Texture current = source;

            for (int i = 0; i < _iterations; i++)
            {
                chain[i] = RenderTexture.GetTemporary(Mathf.Max(1, current.width / 2), Mathf.Max(1, current.height / 2));
                chain[i].filterMode = FilterMode.Bilinear;
                chain[i].wrapMode = TextureWrapMode.Clamp;

                Graphics.Blit(current, chain[i], material, PassDown);
                current = chain[i];
            }

            // Back up to half size, reusing the chain; each level is done with once the one above is drawn
            for (int i = _iterations - 1; i > 0; i--)
            {
                Graphics.Blit(chain[i], chain[i - 1], material, PassUp);
                RenderTexture.ReleaseTemporary(chain[i]);
            }

            Destroy(material);

            return chain[0];
        }

        private void Crop()
        {
            Texture texture = Image.texture;
            Vector2 size = Image.rectTransform.rect.size;

            if (texture == null || size.x <= 0f || size.y <= 0f)
                return;

            float ratio = size.x / size.y * texture.height / texture.width;
            var uvSize = new Vector2(Mathf.Min(1f, ratio), Mathf.Min(1f, 1f / ratio));

            Image.uvRect = new Rect((Vector2.one - uvSize) * 0.5f, uvSize);
        }

        private void Release()
        {
            if (_result == null)
                return;

            Image.texture = null;

            RenderTexture.ReleaseTemporary(_result);
            _result = null;
        }

        #endregion

        #region Functions -> Public

        /// <param name="source">The whole texture is shown, so not one that is packed in an atlas.</param>
        public void Show(Texture source)
        {
            Release();

            if (_shader != null && _shader.isSupported)
                _result = Blur(source);

            Image.texture = _result != null ? _result : source;

            Crop();
        }

        #endregion
    }
}
