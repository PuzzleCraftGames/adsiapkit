using System;
using UnityEngine;

#if ADMOB_ENABLED
using GoogleMobileAds.Api;
#endif

namespace AdsIAPKit
{
    public class AdMobProvider : IAdsProvider, IAppOpenAdsProvider
    {
        public string ProviderName   => "AdMob";
        public bool   IsInitialized  { get; private set; }

        private AdMobSettings _settings;
        private bool          _testMode;

        // Test ad unit IDs (Google's official test IDs)
        private const string GoogleTestPublisher    = "ca-app-pub-3940256099942544";
        private const string TestBannerId           = "ca-app-pub-3940256099942544/6300978111";
        private const string TestBannerIdIOS        = "ca-app-pub-3940256099942544/2934735716";
        private const string TestAdaptiveBannerId   = "ca-app-pub-3940256099942544/9214589741";
        private const string TestAdaptiveBannerIdIOS = "ca-app-pub-3940256099942544/2435281174";
        private const string TestInterstitialId     = "ca-app-pub-3940256099942544/1033173712";
        private const string TestAppOpenId          = "ca-app-pub-3940256099942544/9257395921";
        private const string TestAppOpenIdIOS       = "ca-app-pub-3940256099942544/5575463023";
        private const string TestInterstitialIdIOS  = "ca-app-pub-3940256099942544/4411468910";
        private const string TestRewardedId         = "ca-app-pub-3940256099942544/5224354917";
        private const string TestRewardedIdIOS      = "ca-app-pub-3940256099942544/1712485313";

        // Wait before retrying a failed ad load; grows with each failure in a row.
        private readonly RetryBackoff _bannerRetry       = new RetryBackoff();
        private readonly RetryBackoff _interstitialRetry = new RetryBackoff();
        private readonly RetryBackoff _rewardedRetry     = new RetryBackoff();

        public void Initialize(AdsConfig config)
        {
            _settings = config.adMob;
            _testMode = config.enableTestMode;

#if ADMOB_ENABLED
            // UMP consent (when on) → ATT prompt (iOS) → SDK start, in the order Google recommends.
            AdsStartGate.Run(config, config.enableGDPRConsent ? (Action)StartSdkIfConsented : StartSdk);
#else
            Debug.LogWarning("[AdsIAPKit] AdMob SDK not found. " +
                             "Import 'Google Mobile Ads Unity Plugin' and rebuild.");
            AttTracking.RequestIfNeeded(config);
            IsInitialized = Application.isEditor; // stub mode only in the Editor, never grant free rewards in a build
#endif
        }

#if ADMOB_ENABLED
        private bool _sdkStarted;

        // ── Consent (UMP) ──────────────────────────────────────────────────────
        // Google requires consent from EEA/UK users before ads are requested.
        private void StartSdkIfConsented()
        {
            if (UmpConsent.CanRequestAds) StartSdk();
            else AdsIAPSettings.Log("AdMob not started: user consent does not allow ad requests.");
        }

        private void StartSdk()
        {
            if (_sdkStarted) return;
            _sdkStarted = true;

            // The callback may arrive on a background thread, so hop back before touching state.
            MobileAds.Initialize(status => AdsManager.RunOnMainThread(() =>
            {
                IsInitialized = true;
                Debug.Log("[AdsIAPKit] AdMob SDK initialized.");
                AdsIAPSettings.Log("AdMob initialized.");
                PreloadAds();
            }));
        }
        /// <summary>Opens Google's Ad Inspector to check mediation adapters and test ads on a device.</summary>
        public void OpenAdInspector()
        {
            MobileAds.OpenAdInspector(error =>
            {
                if (error != null)
                    AdsManager.RunOnMainThread(() =>
                        Debug.LogWarning($"[AdsIAPKit] Ad Inspector failed: {error.GetMessage()}"));
            });
        }
#else
        public void OpenAdInspector() => AdsIAPSettings.Log("Ad Inspector needs the Google Mobile Ads package.");
#endif

        public bool IsPrivacyOptionsRequired => UmpConsent.IsPrivacyOptionsRequired;

        /// <summary>Re-opens the consent form. Show a "Privacy settings" button when IsPrivacyOptionsRequired.</summary>
        public void ShowPrivacyOptions(Action onClosed = null) => UmpConsent.ShowPrivacyOptions(onClosed);

        private void PreloadAds()
        {
            if (_settings.interstitialEnabled) LoadInterstitial();
            if (_settings.rewardedEnabled)     LoadRewarded();
            if (_settings.appOpenEnabled)      LoadAppOpen();
        }

        // ── Banner ─────────────────────────────────────────────────────────────
        private bool _bannerWanted;

        // True while an adaptive banner has failed and the standard 320x50 size is used instead.
        // Cleared when the banner is destroyed (scene change, Remove Ads) and when the standard
        // request fails too, so the next attempt asks for the adaptive size first again.
        private bool _bannerFallback;

        /// <summary>True for the sizes AdMob sizes itself to the screen width (Adaptive, SmartBanner).</summary>
        public static bool IsAdaptiveSize(AdMobBannerSize size) =>
            size == AdMobBannerSize.Adaptive || size == AdMobBannerSize.SmartBanner;

        /// <summary>The size to request: the configured one, or the standard Banner while falling back.</summary>
        public static AdMobBannerSize EffectiveBannerSize(AdMobBannerSize configured, bool fallbackActive) =>
            fallbackActive && IsAdaptiveSize(configured) ? AdMobBannerSize.Banner : configured;

        /// <summary>Whether a failed request should be retried right away with the standard size.</summary>
        public static bool ShouldFallBackToStandard(AdMobSettings settings, bool fallbackActive) =>
            settings.adaptiveFallbackToStandard && !fallbackActive && IsAdaptiveSize(settings.bannerSize);

        private AdMobBannerSize CurrentBannerSize => EffectiveBannerSize(_settings.bannerSize, _bannerFallback);

        public void ShowBanner()
        {
            if (!_settings.bannerEnabled) return;
            _bannerWanted = true;
            bool adaptive = IsAdaptiveSize(CurrentBannerSize);
#if UNITY_IOS
            string testBannerId = adaptive ? TestAdaptiveBannerIdIOS : TestBannerIdIOS;
#else
            string testBannerId = adaptive ? TestAdaptiveBannerId : TestBannerId;
#endif
            string id = ResolveId(testBannerId, _settings.androidBannerId, _settings.iosBannerId);

            Debug.Log($"[AdsIAPKit] Requesting AdMob {(adaptive ? "adaptive" : "standard")} banner ({id}).");
            AdsIAPSettings.Log($"[AdMob] ShowBanner {CurrentBannerSize} ({id})");
#if ADMOB_ENABLED
            if (_bannerView != null)
            {
                _bannerView.Show();
                if (_bannerLoaded) ReportBannerLayout();
                return;
            }

            _bannerView = new BannerView(id, ResolveBannerSize(), ResolveBannerPosition());
            _bannerView.OnBannerAdLoaded += () => AdsManager.RunOnMainThread(() =>
            {
                Debug.Log("[AdsIAPKit] AdMob banner loaded.");
                AdsIAPSettings.Log("[AdMob] Banner loaded.");
                _bannerLoaded = _bannerView != null;
                _bannerRetry.Reset();
                if (!_bannerWanted) _bannerView?.Hide();
                else ReportBannerLayout();
            });
            _bannerView.OnBannerAdLoadFailed += error => AdsManager.RunOnMainThread(() =>
            {
                _bannerView?.Destroy();
                _bannerView = null;
                _bannerLoaded = false;

                // An adaptive request that fails is retried at once with the standard 320x50 size.
                if (ShouldFallBackToStandard(_settings, _bannerFallback))
                {
                    Debug.LogWarning($"[AdsIAPKit] AdMob adaptive banner failed to load ({error.GetCode()} - {error.GetMessage()}); trying a standard banner.");
                    AdsIAPSettings.Log("[AdMob] Adaptive banner failed, falling back to a standard banner.");
                    _bannerFallback = true;
                    if (_bannerWanted) ShowBanner();
                    return;
                }

                Debug.LogError($"[AdsIAPKit] AdMob banner failed to load: {error.GetCode()} - {error.GetMessage()}");
                _bannerFallback = false; // the next attempt asks for the configured size first again
                AdsManager.SetBannerLayout(false, 0f);
                AdsManager.RunDelayed(_bannerRetry.NextDelay(), () => { if (_bannerWanted) ShowBanner(); });
            });
            var bannerView = _bannerView;
            _bannerView.OnAdPaid += adValue => AdsManager.RunOnMainThread(() =>
                ReportPaid(adValue, AdFormat.Banner, id, SafeResponseInfo(bannerView)));
            _bannerView.LoadAd(new AdRequest());
#else
            // No SDK: simulate a standard banner in the Editor so layouts can be checked.
            if (Application.isEditor) AdsManager.SetBannerLayout(true, AdsManager.DpToPixels(50f));
#endif
        }

        public void HideBanner()
        {
            _bannerWanted = false;
            AdsIAPSettings.Log("[AdMob] HideBanner");
#if ADMOB_ENABLED
            _bannerView?.Hide();
#endif
            AdsManager.SetBannerLayout(false, 0f);
        }

        public void DestroyBanner()
        {
            _bannerWanted = false;
            AdsIAPSettings.Log("[AdMob] DestroyBanner");
            _bannerFallback = false;
#if ADMOB_ENABLED
            _bannerView?.Destroy();
            _bannerView = null;
            _bannerLoaded = false;
#endif
            AdsManager.SetBannerLayout(false, 0f);
        }

#if ADMOB_ENABLED
        private BannerView _bannerView;
        private bool       _bannerLoaded;

        private void ReportBannerLayout()
        {
            if (_bannerView == null) return;
            var height = _bannerView.GetHeightInPixels();
            // Some SDK versions report 0 before the first layout pass; fall back to the requested size.
            if (height <= 0f) height = AdsManager.DpToPixels(ResolveBannerSize().Height);
            AdsManager.SetBannerLayout(true, height);
        }

        private AdSize ResolveBannerSize()
        {
            switch (CurrentBannerSize)
            {
                case AdMobBannerSize.MediumRectangle: return AdSize.MediumRectangle;
                case AdMobBannerSize.IABBanner: return AdSize.IABBanner;
                case AdMobBannerSize.Leaderboard: return AdSize.Leaderboard;
                case AdMobBannerSize.SmartBanner:
                    return AdSize.GetCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth(AdSize.FullWidth);
                case AdMobBannerSize.Adaptive:
                    return AdSize.GetCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth(AdSize.FullWidth);
                default: return AdSize.Banner;
            }
        }

        private AdPosition ResolveBannerPosition()
        {
            switch (_settings.bannerPosition)
            {
                case AdMobBannerPosition.Top: return AdPosition.Top;
                case AdMobBannerPosition.TopLeft: return AdPosition.TopLeft;
                case AdMobBannerPosition.TopRight: return AdPosition.TopRight;
                case AdMobBannerPosition.BottomLeft: return AdPosition.BottomLeft;
                case AdMobBannerPosition.BottomRight: return AdPosition.BottomRight;
                case AdMobBannerPosition.Center: return AdPosition.Center;
                default: return AdPosition.Bottom;
            }
        }
#endif

        // ── Interstitial ───────────────────────────────────────────────────────
        private Action _onInterstitialClosed;
#if ADMOB_ENABLED
        private InterstitialAd _interstitialAd;
        private bool           _interstitialLoading;

        public bool IsInterstitialReady() => _interstitialAd != null && _interstitialAd.CanShowAd();
#else
        private bool _interstitialReady;

        public bool IsInterstitialReady() => _interstitialReady;
#endif

        public void LoadInterstitial()
        {
            if (!_settings.interstitialEnabled || AdsManager.AdsRemoved) return;
#if UNITY_IOS
            string testId = TestInterstitialIdIOS;
#else
            string testId = TestInterstitialId;
#endif
            string id = ResolveId(testId, _settings.androidInterstitialId, _settings.iosInterstitialId);

#if ADMOB_ENABLED
            if (_interstitialLoading || IsInterstitialReady()) return;
            _interstitialLoading = true;
            AdsIAPSettings.Log($"[AdMob] LoadInterstitial ({id})");

            InterstitialAd.Load(id, new AdRequest(), (ad, error) => AdsManager.RunOnMainThread(() =>
            {
                _interstitialLoading = false;
                if (error != null || ad == null)
                {
                    Debug.LogWarning($"[AdsIAPKit] AdMob interstitial failed to load: {error?.GetMessage()}");
                    AdsManager.RunDelayed(_interstitialRetry.NextDelay(), LoadInterstitial);
                    return;
                }

                _interstitialAd = ad;
                _interstitialRetry.Reset();
                ad.OnAdFullScreenContentClosed += () => AdsManager.RunOnMainThread(FinishInterstitial);
                ad.OnAdFullScreenContentFailed += showError => AdsManager.RunOnMainThread(() =>
                {
                    Debug.LogWarning($"[AdsIAPKit] AdMob interstitial failed to show: {showError.GetMessage()}");
                    FinishInterstitial();
                });
                var response = SafeResponseInfo(ad);   // read now: the ad may be destroyed when the paid event arrives
                ad.OnAdPaid += adValue => AdsManager.RunOnMainThread(() =>
                    ReportPaid(adValue, AdFormat.Interstitial, id, response));
                AdsIAPSettings.Log("[AdMob] Interstitial loaded.");
            }));
#else
            AdsIAPSettings.Log($"[AdMob] LoadInterstitial ({id})");
            _interstitialReady = true; // stub
#endif
        }

        public void ShowInterstitial(Action onClosed = null)
        {
            AdsIAPSettings.Log("[AdMob] ShowInterstitial");
            if (!IsInterstitialReady())
            {
                onClosed?.Invoke();
                LoadInterstitial();
                return;
            }

            _onInterstitialClosed = onClosed;
#if ADMOB_ENABLED
            _interstitialAd.Show();
#else
            _interstitialReady = false;
            FinishInterstitial();
#endif
        }

        private void FinishInterstitial()
        {
            var callback = _onInterstitialClosed;
            _onInterstitialClosed = null;
#if ADMOB_ENABLED
            _interstitialAd?.Destroy();
            _interstitialAd = null;
#endif
            callback?.Invoke();
            LoadInterstitial();
        }

        // ── Rewarded ───────────────────────────────────────────────────────────
        private Action<bool> _onRewardedResult;
        private bool         _rewardEarned;
#if ADMOB_ENABLED
        private RewardedAd _rewardedAd;
        private bool       _rewardedLoading;

        public bool IsRewardedReady() => _rewardedAd != null && _rewardedAd.CanShowAd();
#else
        private bool _rewardedReady;

        public bool IsRewardedReady() => _rewardedReady;
#endif

        public void LoadRewarded()
        {
            if (!_settings.rewardedEnabled) return;
#if UNITY_IOS
            string testId = TestRewardedIdIOS;
#else
            string testId = TestRewardedId;
#endif
            string id = ResolveId(testId, _settings.androidRewardedId, _settings.iosRewardedId);

#if ADMOB_ENABLED
            if (_rewardedLoading || IsRewardedReady()) return;
            _rewardedLoading = true;
            AdsIAPSettings.Log($"[AdMob] LoadRewarded ({id})");

            RewardedAd.Load(id, new AdRequest(), (ad, error) => AdsManager.RunOnMainThread(() =>
            {
                _rewardedLoading = false;
                if (error != null || ad == null)
                {
                    Debug.LogWarning($"[AdsIAPKit] AdMob rewarded failed to load: {error?.GetMessage()}");
                    AdsManager.RunDelayed(_rewardedRetry.NextDelay(), LoadRewarded);
                    return;
                }

                _rewardedAd = ad;
                _rewardedRetry.Reset();
                ad.OnAdFullScreenContentClosed += () => AdsManager.RunOnMainThread(FinishRewarded);
                ad.OnAdFullScreenContentFailed += showError => AdsManager.RunOnMainThread(() =>
                {
                    Debug.LogWarning($"[AdsIAPKit] AdMob rewarded failed to show: {showError.GetMessage()}");
                    _rewardEarned = false;
                    FinishRewarded();
                });
                var response = SafeResponseInfo(ad);   // read now: the ad may be destroyed when the paid event arrives
                ad.OnAdPaid += adValue => AdsManager.RunOnMainThread(() =>
                    ReportPaid(adValue, AdFormat.Rewarded, id, response));
                AdsIAPSettings.Log("[AdMob] Rewarded loaded.");
            }));
#else
            AdsIAPSettings.Log($"[AdMob] LoadRewarded ({id})");
            _rewardedReady = true; // stub
#endif
        }

        public void ShowRewarded(Action<bool> onResult)
        {
            AdsIAPSettings.Log("[AdMob] ShowRewarded");
            if (!IsRewardedReady())
            {
                onResult?.Invoke(false);
                LoadRewarded();
                return;
            }

            _onRewardedResult = onResult;
            _rewardEarned = false;
#if ADMOB_ENABLED
            // The reward is granted when the ad closes, so the game never resumes mid-ad.
            // The reward callback can come from the SDK thread; queue it so it is ordered with the close event.
            _rewardedAd.Show(reward => AdsManager.RunOnMainThread(() => _rewardEarned = true));
#else
            _rewardedReady = false;
            _rewardEarned = true; // stub: always reward (Editor only, see Initialize)
            FinishRewarded();
#endif
        }

        private void FinishRewarded()
        {
            var callback = _onRewardedResult;
            var earned = _rewardEarned;
            _onRewardedResult = null;
            _rewardEarned = false;
#if ADMOB_ENABLED
            _rewardedAd?.Destroy();
            _rewardedAd = null;
#endif
            callback?.Invoke(earned);
            LoadRewarded();
        }

        // ── App Open ───────────────────────────────────────────────────────────
        // Google: a loaded App Open ad is only good for 4 hours.
        private static readonly TimeSpan AppOpenLifetime = TimeSpan.FromHours(4);
        private readonly RetryBackoff _appOpenRetry = new RetryBackoff();
        private Action _onAppOpenClosed;
#if ADMOB_ENABLED
        private AppOpenAd _appOpenAd;
        private bool      _appOpenLoading;
        private DateTime  _appOpenLoadedAt;
#else
        private bool _appOpenReady;
#endif

        public bool IsAppOpenEnabled => _settings != null && _settings.appOpenEnabled;

        public bool IsAppOpenReady()
        {
#if ADMOB_ENABLED
            if (_appOpenAd == null) return false;
            if (DateTime.UtcNow - _appOpenLoadedAt > AppOpenLifetime)
            {
                AdsIAPSettings.Log("[AdMob] App Open ad expired; loading a new one.");
                _appOpenAd.Destroy();
                _appOpenAd = null;
                LoadAppOpen();
                return false;
            }
            return _appOpenAd.CanShowAd();
#else
            return _appOpenReady;
#endif
        }

        public void LoadAppOpen()
        {
            if (!IsAppOpenEnabled || AdsManager.AdsRemoved) return;
#if UNITY_IOS
            string testId = TestAppOpenIdIOS;
#else
            string testId = TestAppOpenId;
#endif
            string id = ResolveId(testId, _settings.androidAppOpenId, _settings.iosAppOpenId);

#if ADMOB_ENABLED
            if (!IsInitialized || _appOpenLoading || _appOpenAd != null) return;
            _appOpenLoading = true;
            AdsIAPSettings.Log($"[AdMob] LoadAppOpen ({id})");

            AppOpenAd.Load(id, new AdRequest(), (ad, error) => AdsManager.RunOnMainThread(() =>
            {
                _appOpenLoading = false;
                if (error != null || ad == null)
                {
                    Debug.LogWarning($"[AdsIAPKit] AdMob App Open ad failed to load: {error?.GetMessage()}");
                    AdsManager.RunDelayed(_appOpenRetry.NextDelay(), LoadAppOpen);
                    return;
                }

                _appOpenRetry.Reset();
                _appOpenAd = ad;
                _appOpenLoadedAt = DateTime.UtcNow;
                ad.OnAdFullScreenContentClosed += () => AdsManager.RunOnMainThread(FinishAppOpen);
                ad.OnAdFullScreenContentFailed += showError => AdsManager.RunOnMainThread(() =>
                {
                    Debug.LogWarning($"[AdsIAPKit] AdMob App Open ad failed to show: {showError.GetMessage()}");
                    FinishAppOpen();
                });
                var response = SafeResponseInfo(ad);   // read now: the ad may be destroyed when the paid event arrives
                ad.OnAdPaid += adValue => AdsManager.RunOnMainThread(() =>
                    ReportPaid(adValue, AdFormat.AppOpen, id, response));
                AdsIAPSettings.Log("[AdMob] App Open ad loaded.");
            }));
#else
            AdsIAPSettings.Log($"[AdMob] LoadAppOpen ({id})");
            _appOpenReady = true; // stub
#endif
        }

        public void ShowAppOpen(Action onClosed)
        {
            AdsIAPSettings.Log("[AdMob] ShowAppOpen");
            if (!IsAppOpenReady())
            {
                onClosed?.Invoke();
                LoadAppOpen();
                return;
            }

            _onAppOpenClosed = onClosed;
#if ADMOB_ENABLED
            _appOpenAd.Show();
#else
            _appOpenReady = false;
            FinishAppOpen();
#endif
        }

        private void FinishAppOpen()
        {
            var callback = _onAppOpenClosed;
            _onAppOpenClosed = null;
#if ADMOB_ENABLED
            _appOpenAd?.Destroy();
            _appOpenAd = null;
#endif
            callback?.Invoke();
            LoadAppOpen();
        }

        // ── Revenue ────────────────────────────────────────────────────────────
#if ADMOB_ENABLED
        private static ResponseInfo SafeResponseInfo(BannerView ad)     { try { return ad?.GetResponseInfo(); } catch { return null; } }
        private static ResponseInfo SafeResponseInfo(InterstitialAd ad) { try { return ad?.GetResponseInfo(); } catch { return null; } }
        private static ResponseInfo SafeResponseInfo(RewardedAd ad)     { try { return ad?.GetResponseInfo(); } catch { return null; } }
        private static ResponseInfo SafeResponseInfo(AppOpenAd ad)      { try { return ad?.GetResponseInfo(); } catch { return null; } }

        private static void ReportPaid(AdValue value, AdFormat format, string adUnitId, ResponseInfo response)
        {
            if (value == null) return;
            string source = null, sourceInstance = null;
            try
            {
                var loaded = response?.GetLoadedAdapterResponseInfo();
                source = loaded?.AdSourceName;
                sourceInstance = loaded?.AdSourceInstanceName;
            }
            catch { /* response info is optional */ }

            AdsManager.RaiseAdRevenue(new AdRevenueInfo(
                value.Value / 1000000d, value.CurrencyCode, ToPrecision(value.Precision), format,
                "AdMob", source, adUnitId, sourceInstance));
        }

        private static AdRevenuePrecision ToPrecision(AdValue.PrecisionType precision)
        {
            switch (precision)
            {
                case AdValue.PrecisionType.Estimated:         return AdRevenuePrecision.Estimated;
                case AdValue.PrecisionType.PublisherProvided: return AdRevenuePrecision.PublisherProvided;
                case AdValue.PrecisionType.Precise:           return AdRevenuePrecision.Precise;
                default:                                      return AdRevenuePrecision.Unknown;
            }
        }
#endif

        // ── Helpers ────────────────────────────────────────────────────────────
        private string ResolveId(string testId, string androidId, string iosId)
        {
            if (_testMode) return testId;
#if UNITY_IOS
            string id = iosId;
#else
            string id = androidId;
#endif
            if (string.IsNullOrEmpty(id) || id.Contains("xxxx"))
                Debug.LogError($"[AdsIAPKit] AdMob ad unit ID is not configured: '{id}'.");
            else if (!_testMode && id.StartsWith(GoogleTestPublisher))
                Debug.LogWarning($"[AdsIAPKit] Test Mode is off but ad unit '{id}' is a Google test ID. Set your real ad unit IDs.");
            return id;
        }
    }
}
