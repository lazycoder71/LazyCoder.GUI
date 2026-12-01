using Cysharp.Threading.Tasks;
using Alchemy.Inspector;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace LazyCoder.Gui
{
    public class GuiNavButton : GuiButton
    {
        [Title("Page")]
        [Required]
        [SerializeField] private AssetReference _page;

        [Tooltip("Instantiate the page hidden on Start so the first click opens it without loading")]
        [SerializeField] private bool _preload = false;

        [Title("Container")]
        [SerializeField] private GuiNavPageContainer _container;

        [HideIf(nameof(HasContainer))]
        [SerializeField] private int _containerGroupIndex;

        private bool _isOpening = false;

        // Inspector condition: Alchemy's HideIf takes a member name, not an expression.
        private bool HasContainer => _container != null;

        protected virtual GuiNavContext Context => null;

        protected override void Start()
        {
            base.Start();

            // Start rather than Awake: group-index containers register in OnEnable, which may run after this Awake
            if (_preload)
                PreloadPageAsync().Forget();
        }

        public override void Button_OnClick()
        {
            base.Button_OnClick();

            PushPageAsync().Forget();
        }

        private async UniTask PreloadPageAsync()
        {
            if (_container != null)
                await GuiNav.PreloadPageAsync(_page, _container, destroyCancellationToken);
            else
                await GuiNav.PreloadPageAsync(_page, _containerGroupIndex, destroyCancellationToken);
        }

        private async UniTask PushPageAsync()
        {
            if (_isOpening)
                return;

            _isOpening = true;

            GuiNavPage page;

            if (_container != null)
                page = await GuiNav.PushPageAsync(_page, _container, Context);
            else
                page = await GuiNav.PushPageAsync(_page, _containerGroupIndex, Context);

            _isOpening = false;

            OnPagePushed(page);
        }

        protected virtual void OnPagePushed(GuiNavPage page)
        {
        }
    }
}
