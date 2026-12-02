using LazyCoder.Core;
using LazyCoder.Inspector;
using UnityEngine;
using UnityEngine.UI;

namespace LazyCoder.Gui
{
    public class GuiNavPageBackground : MonoBehaviour, IGuiNavPage
    {
        public enum Type
        {
            // Plain tinted graphic (Image or RawImage)
            Color,

            // Blurred capture of the screen behind the page, tinted by a RawImage colour
            Blur,
        }

        private static readonly Color s_colorTint = new Color(0f, 0f, 0f, 0.8f);
        private static readonly Color s_blurTint = new Color(0.6f, 0.6f, 0.6f, 1f);

        [Title("Config")]
        [SerializeField] private bool _closeOnClick = false;

        [ValidateInput(nameof(Editor_IsTypeValid), "Blur needs a RawImage on this object instead of an Image.")]
        [OnValueChanged(nameof(Editor_SwapGraphic))]
        [SerializeField] private Type _type = Type.Color;

        // A transparent RawImage colour turns the blur off, so a variant can drop the backdrop
        [ShowIf(nameof(IsBlur))]
        [SerializeField] private GuiNavPageBackgroundBlur _blur = new GuiNavPageBackgroundBlur();

        private GuiNavPage _page;

        private CanvasGroup _pageCanvasGroup;

        private RawImage _rawImage;

        private bool IsBlur => _type == Type.Blur;

        #region MonoBehaviour Callbacks

        private void OnDisable()
        {
            // Kept pages are deactivated after closing, released pages destroyed
            _blur.Release();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (IsBlur)
                _blur.Editor_AssignShader();
        }
#endif

        #endregion

        #region Functions -> Private

        private void Button_OnClick()
        {
            if (!_closeOnClick)
                return;

            _page.Close();
        }

        private bool CanBlur()
        {
            return IsBlur
                   && _rawImage != null
                   && _rawImage.color.a > 0f
                   && _pageCanvasGroup != null
                   && _blur.IsSupported();
        }

        #endregion

        #region IGuiNavPage

        void IGuiNavPage.OnConstruct(GuiNavPage page, GuiNavContext context)
        {
            _page = page;
            _pageCanvasGroup = page.GetComponent<CanvasGroup>();
            _rawImage = GetComponent<RawImage>();

            // A kept page is constructed again on every push
            Button button = GetComponent<Button>();
            button.onClick.RemoveListener(Button_OnClick);
            button.onClick.AddListener(Button_OnClick);
        }

        void IGuiNavPage.OnStateChanged(GuiNavPage.State currentState)
        {
            if (CanBlur())
                _blur.OnStateChanged(this, _rawImage, _pageCanvasGroup, currentState);
        }

        #endregion

        #region Functions -> Public

        public static void Spawn(GuiNavPage page)
        {
            Spawn(page, Type.Color);
        }

        public static void Spawn(GuiNavPage page, Type type)
        {
            if (page.GetComponentInChildren<GuiNavPageBackground>() != null)
                return;

            // Spawn background object
            GameObject objBg = new GameObject("Background");

            // Setup rect transform component
            RectTransform rect = objBg.AddComponent<RectTransform>();

            rect.SetParent(page.TransformCached);
            rect.SetSiblingIndex(page.transform.GetSiblingIndex());
            rect.SetScale(1.0f);
            rect.Fill();

            // Setup graphic component, blur shows its capture through a RawImage
            Graphic graphic = type == Type.Blur ? objBg.AddComponent<RawImage>() : objBg.AddComponent<Image>();
            graphic.color = type == Type.Blur ? s_blurTint : s_colorTint;

            // Setup button component
            Button button = objBg.AddComponent<Button>();
            button.transition = Selectable.Transition.None;

            // Setup GuiNavPageBackground component
            GuiNavPageBackground background = objBg.AddComponent<GuiNavPageBackground>();
            background._type = type;

#if UNITY_EDITOR
            background._blur.Editor_AssignShader();
#endif
        }

        #endregion

        #region Editor

        // Bodies are editor-only, the methods stay because the inspector attributes name them
        // ValidateInput passes the field's value; the check reads the component instead.
        private bool Editor_IsTypeValid(Type _) => !Editor_IsGraphicMismatched();

        private bool Editor_IsGraphicMismatched()
        {
            return IsBlur && GetComponent<RawImage>() == null;
        }

        // Image and RawImage cannot share a GameObject, so switching type swaps the graphic
        private void Editor_SwapGraphic()
        {
#if UNITY_EDITOR
            bool wantsRawImage = IsBlur;
            Graphic current = GetComponent<Graphic>();

            if (current != null && current is RawImage == wantsRawImage)
                return;

            if (current != null && UnityEditor.PrefabUtility.IsPartOfPrefabInstance(current))
            {
                LzDebug.LogWarning<GuiNavPageBackground>(
                    $"{current.GetType().Name} comes from a base prefab, swap it there to use {_type}");
                return;
            }

            // Destroying a component inside the inspector callback breaks the GUI layout pass
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this == null)
                    return;

                bool isRaycastTarget = current == null || current.raycastTarget;

                if (current != null)
                    UnityEditor.Undo.DestroyObjectImmediate(current);

                Graphic graphic = wantsRawImage
                    ? UnityEditor.Undo.AddComponent<RawImage>(gameObject)
                    : UnityEditor.Undo.AddComponent<Image>(gameObject);

                graphic.color = wantsRawImage ? s_blurTint : s_colorTint;
                graphic.raycastTarget = isRaycastTarget;

                if (TryGetComponent(out Button button))
                {
                    UnityEditor.Undo.RecordObject(button, "Swap Background Graphic");
                    button.targetGraphic = graphic;
                }
            };
#endif
        }

        #endregion
    }
}
