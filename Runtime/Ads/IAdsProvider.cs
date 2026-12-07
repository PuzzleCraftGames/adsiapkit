using System;
using UnityEngine;

namespace AdsIAPKit
{
    public interface IAdsProvider
    {
        string ProviderName { get; }
        bool   IsInitialized { get; }

        // Lifecycle
        void Initialize(AdsConfig config);

        // Banner
        void ShowBanner();
        void HideBanner();
        void DestroyBanner();

        // Interstitial
        bool IsInterstitialReady();
        void LoadInterstitial();
        void ShowInterstitial(Action onClosed = null);

        // Rewarded
        bool IsRewardedReady();
        void LoadRewarded();
        void ShowRewarded(Action<bool> onResult);
    }

    /// <summary>A network that can show App Open ads. AdsManager decides when to show them.</summary>
    public interface IAppOpenAdsProvider
    {
        /// <summary>True when App Open ads are turned on in this network's settings.</summary>
        bool IsAppOpenEnabled { get; }
        bool IsAppOpenReady();
        void LoadAppOpen();
        /// <summary>Shows the loaded ad. onClosed runs when it closes, or at once when none is ready.</summary>
        void ShowAppOpen(Action onClosed);
    }
}
