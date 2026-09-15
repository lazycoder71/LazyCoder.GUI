using System.Threading;
using Cysharp.Threading.Tasks;
using LazyCoder.Core;
using UnityEngine.AddressableAssets;

namespace LazyCoder.Gui
{
    public static class GuiNav
    {
        public static async UniTask<GuiNavPage> PushPageAsync(AssetReference pageAsset,
            GuiNavPageContainer pageContainer, GuiNavContext context = null,
            CancellationToken cancellationToken = default)
        {
            // If no page container is available, log an error and return null
            if (pageContainer == null)
            {
                LzDebug.LogError(typeof(GuiNav),
                    $"No {nameof(GuiNavPageContainer)} available to push page {pageAsset}");

                return null;
            }

            // Push the page to the page container
            return await pageContainer.PushPageAsync(pageAsset, context, cancellationToken);
        }

        public static async UniTask<GuiNavPage> PushPageAsync(AssetReference pageAsset, int groupIndex = 0,
            GuiNavContext context = null, CancellationToken cancellationToken = default)
        {
            // Get the page container for the specified group index
            GuiNavPageContainer pageContainer = GuiNavPageContainerManager.GetContainer(groupIndex);

            return await PushPageAsync(pageAsset, pageContainer, context, cancellationToken);
        }

        public static async UniTask PreloadPageAsync(AssetReference pageAsset, GuiNavPageContainer pageContainer,
            CancellationToken cancellationToken = default)
        {
            if (pageContainer == null)
            {
                LzDebug.LogError(typeof(GuiNav),
                    $"No {nameof(GuiNavPageContainer)} available to preload page {pageAsset}");

                return;
            }

            await pageContainer.PreloadPageAsync(pageAsset, cancellationToken);
        }

        public static async UniTask PreloadPageAsync(AssetReference pageAsset, int groupIndex = 0,
            CancellationToken cancellationToken = default)
        {
            GuiNavPageContainer pageContainer = GuiNavPageContainerManager.GetContainer(groupIndex);

            await PreloadPageAsync(pageAsset, pageContainer, cancellationToken);
        }
    }
}