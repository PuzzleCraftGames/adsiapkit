using System;
using UnityEngine;

#if UNITY_ADS_ENABLED
using UnityEngine.Advertisements;
#endif

namespace AdsIAPKit
{
    /// <summary>
    /// Unity Ads through the Advertisement Legacy package (com.unity.ads). Unity recommends LevelPlay
    /// mediation for new integrations, because direct Unity Ads integration may see reduced ad
    /// performance from April 2026. Use this provider when you need Unity Ads directly.
    /// </summary>
    public class UnityAdsProvider : IAdsProvider
#if UNITY_ADS_ENABLED
        , IUnityAdsInitializationListener
        , IUnityAdsLoadListener
        , IUnityAdsShowListener
#endif
    {
        public string ProviderName  => "Unity Ads";
        public bool   IsInitialized { get; private set; }

        private UnityAdsSettings _settings;
        private string _gameId;
        private bool _testMode;

        // Wait before retrying a failed ad load; grows with each failure in a row.
        private readonly RetryBackoff _interstitialRetry = new RetryBackoff();
        private readonly RetryBackoff _rewardedRetry     = new RetryBackoff();

        // Banner heights are 50 dp for the 320x50 banner, the only size Unity Ads offers here.
        private const float BannerHeightDp = 50f;

        private string _interstitialId;
        private string _rewardedId;
        private string _bannerId;

        private bool _interstitialReady;
        private bool _interstitialLoading;
        private bool _rewardedReady;
        private bool _rewardedLoading;
        private bool _bannerWanted;

        private Action _onInterstitialClosed;
        private Action<bool> _onRewardedResult;

        public void Initialize(AdsConfig config)
        {
            _settings = config.unityAds;
            _testMode = config.enableTestMode;
            _gameId = PlatformValue(_settings.androidGameId, _settings.iosGameId);
            _interstitialId = PlatformValue(_settings.androidInterstitialId, _settings.iosInterstitialId);
            _rewardedId = PlatformValue(_settings.androidRewardedId, _settings.iosRewardedId);
            _bannerId = PlatformValue(_settings.androidBannerId, _settings.iosBannerId);

#if UNITY_ADS_ENABLED
            if (string.IsNullOrEmpty(_gameId))
            {
                Debug.LogError("[AdsIAPKit] Unity Ads Game ID is empty. Set it in the Unity Ads settings.");
                return;
            }

            if (!Advertisement.isSupported)
            {
                Debug.LogWarning("[AdsIAPKit] Unity Ads is not supported on this platform.");
                return;
            }

            if (Advertisement.isInitialized)
            {
                OnInitialized();
                return;
            }

            // ATT prompt (iOS) → SDK start. The kit's GDPR Consent (UMP) does not cover Unity Ads.
            AttTracking.Request(config, StartSdk);
#else
            AttTracking.RequestIfNeeded(config);
            Debug.LogWarning("[AdsIAPKit] Unity Ads SDK not found. Install 'com.unity.ads' and define UNITY_ADS_ENABLED.");
            // Stub mode only in the Editor. A build never grants a reward without the SDK.
            IsInitialized = Application.isEditor;
#endif
        }

#if UNITY_ADS_ENABLED
        private void StartSdk()
        {
            if (Advertisement.isInitialized)
            {
                OnInitialized();
                return;
            }

            AdsIAPSettings.Log($"[UnityAds] Initialize (test mode: {_testMode})");
            Advertisement.Initialize(_gameId, _testMode, this);
        }
#endif

        // ── Banner ─────────────────────────────────────────────────────────────
        public void ShowBanner()
        {
            _bannerWanted = true;
            if (!IsInitialized) return;
#if UNITY_ADS_ENABLED
            if (string.IsNullOrEmpty(_bannerId)) return;
            AdsIAPSettings.Log("[UnityAds] ShowBanner");
            Advertisement.Banner.SetPosition(_settings.bannerPosition == UnityAdsBannerAnchor.Top
                ? BannerPosition.TOP_CENTER
                : BannerPosition.BOTTOM_CENTER);
            Advertisement.Banner.Load(_bannerId, new BannerLoadOptions
            {
                loadCallback  = OnBannerLoaded,
                errorCallback = message => Debug.LogWarning($"[AdsIAPKit] Unity Ads banner failed to load: {message}")
            });
#endif
        }

        public void HideBanner()
        {
            _bannerWanted = false;
            AdsIAPSettings.Log("[UnityAds] HideBanner");
#if UNITY_ADS_ENABLED
            Advertisement.Banner.Hide();
#endif
            AdsManager.SetBannerLayout(false, 0f);
        }

        public void DestroyBanner()
        {
            _bannerWanted = false;
            AdsIAPSettings.Log("[UnityAds] DestroyBanner");
#if UNITY_ADS_ENABLED
            Advertisement.Banner.Hide(true);
#endif
            AdsManager.SetBannerLayout(false, 0f);
        }

#if UNITY_ADS_ENABLED
        private void OnBannerLoaded()
        {
            if (!_bannerWanted) return;
            Advertisement.Banner.Show(_bannerId, new BannerOptions());
            AdsManager.SetBannerLayout(true, AdsManager.DpToPixels(BannerHeightDp));
        }
#endif

        // ── Interstitial ───────────────────────────────────────────────────────
        public bool IsInterstitialReady() => _interstitialReady;

        public void LoadInterstitial()
        {
            if (!IsInitialized || _interstitialLoading || _interstitialReady || AdsManager.AdsRemoved) return;
            if (string.IsNullOrEmpty(_interstitialId)) return;
            _interstitialLoading = true;
            AdsIAPSettings.Log("[UnityAds] LoadInterstitial");
#if UNITY_ADS_ENABLED
            Advertisement.Load(_interstitialId, this);
#endif
        }

        public void ShowInterstitial(Action onClosed = null)
        {
            AdsIAPSettings.Log("[UnityAds] ShowInterstitial");
            if (!IsInterstitialReady())
            {
                onClosed?.Invoke();
                LoadInterstitial();
                return;
            }

            _onInterstitialClosed = onClosed;
            _interstitialReady = false;
#if UNITY_ADS_ENABLED
            Advertisement.Show(_interstitialId, this);
#else
            FinishInterstitial();
#endif
        }

        private void FinishInterstitial()
        {
            var callback = _onInterstitialClosed;
            _onInterstitialClosed = null;
            callback?.Invoke();
            LoadInterstitial();
        }

        // ── Rewarded ───────────────────────────────────────────────────────────
        public bool IsRewardedReady() => _rewardedReady;

        public void LoadRewarded()
        {
            if (!IsInitialized || _rewardedLoading || _rewardedReady) return;
            if (string.IsNullOrEmpty(_rewardedId)) return;
            _rewardedLoading = true;
            AdsIAPSettings.Log("[UnityAds] LoadRewarded");
#if UNITY_ADS_ENABLED
            Advertisement.Load(_rewardedId, this);
#endif
        }

        public void ShowRewarded(Action<bool> onResult)
        {
            AdsIAPSettings.Log("[UnityAds] ShowRewarded");
            if (!IsRewardedReady())
            {
                onResult?.Invoke(false);
                LoadRewarded();
                return;
            }

            _onRewardedResult = onResult;
            _rewardedReady = false;
#if UNITY_ADS_ENABLED
            Advertisement.Show(_rewardedId, this);
#else
            FinishRewarded(false);
#endif
        }

        private void FinishRewarded(bool rewarded)
        {
            var callback = _onRewardedResult;
            _onRewardedResult = null;
            callback?.Invoke(rewarded);
            LoadRewarded();
        }

        // ── Helpers ────────────────────────────────────────────────────────────
        private static string PlatformValue(string android, string ios)
        {
#if UNITY_IOS
            return ios;
#elif UNITY_ANDROID
            return android;
#else
            // The Editor uses the Android IDs, as the Unity Ads sample does.
            return android;
#endif
        }

        private void OnInitialized()
        {
            IsInitialized = true;
            AdsIAPSettings.Log("[UnityAds] initialized.");
            if (_settings.interstitialEnabled) LoadInterstitial();
            if (_settings.rewardedEnabled)     LoadRewarded();
            if (_bannerWanted)                 ShowBanner();
        }

#if UNITY_ADS_ENABLED
        // ── IUnityAdsInitializationListener ───────────────────────────────────
        public void OnInitializationComplete()
        {
            AdsManager.RunOnMainThread(OnInitialized);
        }

        public void OnInitializationFailed(UnityAdsInitializationError error, string message)
        {
            AdsManager.RunOnMainThread(() =>
                Debug.LogWarning($"[AdsIAPKit] Unity Ads initialization failed: {error} {message}"));
        }

        // ── IUnityAdsLoadListener ─────────────────────────────────────────────
        public void OnUnityAdsAdLoaded(string placementId)
        {
            AdsManager.RunOnMainThread(() =>
            {
                if (placementId == _interstitialId) { _interstitialLoading = false; _interstitialReady = true; _interstitialRetry.Reset(); }
                else if (placementId == _rewardedId) { _rewardedLoading = false; _rewardedReady = true; _rewardedRetry.Reset(); }
            });
        }

        public void OnUnityAdsFailedToLoad(string placementId, UnityAdsLoadError error, string message)
        {
            AdsManager.RunOnMainThread(() =>
            {
                Debug.LogWarning($"[AdsIAPKit] Unity Ads '{placementId}' failed to load: {error} {message}");
                if (placementId == _interstitialId)
                {
                    _interstitialLoading = false;
                    AdsManager.RunDelayed(_interstitialRetry.NextDelay(), LoadInterstitial);
                }
                else if (placementId == _rewardedId)
                {
                    _rewardedLoading = false;
                    AdsManager.RunDelayed(_rewardedRetry.NextDelay(), LoadRewarded);
                }
            });
        }

        // ── IUnityAdsShowListener ─────────────────────────────────────────────
        public void OnUnityAdsShowFailure(string placementId, UnityAdsShowError error, string message)
        {
            AdsManager.RunOnMainThread(() =>
            {
                Debug.LogWarning($"[AdsIAPKit] Unity Ads '{placementId}' failed to show: {error} {message}");
                if (placementId == _interstitialId) FinishInterstitial();
                else if (placementId == _rewardedId) FinishRewarded(false);
            });
        }

        public void OnUnityAdsShowStart(string placementId) { }

        public void OnUnityAdsShowClick(string placementId) { }

        public void OnUnityAdsShowComplete(string placementId, UnityAdsShowCompletionState showCompletionState)
        {
            AdsManager.RunOnMainThread(() =>
            {
                if (placementId == _interstitialId) FinishInterstitial();
                else if (placementId == _rewardedId)
                    FinishRewarded(showCompletionState == UnityAdsShowCompletionState.COMPLETED);
            });
        }
#endif
    }
}
