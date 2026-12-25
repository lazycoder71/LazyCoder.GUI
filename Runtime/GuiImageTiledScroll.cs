using LazyCoder.Core;
using LazyCoder.Inspector;
using UnityEngine;
using UnityEngine.UI;

namespace LazyCoder.Gui
{
    /// <summary>
    /// Scrolls a <see cref="Image.Type.Tiled"/> image forever. The rect is made one tile larger than laid out and slid
    /// within that tile, so its size never changes and the mesh is not rebuilt while it moves.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class GuiImageTiledScroll : MonoBase
    {
        [Title("Config")]
        [Tooltip("Canvas units per second, positive goes right / up.")]
        [SerializeField] private Vector2 _speed = new(40f, 40f);

        private RectTransform _rectTransform;

        private Vector2 _tileSize;
        private Vector2 _origin;
        private Vector2 _offset;

        #region MonoBehaviour

        // Not in Awake: the tile size depends on the canvas' reference pixels per unit, set when its scaler is enabled
        protected override void Start()
        {
            base.Start();

            Image image = GetComponent<Image>();

            _rectTransform = image.rectTransform;
            _tileSize = image.sprite.rect.size / (image.pixelsPerUnit * image.pixelsPerUnitMultiplier);

            // Tiles are laid from the bottom left corner, the extra one goes there and the top right edge stays in place
            _origin = _rectTransform.anchoredPosition - _tileSize * (Vector2.one - _rectTransform.pivot);
            _rectTransform.sizeDelta += _tileSize;

            ApplyOffset();
        }

        protected override void Tick()
        {
            base.Tick();

            _offset += _speed * Time.deltaTime;
            _offset.x = Mathf.Repeat(_offset.x, _tileSize.x);
            _offset.y = Mathf.Repeat(_offset.y, _tileSize.y);

            ApplyOffset();
        }

        #endregion

        #region Functions -> Private

        private void ApplyOffset()
        {
            _rectTransform.anchoredPosition = _origin + _offset;
        }

        #endregion
    }
}
