using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace AdsIAPKit
{
    [CreateAssetMenu(fileName = "AdsConfig", menuName = "AdsIAPKit/Ads Config")]
    public class AdsConfig : ScriptableObject
    {
        [Header("General")]
        public bool enableTestMode = true;
        public bool enableAdsOnStart = true;
        public bool enableGDPRConsent = false;
        [Tooltip("Log every paid impression to Firebase Analytics as an ad_impression event. Needs the Firebase Analytics SDK.")]
        public bool logAdRevenueToFirebase = false;

        [Header("Interstitial Limits")]
        public InterstitialLimits interstitialLimits = new InterstitialLimits();

        [Header("App Open Ads")]
        public AppOpenSettings appOpen = new AppOpenSettings();

        [Header("iOS Privacy")]
        public bool enableATT = true;
        [TextArea(2, 3)]
        public string attDescription = "This identifier will be used to deliver personalized ads to you.";

        [Header("Active Provider")]
        public AdsProviderType activeProvider = AdsProviderType.None;

        [Header("AdMob")]
        public AdMobSettings adMob = new AdMobSettings();

        [Header("LevelPlay")]
        [FormerlySerializedAs("ironSource")]
        public LevelPlaySettings levelPlay = new LevelPlaySettings();

        [Header("Unity Ads")]
        public UnityAdsSettings unityAds = new UnityAdsSettings();
    }

    /// <summary>
    /// When AdsManager.ShowInterstitial may show an ad. Every limit is off at its default value,
    /// so ShowInterstitial shows an ad whenever one is ready.
    /// </summary>
    [Serializable]
    public class InterstitialLimits
    {
        [Tooltip("Shortest time between two interstitials, in seconds, counted from when the last one closed. 0 = no limit.")]
        [Min(0f)] public float minSecondsBetween = 0f;

        [Tooltip("No interstitials during the first seconds after the game starts, in seconds. 0 = no limit.")]
        [Min(0f)] public float noAdsForFirstSeconds = 0f;

        [Tooltip("Show an interstitial on every Nth ShowInterstitial call, e.g. 3 = every third level end. 1 = every call.")]
        [Min(1)] public int showEveryNthCall = 1;

        [Tooltip("Most interstitials in one session (from launch until the game is closed). 0 = no limit.")]
        [Min(0)] public int maxPerSession = 0;

        [Tooltip("A rewarded ad the player watched restarts the time between interstitials, so they don't get two ads in a row.")]
        public bool rewardedRestartsTimer = false;
    }

    /// <summary>
    /// When an App Open ad shows. App Open ads are turned on per network (AdMob: App Open Enabled);
    /// these settings decide when one appears. They follow Remove Ads.
    /// </summary>
    [Serializable]
    public class AppOpenSettings
    {
        [Tooltip("Show an App Open ad when the player comes back to the game from the background.")]
        public bool showOnResume = true;

        [Tooltip("Only show on return when the game was in the background at least this long, in seconds. 0 = any time.")]
        [Min(0f)] public float minSecondsInBackground = 0f;

        [Tooltip("Also show one when the game starts, if an ad loads within Cold Start Wait. Google recommends a loading screen behind it.")]
        public bool showOnColdStart = false;

        [Tooltip("How long to wait for the first App Open ad when the game starts, in seconds. The ad is skipped if it loads later.")]
        [Min(0f)] public float coldStartWaitSeconds = 5f;
    }

    // The numbers are stored in AdsConfig assets, so they never change. 2 (the old Unity Ads value) and 4 (AppLovin MAX)
    // were removed in 2.0.0; a config that still holds one of them loads as no provider. Unity Ads is 5, so an old
    // config holding 2 does not switch to Unity Ads by accident.
    public enum AdsProviderType
    {
        None      = 0,
        AdMob     = 1,
        LevelPlay = 3,
        UnityAds  = 5
    }

    // ─── AdMob ────────────────────────────────────────────────────────────────
    [Serializable]
    public class AdMobSettings
    {
        [Header("App IDs")]
        public string androidAppId = "ca-app-pub-xxxxxxxxxxxxxxxx~xxxxxxxxxx";
        public string iosAppId     = "ca-app-pub-xxxxxxxxxxxxxxxx~xxxxxxxxxx";

        [Header("Banner")]
        public bool   bannerEnabled   = true;
        public string androidBannerId = "ca-app-pub-xxxxxxxxxxxxxxxx/xxxxxxxxxx";
        public string iosBannerId     = "ca-app-pub-xxxxxxxxxxxxxxxx/xxxxxxxxxx";
        public AdMobBannerPosition bannerPosition = AdMobBannerPosition.Bottom;
        public AdMobBannerSize     bannerSize     = AdMobBannerSize.Banner;
        [Tooltip("When an Adaptive or Smart banner fails to load, retry right away with the standard 320x50 banner.")]
        public bool adaptiveFallbackToStandard = true;

        [Header("Interstitial")]
        public bool   interstitialEnabled   = true;
        public string androidInterstitialId = "ca-app-pub-xxxxxxxxxxxxxxxx/xxxxxxxxxx";
        public string iosInterstitialId     = "ca-app-pub-xxxxxxxxxxxxxxxx/xxxxxxxxxx";

        [Header("Rewarded")]
        public bool   rewardedEnabled   = true;
        public string androidRewardedId = "ca-app-pub-xxxxxxxxxxxxxxxx/xxxxxxxxxx";
        public string iosRewardedId     = "ca-app-pub-xxxxxxxxxxxxxxxx/xxxxxxxxxx";

        [Header("App Open")]
        public bool   appOpenEnabled   = false;
        public string androidAppOpenId = "ca-app-pub-xxxxxxxxxxxxxxxx/xxxxxxxxxx";
        public string iosAppOpenId     = "ca-app-pub-xxxxxxxxxxxxxxxx/xxxxxxxxxx";
    }

    public enum AdMobBannerPosition { Top, Bottom, TopLeft, TopRight, BottomLeft, BottomRight, Center }
    public enum AdMobBannerSize    { Banner, MediumRectangle, IABBanner, Leaderboard, SmartBanner, Adaptive }

    // ─── LevelPlay (formerly IronSource) ──────────────────────────────────────
    [Serializable]
    public class LevelPlaySettings
    {
        [Header("App Keys")]
        public string androidAppKey = "YOUR_ANDROID_APP_KEY";
        public string iosAppKey     = "YOUR_IOS_APP_KEY";

        [Header("Banner")]
        public bool   bannerEnabled   = true;
        public string androidBannerId = "YOUR_ANDROID_BANNER_AD_UNIT_ID";
        public string iosBannerId     = "YOUR_IOS_BANNER_AD_UNIT_ID";
        public LevelPlayBannerAnchor     bannerPosition = LevelPlayBannerAnchor.Bottom;
        public LevelPlayBannerSizeOption bannerSize   = LevelPlayBannerSizeOption.Banner;

        [Header("Interstitial")]
        public bool   interstitialEnabled   = true;
        public string androidInterstitialId = "YOUR_ANDROID_INTERSTITIAL_AD_UNIT_ID";
        public string iosInterstitialId     = "YOUR_IOS_INTERSTITIAL_AD_UNIT_ID";

        [Header("Rewarded")]
        public bool   rewardedEnabled   = true;
        public string androidRewardedId = "YOUR_ANDROID_REWARDED_AD_UNIT_ID";
        public string iosRewardedId     = "YOUR_IOS_REWARDED_AD_UNIT_ID";

        [Header("Revenue")]
        [Tooltip("Report every LevelPlay impression through AdsManager.OnAdRevenuePaid and OnImpressionRevenue.")]
        public bool useImpressionLevelRevenue = true;
    }

    // Named apart from the SDK's own LevelPlayBannerPosition and LevelPlayAdSize types.
    public enum LevelPlayBannerAnchor { Top, Bottom }
    // 0 and 1 keep the meaning of the old IronSource values (Banner, Rectangle); Smart (2) became Adaptive.
    public enum LevelPlayBannerSizeOption { Banner = 0, MediumRectangle = 1, Adaptive = 2, Large = 3 }

    // ─── Unity Ads (Advertisement Legacy package, com.unity.ads) ───────────────
    [Serializable]
    public class UnityAdsSettings
    {
        [Header("Game IDs (Monetization Dashboard > Settings)")]
        public string androidGameId = "";
        public string iosGameId     = "";

        [Header("Banner")]
        public bool   bannerEnabled   = true;
        public string androidBannerId = "Banner_Android";
        public string iosBannerId     = "Banner_iOS";
        public UnityAdsBannerAnchor bannerPosition = UnityAdsBannerAnchor.Bottom;

        [Header("Interstitial")]
        public bool   interstitialEnabled   = true;
        public string androidInterstitialId = "Interstitial_Android";
        public string iosInterstitialId     = "Interstitial_iOS";

        [Header("Rewarded")]
        public bool   rewardedEnabled   = true;
        public string androidRewardedId = "Rewarded_Android";
        public string iosRewardedId     = "Rewarded_iOS";
    }

    public enum UnityAdsBannerAnchor { Top, Bottom }
}
