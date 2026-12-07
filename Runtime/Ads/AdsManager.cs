using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AdsIAPKit
{
    /// <summary>The screen edge a banner is anchored to.</summary>
    public enum BannerEdge { Bottom, Top, None }

    /// <summary>
    /// Drop this prefab in your first scene, or call AdsManager.Instance from anywhere.
    /// It auto-picks the provider that is active in AdsConfig.
    /// </summary>
    public class AdsManager : MonoBehaviour
    {
        // ── Singleton ──────────────────────────────────────────────────────────
        private static AdsManager _instance;
        public static AdsManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("[AdsManager]");
                    _instance = go.AddComponent<AdsManager>();
                    DontDestroyOnLoad(go);
                }
                return _instance;
            }
        }

        // ── State ──────────────────────────────────────────────────────────────
        private IAdsProvider _provider;
        private AdsConfig    _config;
        private bool          _adsInitializedEventRaised;
        private InterstitialLimiter _interstitialLimiter = new InterstitialLimiter(null);

        public bool  IsInitialized => _provider?.IsInitialized ?? false;
        public string ProviderName  => _provider?.ProviderName ?? "None";

        // ── Events ─────────────────────────────────────────────────────────────
        public static event Action              OnAdsInitialized;
        public static event Action              OnInterstitialClosed;
        public static event Action<bool>        OnRewardedResult;   // true = rewarded
        /// <summary>Revenue of each paid impression, in whole currency units. Use OnAdRevenuePaid for the full data.</summary>
        public static event Action<double>      OnImpressionRevenue;

        /// <summary>
        /// Raised on the main thread for every paid impression, with revenue, currency, precision, format,
        /// the network that served the ad and the ad unit. Send it to your analytics or attribution SDK.
        /// </summary>
        public static event Action<AdRevenueInfo> OnAdRevenuePaid;
        public static event Action              OnAppOpenClosed;

        /// <summary>
        /// Raised on the main thread whenever the banner is requested, loads, hides, or changes height.
        /// Read IsBannerLoaded, BannerHeightPixels and BannerEdge in the handler.
        /// </summary>
        public static event Action              OnBannerLayoutChanged;

        // ── Remove Ads ─────────────────────────────────────────────────────────
        // Saved on the device. Set by IAPManager when a product that removes ads is granted or restored.
        /// <summary>PlayerPrefs key that stores <see cref="AdsRemoved"/>.</summary>
        public const string AdsRemovedKey = "AdsIAPKit_AdsRemoved";
        private static bool _adsRemovedLoaded;
        private static bool _adsRemoved;

        /// <summary>
        /// True once the player owns Remove Ads (or a bundle that includes it). Banners and interstitials
        /// are then skipped; rewarded ads still work, since players choose to watch them.
        /// </summary>
        public static bool AdsRemoved
        {
            get
            {
                if (!_adsRemovedLoaded) LoadAdsRemoved();
                return _adsRemoved;
            }
        }

        /// <summary>Raised on the main thread when <see cref="AdsRemoved"/> changes.</summary>
        public static event Action OnAdsRemovedChanged;

        /// <summary>
        /// Turns banners and interstitials off (true) or back on (false), and saves the choice.
        /// The kit calls this for you when a Remove Ads product is bought or restored; call it yourself
        /// only for other ways of removing ads (a promo code, your own server) or to test.
        /// </summary>
        public static void SetAdsRemoved(bool removed)
        {
            if (!_adsRemovedLoaded) LoadAdsRemoved();
            PlayerPrefs.SetInt(AdsRemovedKey, removed ? 1 : 0);
            PlayerPrefs.Save();
            if (_adsRemoved == removed) return;
            _adsRemoved = removed;
            AdsIAPSettings.Log(removed ? "Ads removed: banners and interstitials are off." : "Ads are back on.");

            if (removed)
            {
                var provider = _instance != null ? _instance._provider : null;
                try { provider?.DestroyBanner(); }
                catch (Exception exception) { Debug.LogException(exception); }
                SetBannerRequested(false);
                if (IsBannerLoaded) { IsBannerLoaded = false; BannerHeightPixels = 0f; OnBannerLayoutChanged?.Invoke(); }
            }
            else if (_instance != null && _instance.IsInitialized)
            {
                _instance._provider.LoadInterstitial();
                _instance.AppOpenProvider?.LoadAppOpen();
            }

            OnAdsRemovedChanged?.Invoke();
        }

        private static void LoadAdsRemoved()
        {
            _adsRemovedLoaded = true;
            if (PlayerPrefs.HasKey(AdsRemovedKey))
            {
                _adsRemoved = PlayerPrefs.GetInt(AdsRemovedKey, 0) == 1;
                return;
            }

            // First run with this version: a Remove Ads bought before the kit tracked it is still marked
            // owned by IAPManager, so carry it over once.
            var iapConfig = AdsIAPSettings.Instance != null ? AdsIAPSettings.Instance.iapConfig : null;
            _adsRemoved = iapConfig != null && iapConfig.products.Exists(p =>
                p != null && IAPManager.KitRemovesAds(p) && PlayerPrefs.GetInt($"IAP_{p.id}", 0) == 1);
            PlayerPrefs.SetInt(AdsRemovedKey, _adsRemoved ? 1 : 0);
            PlayerPrefs.Save();
        }

        // ── Banner layout ──────────────────────────────────────────────────────
        /// <summary>True when the game has asked for a banner (ShowBanner called, not hidden or destroyed).</summary>
        public static bool       IsBannerRequested  { get; private set; }

        /// <summary>True when a banner has loaded and is on screen.</summary>
        public static bool       IsBannerLoaded     { get; private set; }

        /// <summary>Height of the banner on screen, in screen pixels. 0 when no banner is showing.</summary>
        public static float      BannerHeightPixels { get; private set; }

        /// <summary>The screen edge the banner is anchored to, from the active provider's settings.</summary>
        public static BannerEdge BannerEdge         { get; private set; } = BannerEdge.Bottom;

        /// <summary>Banner height in the units of the given canvas (screen pixels / canvas scale factor).</summary>
        public static float GetBannerHeight(Canvas canvas)
        {
            if (canvas == null) return BannerHeightPixels;
            var scale = canvas.rootCanvas.scaleFactor;
            return scale > 0f ? BannerHeightPixels / scale : BannerHeightPixels;
        }

        /// <summary>Converts density-independent pixels (dp / points) to screen pixels.</summary>
        public static float DpToPixels(float dp)
        {
            var dpi = Screen.dpi;
            if (dpi <= 0f) dpi = 160f;
            return dp * dpi / 160f;
        }

        // Providers report here when their banner loads, shows, hides or is destroyed.
        internal static void SetBannerLayout(bool loaded, float heightPixels)
        {
            RunOnMainThread(() =>
            {
                heightPixels = loaded ? Mathf.Max(0f, heightPixels) : 0f;
                if (IsBannerLoaded == loaded && Mathf.Approximately(BannerHeightPixels, heightPixels)) return;
                IsBannerLoaded = loaded;
                BannerHeightPixels = heightPixels;
                AdsIAPSettings.Log($"Banner layout: loaded={loaded}, height={heightPixels:0}px, edge={BannerEdge}");
                OnBannerLayoutChanged?.Invoke();
            });
        }

        private static void SetBannerRequested(bool requested)
        {
            if (IsBannerRequested == requested) return;
            IsBannerRequested = requested;
            OnBannerLayoutChanged?.Invoke();
        }

        // ── Unity lifecycle ────────────────────────────────────────────────────
        // Supports Enter Play Mode without a domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            OnAdsInitialized = null;
            OnInterstitialClosed = null;
            OnRewardedResult = null;
            OnImpressionRevenue = null;
            OnAdRevenuePaid = null;
            OnBannerLayoutChanged = null;
            OnAdsRemovedChanged = null;
            OnAppOpenClosed = null;
            _adsRemovedLoaded = false;
            _adsRemoved = false;
            IsBannerRequested = false;
            IsBannerLoaded = false;
            BannerHeightPixels = 0f;
            BannerEdge = BannerEdge.Bottom;
            lock (MainThreadQueue) MainThreadQueue.Clear();
        }

        // "Initialize On Start" in the AdsIAPKit window: start ads without any scene setup.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInitialize()
        {
            var settings = AdsIAPSettings.Instance;
            if (settings != null && settings.adsConfig != null && settings.adsConfig.enableAdsOnStart)
                _ = Instance;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            DontDestroyOnLoad(gameObject);
#if UNITY_EDITOR
            SceneManager.sceneLoaded += OnSceneLoaded;
#endif
            Initialize();
        }

#if UNITY_EDITOR
        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        // In the Editor the SDK's placeholder banner is a scene object that a scene load destroys,
        // while the native banner on a device survives. Recreate it so the Editor matches the device.
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single || !IsBannerRequested || !IsInitialized) return;
            try { _provider.DestroyBanner(); }
            catch (Exception exception) { Debug.LogException(exception); }
            _provider.ShowBanner();
        }
#endif

        // ── Initialization ─────────────────────────────────────────────────────
        private void Initialize()
        {
            var settings = AdsIAPSettings.Instance;
            if (settings == null || settings.adsConfig == null) return;

            _config = settings.adsConfig;
            _interstitialLimiter = new InterstitialLimiter(_config.interstitialLimits);
            BannerEdge = ResolveBannerEdge(_config);
            _provider = CreateProvider(_config.activeProvider);

            if (_provider == null)
            {
                AttTracking.RequestIfNeeded(_config);
                AdsIAPSettings.Log($"No ads provider set or provider is None.");
                return;
            }

            // The provider asks for ATT itself: after UMP consent when that is on, and before its SDK starts.
            _provider.Initialize(_config);
            AdsIAPSettings.Log($"Initialized provider: {_provider.ProviderName}");
            if (_provider.IsInitialized)
                NotifyAdsInitialized();
            else
                StartCoroutine(WaitForProviderInitialization());
        }

        private IEnumerator WaitForProviderInitialization()
        {
            // No hard timeout: the consent form can keep the provider waiting on the user.
            var warnAt = Time.unscaledTime + 30f;
            var warned = false;
            while (_provider != null && !_provider.IsInitialized)
            {
                if (!warned && Time.unscaledTime > warnAt)
                {
                    warned = true;
                    Debug.LogWarning("[AdsIAPKit] Ads provider is still initializing after 30s.");
                }
                yield return null;
            }

            if (_provider != null)
                NotifyAdsInitialized();
        }

        private void NotifyAdsInitialized()
        {
            if (_adsInitializedEventRaised) return;
            _adsInitializedEventRaised = true;
            OnAdsInitialized?.Invoke();
            if (IsBannerRequested)
                _provider.ShowBanner();

            var appOpen = AppOpenProvider;
            if (appOpen != null && appOpen.IsAppOpenEnabled)
            {
                appOpen.LoadAppOpen();
                if (_config.appOpen != null && _config.appOpen.showOnColdStart)
                    StartCoroutine(ShowAppOpenOnColdStart(_config.appOpen.coldStartWaitSeconds));
            }
        }

        // ── App Open ───────────────────────────────────────────────────────────
        private IAppOpenAdsProvider AppOpenProvider => _provider as IAppOpenAdsProvider;
        private bool     _fullScreenAdOpen;
        private DateTime _ownAdClosedAt = DateTime.MinValue;
        private DateTime _pausedAt;
        private bool     _paused;
        private bool     _skipNextAppOpen;

        /// <summary>True when an App Open ad is loaded and ads are not removed.</summary>
        public bool IsAppOpenReady()
        {
            var appOpen = AppOpenProvider;
            return !AdsRemoved && appOpen != null && appOpen.IsAppOpenEnabled && appOpen.IsAppOpenReady();
        }

        /// <summary>
        /// Shows an App Open ad now, for example behind your own loading screen. onClosed runs when it
        /// closes, or at once when none is shown. The kit already shows them on return from the background
        /// (and on start, if turned on), so most games never call this.
        /// </summary>
        public void ShowAppOpen(Action onClosed = null)
        {
            var appOpen = AppOpenProvider;
            if (AdsRemoved || !CheckReady("ShowAppOpen") || appOpen == null || !appOpen.IsAppOpenEnabled || _fullScreenAdOpen)
            {
                onClosed?.Invoke();
                return;
            }
            if (!appOpen.IsAppOpenReady())
            {
                appOpen.LoadAppOpen();
                onClosed?.Invoke();
                return;
            }

            BeginFullScreenAd();
            appOpen.ShowAppOpen(() =>
            {
                EndFullScreenAd();
                _interstitialLimiter.OnAdFinished(Time.realtimeSinceStartup);
                onClosed?.Invoke();
                OnAppOpenClosed?.Invoke();
            });
        }

        /// <summary>
        /// Don't show an App Open ad the next time the game comes back from the background. Call it before
        /// you send the player away on purpose: a share sheet, a link, a rating dialog. Store purchases,
        /// restores and the privacy form are skipped for you.
        /// </summary>
        public void SkipNextAppOpen() => _skipNextAppOpen = true;

        // For other kit code: skip without creating AdsManager when ads are not running.
        internal static void SkipNextAppOpenIfRunning()
        {
            if (_instance != null) _instance._skipNextAppOpen = true;
        }

        private IEnumerator ShowAppOpenOnColdStart(float waitSeconds)
        {
            var giveUpAt = Time.realtimeSinceStartup + Mathf.Max(0f, waitSeconds);
            while (Time.realtimeSinceStartup < giveUpAt)
            {
                if (IsAppOpenReady())
                {
                    if (!_fullScreenAdOpen) ShowAppOpen();
                    yield break;
                }
                yield return null;
            }
            AdsIAPSettings.Log($"App Open on start skipped: no ad loaded within {waitSeconds:0}s.");
        }

        private void BeginFullScreenAd() => _fullScreenAdOpen = true;

        private void EndFullScreenAd()
        {
            _fullScreenAdOpen = false;
            _ownAdClosedAt = DateTime.UtcNow;
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                _paused = true;
                _pausedAt = DateTime.UtcNow;
                return;
            }
            if (!_paused) return;
            _paused = false;

            var skip = _skipNextAppOpen;
            _skipNextAppOpen = false;

            var appOpen = AppOpenProvider;
            if (!IsInitialized || appOpen == null || !appOpen.IsAppOpenEnabled || AdsRemoved) return;

            var now = DateTime.UtcNow;
            var reason = AppOpenRules.ResumeBlock(_config != null ? _config.appOpen : null,
                (now - _pausedAt).TotalSeconds, skip, _fullScreenAdOpen,
                (now - _ownAdClosedAt).TotalSeconds, IAPManager.AnyPurchaseInProgress);
            if (reason != null)
            {
                AdsIAPSettings.Log($"App Open on return skipped: {reason}.");
                if (!appOpen.IsAppOpenReady()) appOpen.LoadAppOpen();
                return;
            }

            if (appOpen.IsAppOpenReady()) ShowAppOpen();
            else appOpen.LoadAppOpen();
        }

        private static BannerEdge ResolveBannerEdge(AdsConfig config)
        {
            switch (config.activeProvider)
            {
                case AdsProviderType.AdMob:
                    switch (config.adMob.bannerPosition)
                    {
                        case AdMobBannerPosition.Top:
                        case AdMobBannerPosition.TopLeft:
                        case AdMobBannerPosition.TopRight: return BannerEdge.Top;
                        case AdMobBannerPosition.Center:   return BannerEdge.None;
                        default:                           return BannerEdge.Bottom;
                    }
                case AdsProviderType.LevelPlay:
                    return config.levelPlay.bannerPosition == LevelPlayBannerAnchor.Top ? BannerEdge.Top : BannerEdge.Bottom;
                case AdsProviderType.UnityAds:
                    return config.unityAds.bannerPosition == UnityAdsBannerAnchor.Top ? BannerEdge.Top : BannerEdge.Bottom;
                default:
                    return BannerEdge.Bottom;
            }
        }

        // Providers call this on the main thread for every paid impression.
        internal static void RaiseAdRevenue(AdRevenueInfo info)
        {
            if (info == null) return;
            AdsIAPSettings.Log($"Ad revenue: {info}");
            try { OnAdRevenuePaid?.Invoke(info); }
            catch (Exception exception) { Debug.LogException(exception); }
            try { OnImpressionRevenue?.Invoke(info.Revenue); }
            catch (Exception exception) { Debug.LogException(exception); }

            var settings = AdsIAPSettings.Instance;
            if (settings != null && settings.adsConfig != null && settings.adsConfig.logAdRevenueToFirebase)
                FirebaseAdRevenue.Log(info);
        }

        // ── Main-thread dispatch ───────────────────────────────────────────────
        // Ad SDK callbacks can arrive on a background thread; providers queue work here.
        private static readonly Queue<Action> MainThreadQueue = new Queue<Action>();

        internal static void RunOnMainThread(Action action)
        {
            if (action == null) return;
            lock (MainThreadQueue) MainThreadQueue.Enqueue(action);
        }

        internal static void RunDelayed(float seconds, Action action)
        {
            RunOnMainThread(() => Instance.StartCoroutine(DelayRoutine(seconds, action)));
        }

        private static IEnumerator DelayRoutine(float seconds, Action action)
        {
            yield return new WaitForSecondsRealtime(seconds);
            action?.Invoke();
        }

        private void Update()
        {
            while (true)
            {
                Action action;
                lock (MainThreadQueue)
                {
                    if (MainThreadQueue.Count == 0) return;
                    action = MainThreadQueue.Dequeue();
                }

                try { action(); }
                catch (Exception exception) { Debug.LogException(exception); }
            }
        }

        private IAdsProvider CreateProvider(AdsProviderType type)
        {
            return type switch
            {
                AdsProviderType.AdMob      => new AdMobProvider(),
                AdsProviderType.LevelPlay  => new LevelPlayProvider(),
                AdsProviderType.UnityAds   => new UnityAdsProvider(),
                _                          => null
            };
        }

        // ── Banner ─────────────────────────────────────────────────────────────
        public void ShowBanner()
        {
            if (AdsRemoved)
            {
                AdsIAPSettings.Log("[ShowBanner] Skipped: ads are removed.");
                return;
            }
            SetBannerRequested(true);
            if (!CheckReady("ShowBanner")) return;
            _provider.ShowBanner();
        }

        public void HideBanner()
        {
            SetBannerRequested(false);
            _provider?.HideBanner();
            SetBannerLayout(false, 0f);
        }

        public void DestroyBanner()
        {
            SetBannerRequested(false);
            _provider?.DestroyBanner();
            SetBannerLayout(false, 0f);
        }

        // ── Interstitial ───────────────────────────────────────────────────────
        /// <summary>
        /// Shows an interstitial when one is ready and the Interstitial Limits in the Ads settings allow it.
        /// onClosed runs when the ad closes, or at once when no ad is shown, so the game can always carry on.
        /// </summary>
        public void ShowInterstitial(Action onClosed = null) => ShowInterstitial(onClosed, false);

        /// <summary>
        /// Like ShowInterstitial(onClosed), but with ignoreLimits true it skips the Interstitial Limits,
        /// e.g. for an ad break the player asked for. The ad still counts toward the limits.
        /// Remove Ads still applies.
        /// </summary>
        public void ShowInterstitial(Action onClosed, bool ignoreLimits)
        {
            if (AdsRemoved)
            {
                AdsIAPSettings.Log("[ShowInterstitial] Skipped: ads are removed.");
                onClosed?.Invoke();
                return;
            }
            if (!CheckReady("ShowInterstitial")) { onClosed?.Invoke(); return; }

            if (!ignoreLimits && !_interstitialLimiter.RegisterCall(Time.realtimeSinceStartup, out var reason))
            {
                AdsIAPSettings.Log($"[ShowInterstitial] Skipped by Interstitial Limits: {reason}.");
                onClosed?.Invoke();
                return;
            }

            if (!_provider.IsInterstitialReady())
            {
                AdsIAPSettings.Log("Interstitial not ready, loading…");
                _provider.LoadInterstitial();
                onClosed?.Invoke();
                return;
            }

            _interstitialLimiter.OnShown();
            BeginFullScreenAd();
            _provider.ShowInterstitial(() =>
            {
                EndFullScreenAd();
                _interstitialLimiter.OnAdFinished(Time.realtimeSinceStartup);
                onClosed?.Invoke();
                OnInterstitialClosed?.Invoke();
            });
        }

        // ── Rewarded ───────────────────────────────────────────────────────────
        public void ShowRewarded(Action<bool> onResult)
        {
            if (!CheckReady("ShowRewarded")) { onResult?.Invoke(false); return; }

            if (!_provider.IsRewardedReady())
            {
                AdsIAPSettings.Log("Rewarded not ready, loading…");
                _provider.LoadRewarded();
                onResult?.Invoke(false);
                return;
            }

            BeginFullScreenAd();
            _provider.ShowRewarded(rewarded =>
            {
                EndFullScreenAd();
                _interstitialLimiter.OnRewardedFinished(Time.realtimeSinceStartup);
                onResult?.Invoke(rewarded);
                OnRewardedResult?.Invoke(rewarded);
            });
        }

        // ── Helpers ────────────────────────────────────────────────────────────
        public bool IsInterstitialReady() => !AdsRemoved && (_provider?.IsInterstitialReady() ?? false);

        /// <summary>
        /// True when the next ShowInterstitial call would show an ad: one is ready, ads are not removed,
        /// and the Interstitial Limits allow it. Use it to skip an "ad break" message when no ad will follow.
        /// </summary>
        public bool IsInterstitialAllowed() =>
            IsInterstitialReady() && _interstitialLimiter.WouldAllow(Time.realtimeSinceStartup);

        /// <summary>How many interstitials were shown since the game started.</summary>
        public int InterstitialsShownThisSession => _interstitialLimiter.ShownThisSession;
        public bool IsRewardedReady()     => _provider?.IsRewardedReady()     ?? false;

        // ── Privacy (UMP consent) ──────────────────────────────────────────────
        /// <summary>
        /// True when the user must be offered a way to change consent (e.g. a Privacy settings button).
        /// Works with AdMob and LevelPlay when GDPR Consent (UMP) is on.
        /// </summary>
        public bool IsPrivacyOptionsRequired
        {
            get
            {
                switch (_provider)
                {
                    case AdMobProvider adMob:         return adMob.IsPrivacyOptionsRequired;
                    case LevelPlayProvider levelPlay: return levelPlay.IsPrivacyOptionsRequired;
                    default:                          return false;
                }
            }
        }

        /// <summary>Re-opens the consent form; the new choice reaches the active provider. onClosed runs on the main thread.</summary>
        public void ShowPrivacyOptions(Action onClosed = null)
        {
            SkipNextAppOpen(); // the consent form can send the game to the background
            switch (_provider)
            {
                case AdMobProvider adMob:         adMob.ShowPrivacyOptions(onClosed); break;
                case LevelPlayProvider levelPlay: levelPlay.ShowPrivacyOptions(onClosed); break;
                default:                          onClosed?.Invoke(); break;
            }
        }

        // ── Debugging ──────────────────────────────────────────────────────────
        /// <summary>
        /// Opens the network's mediation debugger on a device: the Ad Inspector for AdMob or the
        /// Test Suite for LevelPlay (needs Test Mode). Use it in test builds to check that adapters load.
        /// </summary>
        public void OpenAdDebugger()
        {
            switch (_provider)
            {
                case AdMobProvider adMob:       adMob.OpenAdInspector(); break;
                case LevelPlayProvider levelPlay: levelPlay.LaunchTestSuite(); break;
                default: AdsIAPSettings.Log($"{ProviderName} has no ad debugger."); break;
            }
        }

        private bool CheckReady(string caller)
        {
            if (_provider == null || !_provider.IsInitialized)
            {
                AdsIAPSettings.Log($"[{caller}] Ads not initialized.");
                return false;
            }
            return true;
        }
    }
}
