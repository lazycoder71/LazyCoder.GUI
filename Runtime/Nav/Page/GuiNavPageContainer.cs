using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LazyCoder.Core;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.SceneManagement;

namespace LazyCoder.Gui
{
    public class GuiNavPageContainer : MonoBase
    {
        [Title("Config")]
        [SerializeField] private int _groupIndex = 0;

        private readonly List<GuiNavPage> _pages = new();

        // Pages kept alive between pushes (preloaded or ReleaseMode.OnSceneUnload), keyed by addressable runtime key
        private readonly Dictionary<object, GuiNavPage> _keptPages = new();

        // In-flight preloads, so a push arriving mid-preload waits for it instead of instantiating a second copy
        private readonly Dictionary<object, UniTask<GuiNavPage>> _keptPageLoads = new();

        #region Functions -> Private

        private async UniTask<GuiNavPage> InstantiatePageAsync(AssetReference pageAsset, bool hideOnComplete,
            CancellationToken cancellationToken)
        {
            // Instantiate the page from the addressable asset
            var handle = pageAsset.InstantiateAsync(TransformCached, false);

            // Completed fires in the same frame the instance is created, so a preloaded page never renders or reaches Start
            if (hideOnComplete)
            {
                handle.Completed += h =>
                {
                    if (h.Status == AsyncOperationStatus.Succeeded && h.Result != null)
                        h.Result.SetActive(false);
                };
            }

            // Await the handle with cancellation on destroy
            await handle.ToUniTask(cancellationToken: cancellationToken);

            // The container may have been destroyed while loading
            if (this == null)
            {
                Addressables.ReleaseInstance(handle.Result);
                return null;
            }

            // Get the GuiNavPage component from the instantiated object
            GuiNavPage page = handle.Result.GetComponent<GuiNavPage>();

            // If the instantiated object does not have a GuiNavPage component, release it and log an error
            if (page == null)
            {
                LzDebug.LogError<GuiNavPageContainer>(
                    $"The instantiated page from [{pageAsset}] does not have a {typeof(GuiNavPage)} component!");

                Addressables.ReleaseInstance(handle.Result);
                return null;
            }

            return page;
        }

        private async UniTask<GuiNavPage> PreloadPageInternalAsync(AssetReference pageAsset, object key)
        {
            try
            {
                // Not bound to the caller's token: a cancelled preload still finishes and stays usable
                GuiNavPage page = await InstantiatePageAsync(pageAsset, true, CancellationToken.None);

                if (page != null)
                    _keptPages[key] = page;

                return page;
            }
            finally
            {
                _keptPageLoads.Remove(key);
            }
        }

        private GuiNavPage GetIdleKeptPage(object key)
        {
            if (!_keptPages.TryGetValue(key, out GuiNavPage page))
                return null;

            // Destroyed by someone else
            if (page == null)
            {
                _keptPages.Remove(key);
                return null;
            }

            // Already open: the caller gets a fresh, non-kept instance instead
            return _pages.Contains(page) ? null : page;
        }

        private bool IsKept(GuiNavPage page)
        {
            return _keptPages.ContainsValue(page);
        }

        private void PushPage(GuiNavPage page, GuiNavContext context)
        {
            // If the instantiated object does not have a GuiNavPage component, log an error
            if (page == null)
            {
                LzDebug.LogError<GuiNavPageContainer>("The provided page is null!");
                return;
            }

            // Block the current top page, if any
            if (_pages.Count > 0)
                _pages[^1].BlockAsync().Forget();

            // Construct new page
            page.Construct(this, context);

            // Add to the page stack
            _pages.Add(page);

            // Open the new page
            page.OpenAsync().Forget();
        }

        private static void ReleasePage(GuiNavPage page)
        {
            if (page == null)
                return;

            // Release the page instance
            Addressables.ReleaseInstance(page.GameObjectCached);

            if (page != null)
                Destroy(page.GameObjectCached);
        }

        #endregion

        #region Functions -> Public

        public async UniTask<GuiNavPage> PushPageAsync(AssetReference pageAsset, GuiNavContext context,
            CancellationToken cancellationToken)
        {
            object key = pageAsset.RuntimeKey;

            if (_keptPageLoads.TryGetValue(key, out UniTask<GuiNavPage> load))
                await load.AttachExternalCancellation(cancellationToken);

            GuiNavPage page = GetIdleKeptPage(key);

            if (page != null)
            {
                // Hidden pages keep their old sibling slot, newer pages may have been added above it
                page.TransformCached.SetAsLastSibling();
                page.GameObjectCached.SetActive(true);
            }
            else
            {
                page = await InstantiatePageAsync(pageAsset, false, cancellationToken);

                if (page == null)
                    return null;

                if (page.PageReleaseMode == GuiNavPage.ReleaseMode.OnSceneUnload && !_keptPages.ContainsKey(key))
                    _keptPages.Add(key, page);
            }

            PushPage(page, context);

            return page;
        }

        /// <summary>
        /// Instantiates the page hidden so the next push shows it without loading.
        /// The preloaded page is kept until a scene unloads, whatever its <see cref="GuiNavPage.ReleaseMode"/>.
        /// </summary>
        public async UniTask PreloadPageAsync(AssetReference pageAsset, CancellationToken cancellationToken = default)
        {
            object key = pageAsset.RuntimeKey;

            if (!_keptPageLoads.TryGetValue(key, out UniTask<GuiNavPage> load))
            {
                if (_keptPages.TryGetValue(key, out GuiNavPage keptPage) && keptPage != null)
                    return;

                load = PreloadPageInternalAsync(pageAsset, key).Preserve();

                // The load may have finished synchronously and already cleaned up after itself
                if (!load.Status.IsCompleted())
                    _keptPageLoads[key] = load;
            }

            await load.AttachExternalCancellation(cancellationToken);
        }

        public void ClosePage(GuiNavPage page)
        {
            if (_pages.Count > 1)
            {
                // If the page being closed is the top page, reveal the one beneath it
                if (_pages[^1] == page)
                    _pages[^2].RevealAsync().Forget();
            }

            _pages.Remove(page);

            if (page != null && IsKept(page))
            {
                page.GameObjectCached.SetActive(false);
                return;
            }

            ReleasePage(page);
        }

        /// <summary>
        /// Releases every kept page that is currently closed. An open kept page is released normally when it closes.
        /// </summary>
        public void ReleaseKeptPages()
        {
            foreach (GuiNavPage page in _keptPages.Values)
            {
                if (page != null && !_pages.Contains(page))
                    ReleasePage(page);
            }

            _keptPages.Clear();
        }

        #endregion

        #region MonoBehaviour Callbacks

        private void Awake()
        {
            SceneManager.sceneUnloaded += SceneManager_SceneUnloaded;
        }

        protected override void Start()
        {
            base.Start();

            GuiNavPage childPage = GetComponentInChildren<GuiNavPage>();

            if (childPage != null)
                PushPage(childPage, null);
        }

        protected override void OnEnable()
        {
            base.OnEnable();

            GuiNavPageContainerManager.AddContainer(this, _groupIndex);
        }

        protected override void OnDisable()
        {
            base.OnDisable();

            GuiNavPageContainerManager.RemoveContainer(this, _groupIndex);
        }

        private void OnDestroy()
        {
            SceneManager.sceneUnloaded -= SceneManager_SceneUnloaded;

            foreach (var page in _pages)
            {
                if (page != null)
                    Addressables.ReleaseInstance(page.GameObjectCached);
            }

            foreach (var page in _keptPages.Values)
            {
                if (page != null && !_pages.Contains(page))
                    Addressables.ReleaseInstance(page.GameObjectCached);
            }
        }

        #endregion

        // Only matters for containers that outlive the scene; scene containers are destroyed before this fires
        private void SceneManager_SceneUnloaded(Scene scene)
        {
            ReleaseKeptPages();
        }
    }
}
