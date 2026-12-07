using UnityEditor;
using UnityEngine;

namespace AdsIAPKit.Editor
{
    public class AdsTab : BaseTab
    {
        public override string TabName => "Ads";
        public override string TabIcon => "📺";

        private AdsConfig _cfg;

        // Foldout states
        private bool _mediationFold = true;

        private Vector2 _scroll;

        public override void OnEnable(AdsIAPSettings settings)
        {
            base.OnEnable(settings);
            _cfg = settings?.adsConfig;
        }

        public override void Draw()
        {
            if (_cfg == null)
            {
                EditorGUILayout.HelpBox("No AdsConfig assigned. Create one via Assets > Create > AdsIAPKit > Ads Config, then drag it into the master Settings.", MessageType.Warning);
                return;
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            DrawGeneralSettings();
            DrawProviderSetup();
            DrawPrivacySettings();
            DrawSeparator(2);

            // Only the active provider's settings are shown.
            switch (_cfg.activeProvider)
            {
                case AdsProviderType.AdMob:     DrawAdMobSection();     break;
                case AdsProviderType.LevelPlay: DrawLevelPlaySection(); break;
                case AdsProviderType.UnityAds:  DrawUnityAdsSection();  break;
            }

            GUILayout.Space(20);
            EditorGUILayout.EndScrollView();
        }

        // ── General ────────────────────────────────────────────────────────────
        private void DrawGeneralSettings()
        {
            GUILayout.Label("⚙️  General Settings", SectionStyle());
            GUILayout.Space(4);

            EditorGUI.BeginChangeCheck();

            _cfg.activeProvider  = (AdsProviderType)EditorGUILayout.EnumPopup(
                new GUIContent("Active Provider", "Which ad SDK is active at runtime"), _cfg.activeProvider);
            _cfg.enableTestMode  = EditorGUILayout.Toggle(
                new GUIContent("Test Mode", "Every provider serves test ads: Google's test ad units for AdMob, Unity's test ads for Unity Ads, and the Test Suite for LevelPlay (never ship with this ON)"), _cfg.enableTestMode);
            _cfg.enableAdsOnStart = EditorGUILayout.Toggle(
                new GUIContent("Initialize On Start", "Create AdsManager and start the ad SDK when the first scene loads"),
                _cfg.enableAdsOnStart);
            _cfg.enableGDPRConsent = EditorGUILayout.Toggle(
                new GUIContent("GDPR Consent (UMP)", "Show Google's UMP consent form when required (EEA/UK) before ads are requested, and pass the choice to the active provider (AdMob or LevelPlay). Needs the Google Mobile Ads package."),
                _cfg.enableGDPRConsent);

            _cfg.logAdRevenueToFirebase = EditorGUILayout.Toggle(
                new GUIContent("Log Ad Revenue To Firebase", "Log every paid impression to Firebase Analytics as an ad_impression event " +
                    "(ad_platform, ad_source, ad_format, ad_unit_name, currency, value). Needs the Firebase Analytics SDK."),
                _cfg.logAdRevenueToFirebase);

            if (EditorGUI.EndChangeCheck()) MarkDirty();

            if (_cfg.logAdRevenueToFirebase && _cfg.activeProvider == AdsProviderType.AdMob)
                EditorGUILayout.HelpBox("If your AdMob app is linked to Firebase, Google already logs ad_impression for AdMob ads. " +
                                        "Leave this off then, or revenue is counted twice.", MessageType.Warning);

            if (_cfg.enableTestMode)
                EditorGUILayout.HelpBox("⚠  Test Mode ON — every provider serves test ads. Disable before publishing.", MessageType.Warning);

            if (_cfg.enableGDPRConsent && !UmpConsent.IsSupported)
                EditorGUILayout.HelpBox("GDPR Consent uses Google UMP, which ships in the Google Mobile Ads package " +
                                        "(com.google.ads.mobile). Install it, or no consent form is shown.", MessageType.Warning);

            if (_cfg.activeProvider == AdsProviderType.None)
                EditorGUILayout.HelpBox("No active provider selected. Pick one above.", MessageType.Info);

            DrawRemoveAdsStatus();
            DrawInterstitialLimits();
        }

        private void DrawInterstitialLimits()
        {
            var limits = _cfg.interstitialLimits ?? (_cfg.interstitialLimits = new InterstitialLimits());

            GUILayout.Space(6);
            GUILayout.Label("Interstitial Limits", SectionStyle());
            EditorGUI.BeginChangeCheck();

            limits.minSecondsBetween = Mathf.Max(0f, EditorGUILayout.FloatField(
                new GUIContent("Seconds Between Ads", "Shortest time between two interstitials, counted from when the last one closed. 0 = no limit."),
                limits.minSecondsBetween));
            limits.noAdsForFirstSeconds = Mathf.Max(0f, EditorGUILayout.FloatField(
                new GUIContent("No Ads For First (s)", "No interstitials during the first seconds after the game starts. 0 = no limit."),
                limits.noAdsForFirstSeconds));
            limits.showEveryNthCall = Mathf.Max(1, EditorGUILayout.IntField(
                new GUIContent("Show Every Nth Call", "Show an interstitial on every Nth ShowInterstitial call, e.g. 3 = every third level end. 1 = every call."),
                limits.showEveryNthCall));
            limits.maxPerSession = Mathf.Max(0, EditorGUILayout.IntField(
                new GUIContent("Max Per Session", "Most interstitials from launch until the game is closed. 0 = no limit."),
                limits.maxPerSession));
            limits.rewardedRestartsTimer = EditorGUILayout.Toggle(
                new GUIContent("Rewarded Restarts Timer", "A rewarded ad restarts Seconds Between Ads, so players don't see an interstitial right after one."),
                limits.rewardedRestartsTimer);

            if (EditorGUI.EndChangeCheck()) MarkDirty();

            EditorGUILayout.LabelField(" ", DescribeLimits(limits), EditorStyles.wordWrappedMiniLabel);
        }

        // One line that says what the limits do together.
        private static string DescribeLimits(InterstitialLimits limits)
        {
            var parts = new System.Collections.Generic.List<string>();
            if (limits.showEveryNthCall > 1)     parts.Add($"every {limits.showEveryNthCall} calls");
            if (limits.minSecondsBetween > 0f)    parts.Add($"at least {limits.minSecondsBetween:0}s apart");
            if (limits.noAdsForFirstSeconds > 0f) parts.Add($"none in the first {limits.noAdsForFirstSeconds:0}s");
            if (limits.maxPerSession > 0)         parts.Add($"at most {limits.maxPerSession} per session");
            return parts.Count == 0
                ? "No limits: ShowInterstitial shows an ad whenever one is ready."
                : "Interstitials show " + string.Join(", ", parts) + ".";
        }

        // Remove Ads is saved in PlayerPrefs, so in the Editor it sticks between play sessions.
        private void DrawRemoveAdsStatus()
        {
            var removed = Application.isPlaying
                ? AdsManager.AdsRemoved
                : PlayerPrefs.GetInt(AdsManager.AdsRemovedKey, 0) == 1;

            GUILayout.Space(4);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(
                    new GUIContent("Remove Ads",
                        "Buying or restoring a product that removes ads turns banners and interstitials off " +
                        "(AdsManager.AdsRemoved). Rewarded ads keep working. Saved in PlayerPrefs on this device."),
                    new GUIContent(removed ? "Owned in the Editor: banners and interstitials are off" : "Not owned in the Editor"));
                using (new EditorGUI.DisabledScope(!removed))
                {
                    if (GUILayout.Button(new GUIContent("Reset", "Turn ads back on and forget Remove Ads purchases in the Editor, to test buying it again."),
                            GUILayout.Width(60)))
                        ResetRemoveAds();
                }
            }
        }

        private static void ResetRemoveAds()
        {
            var iapConfig = AdsIAPSettings.Instance != null ? AdsIAPSettings.Instance.iapConfig : null;
            if (iapConfig != null)
            {
                foreach (var p in iapConfig.products)
                {
                    if (p == null || !p.RemovesAds() || p.productType == IAPProductType.Subscription) continue;
                    PlayerPrefs.DeleteKey($"IAP_{p.id}");
                    PlayerPrefs.DeleteKey($"IAP_granted_{p.id}");
                }
            }

            if (Application.isPlaying) AdsManager.SetAdsRemoved(false);
            else PlayerPrefs.SetInt(AdsManager.AdsRemovedKey, 0);
            PlayerPrefs.Save();
        }

        // ── Packages & mediation for the active provider ───────────────────────
        private void DrawProviderSetup()
        {
            var package = KitPackages.ForProvider(_cfg.activeProvider);
            if (package == null) return;

            GUILayout.Space(6);
            KitPackageGUI.DrawPanel($"📦  Required for {package.DisplayName}", new[] { package });

            GUILayout.Space(4);
            _mediationFold = EditorGUILayout.Foldout(_mediationFold, "🔀  Mediation", true);
            if (!_mediationFold) return;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                switch (_cfg.activeProvider)
                {
                    case AdsProviderType.AdMob:
                        DrawAdapterMediation(package,
                            "Other networks compete for your AdMob ad requests. Install an adapter for each network, then add the " +
                            "network to a mediation group in the AdMob console (Mediation → Create mediation group). " +
                            "No code changes are needed.",
                            "https://developers.google.com/admob/unity/mediate");
                        break;

                    case AdsProviderType.LevelPlay:
                        GUILayout.Label("LevelPlay installs its own adapters. Open its Network Manager and install the " +
                                        "Google AdMob and Meta Audience Network adapters, then turn the networks on for your " +
                                        "ad units in the LevelPlay dashboard. No code changes are needed.",
                                        EditorStyles.wordWrappedMiniLabel);
                        if (GUILayout.Button("Open LevelPlay Network Manager", GUILayout.Height(22)))
                            OpenMenuOrDocs(package.DocsUrl, "Ads Mediation/Network Manager", "LevelPlay/Network Manager",
                                           "IronSource/Network Manager");
                        GUILayout.Label("Check which networks load on a device with AdsManager.Instance.OpenAdDebugger() " +
                                        "(needs Test Mode).", EditorStyles.wordWrappedMiniLabel);
                        break;

                    case AdsProviderType.UnityAds:
                        GUILayout.Label("Unity Ads runs directly, with no mediation adapters. Enter the Game IDs and placement " +
                                        "IDs in the Unity Ads section below: find them in Unity Cloud under Monetization → Apps " +
                                        "and Monetization → Placements. Unity recommends LevelPlay mediation for new integrations.",
                                        EditorStyles.wordWrappedMiniLabel);
                        break;
                }
            }
        }

        private void DrawAdapterMediation(KitPackage sdk, string help, string docsUrl)
        {
            GUILayout.Label(help, EditorStyles.wordWrappedMiniLabel);
            GUILayout.Space(4);

            if (!KitPackageInstaller.IsInstalled(sdk.Id))
            {
                EditorGUILayout.HelpBox($"Install {sdk.DisplayName} first.", MessageType.Info);
                return;
            }

            KitPackageGUI.DrawAdapters(KitPackages.AdaptersFor(_cfg.activeProvider),
                                       KitPackages.AdapterRegistries(_cfg.activeProvider));
            GUILayout.Space(4);
            GUILayout.Label("Check which networks load on a device with AdsManager.Instance.OpenAdDebugger().",
                EditorStyles.wordWrappedMiniLabel);
            if (GUILayout.Button("Mediation Docs", GUILayout.Height(20)))
                Application.OpenURL(docsUrl);
        }

        private static void OpenMenuOrDocs(string docsUrl, params string[] menuPaths)
        {
            foreach (var path in menuPaths)
                if (MenuExists(path) && EditorApplication.ExecuteMenuItem(path)) return;
            Application.OpenURL(docsUrl);
        }

        private static bool MenuExists(string path)
        {
            var root = path.Substring(0, path.IndexOf('/'));
            return System.Array.Exists(Unsupported.GetSubmenus(root), m => m == path);
        }

        // ── Privacy ────────────────────────────────────────────────────────────
        private void DrawPrivacySettings()
        {
            DrawSeparator(1);
            GUILayout.Label("🔒  iOS App Tracking Transparency", SectionStyle());

            EditorGUI.BeginChangeCheck();
            _cfg.enableATT = EditorGUILayout.Toggle(
                new GUIContent("Request ATT", "Ask for tracking permission on iOS before ads load"), _cfg.enableATT);
            if (_cfg.enableATT)
            {
                EditorGUILayout.LabelField("Usage Description", EditorStyles.miniBoldLabel);
                _cfg.attDescription = EditorGUILayout.TextArea(_cfg.attDescription, GUILayout.Height(36));
            }
            if (EditorGUI.EndChangeCheck()) MarkDirty();

            if (_cfg.enableATT)
                KitPackageGUI.DrawPanel("📦  Needed for the ATT prompt", new[] { KitPackages.IosSupport });
        }

        // ── AdMob ──────────────────────────────────────────────────────────────
        private void DrawAdMobSection()
        {
            var cfg = _cfg.adMob;
            GUILayout.Label("🟠  AdMob (Google)", HeaderStyle());
            GUILayout.Space(4);

            EditorGUI.indentLevel++;
            EditorGUI.BeginChangeCheck();

            GUILayout.Label("App IDs", SectionStyle());
            cfg.androidAppId = EditorGUILayout.TextField("Android App ID", cfg.androidAppId);
            cfg.iosAppId     = EditorGUILayout.TextField("iOS App ID",     cfg.iosAppId);

            DrawSeparator(0.5f, 4f);
            // Banner
            GUILayout.Label("Banner", SectionStyle());
            cfg.bannerEnabled  = EditorGUILayout.Toggle("Banner Enabled", cfg.bannerEnabled);
            if (cfg.bannerEnabled)
            {
                cfg.androidBannerId = EditorGUILayout.TextField("Android Unit ID", cfg.androidBannerId);
                cfg.iosBannerId     = EditorGUILayout.TextField("iOS Unit ID",     cfg.iosBannerId);
                cfg.bannerPosition  = (AdMobBannerPosition)EditorGUILayout.EnumPopup("Position", cfg.bannerPosition);
                cfg.bannerSize      = (AdMobBannerSize)EditorGUILayout.EnumPopup("Size", cfg.bannerSize);
                if (AdMobProvider.IsAdaptiveSize(cfg.bannerSize))
                    cfg.adaptiveFallbackToStandard = EditorGUILayout.Toggle(
                        new GUIContent("Fall Back To Standard", "If the adaptive banner fails to load, retry right away with the standard 320x50 banner"),
                        cfg.adaptiveFallbackToStandard);
            }

            DrawSeparator(0.5f, 4f);
            // Interstitial
            GUILayout.Label("Interstitial", SectionStyle());
            cfg.interstitialEnabled   = EditorGUILayout.Toggle("Interstitial Enabled", cfg.interstitialEnabled);
            if (cfg.interstitialEnabled)
            {
                cfg.androidInterstitialId = EditorGUILayout.TextField("Android Unit ID", cfg.androidInterstitialId);
                cfg.iosInterstitialId     = EditorGUILayout.TextField("iOS Unit ID",     cfg.iosInterstitialId);
            }

            DrawSeparator(0.5f, 4f);
            // Rewarded
            GUILayout.Label("Rewarded", SectionStyle());
            cfg.rewardedEnabled   = EditorGUILayout.Toggle("Rewarded Enabled", cfg.rewardedEnabled);
            if (cfg.rewardedEnabled)
            {
                cfg.androidRewardedId = EditorGUILayout.TextField("Android Unit ID", cfg.androidRewardedId);
                cfg.iosRewardedId     = EditorGUILayout.TextField("iOS Unit ID",     cfg.iosRewardedId);
            }

            DrawSeparator(0.5f, 4f);
            // App Open
            GUILayout.Label("App Open", SectionStyle());
            cfg.appOpenEnabled = EditorGUILayout.Toggle(
                new GUIContent("App Open Enabled", "Show an ad when the player opens the game or comes back to it. Follows Remove Ads."),
                cfg.appOpenEnabled);
            if (cfg.appOpenEnabled)
            {
                cfg.androidAppOpenId = EditorGUILayout.TextField("Android Unit ID", cfg.androidAppOpenId);
                cfg.iosAppOpenId     = EditorGUILayout.TextField("iOS Unit ID",     cfg.iosAppOpenId);
                DrawAppOpenSettings();
            }

            if (EditorGUI.EndChangeCheck()) MarkDirty();
            EditorGUI.indentLevel--;
        }

        // When App Open ads show. Stored on AdsConfig, so other networks can share it later.
        private void DrawAppOpenSettings()
        {
            var appOpen = _cfg.appOpen ?? (_cfg.appOpen = new AppOpenSettings());
            appOpen.showOnResume = EditorGUILayout.Toggle(
                new GUIContent("Show On Return", "Show one when the player comes back from the background. Store purchases, restores, the privacy form and the kit's own ads don't count."),
                appOpen.showOnResume);
            if (appOpen.showOnResume)
                appOpen.minSecondsInBackground = Mathf.Max(0f, EditorGUILayout.FloatField(
                    new GUIContent("Min Seconds Away", "Only show on return after at least this long in the background. 0 = any time."),
                    appOpen.minSecondsInBackground));
            appOpen.showOnColdStart = EditorGUILayout.Toggle(
                new GUIContent("Show On Start", "Also show one when the game starts, if it loads within Start Wait. Best behind a loading screen."),
                appOpen.showOnColdStart);
            if (appOpen.showOnColdStart)
                appOpen.coldStartWaitSeconds = Mathf.Max(0f, EditorGUILayout.FloatField(
                    new GUIContent("Start Wait (s)", "How long to wait for the first ad on start. Skipped if it loads later."),
                    appOpen.coldStartWaitSeconds));
            if (!appOpen.showOnResume && !appOpen.showOnColdStart)
                EditorGUILayout.HelpBox("Neither Show On Return nor Show On Start is on: App Open ads only show when you call AdsManager.Instance.ShowAppOpen().", MessageType.Info);
        }

        // ── LevelPlay ──────────────────────────────────────────────────────────
        private void DrawLevelPlaySection()
        {
            var cfg = _cfg.levelPlay;
            GUILayout.Label("🟣  LevelPlay (IronSource)", HeaderStyle());
            GUILayout.Space(4);

            EditorGUI.indentLevel++;
            EditorGUI.BeginChangeCheck();

            GUILayout.Label("App Keys", SectionStyle());
            cfg.androidAppKey = EditorGUILayout.TextField("Android App Key", cfg.androidAppKey);
            cfg.iosAppKey     = EditorGUILayout.TextField("iOS App Key",     cfg.iosAppKey);

            DrawSeparator(0.5f, 4f);
            GUILayout.Label("Banner", SectionStyle());
            cfg.bannerEnabled = EditorGUILayout.Toggle("Banner Enabled", cfg.bannerEnabled);
            if (cfg.bannerEnabled)
            {
                cfg.androidBannerId = EditorGUILayout.TextField("Android Ad Unit", cfg.androidBannerId);
                cfg.iosBannerId     = EditorGUILayout.TextField("iOS Ad Unit",     cfg.iosBannerId);
                cfg.bannerPosition  = (LevelPlayBannerAnchor)EditorGUILayout.EnumPopup("Position", cfg.bannerPosition);
                cfg.bannerSize      = (LevelPlayBannerSizeOption)EditorGUILayout.EnumPopup("Size", cfg.bannerSize);
            }

            DrawSeparator(0.5f, 4f);
            GUILayout.Label("Interstitial", SectionStyle());
            cfg.interstitialEnabled = EditorGUILayout.Toggle("Interstitial Enabled", cfg.interstitialEnabled);
            if (cfg.interstitialEnabled)
            {
                cfg.androidInterstitialId = EditorGUILayout.TextField("Android Ad Unit", cfg.androidInterstitialId);
                cfg.iosInterstitialId     = EditorGUILayout.TextField("iOS Ad Unit",     cfg.iosInterstitialId);
            }

            DrawSeparator(0.5f, 4f);
            GUILayout.Label("Rewarded", SectionStyle());
            cfg.rewardedEnabled = EditorGUILayout.Toggle("Rewarded Enabled", cfg.rewardedEnabled);
            if (cfg.rewardedEnabled)
            {
                cfg.androidRewardedId = EditorGUILayout.TextField("Android Ad Unit", cfg.androidRewardedId);
                cfg.iosRewardedId     = EditorGUILayout.TextField("iOS Ad Unit",     cfg.iosRewardedId);
            }

            DrawSeparator(0.5f, 4f);
            cfg.useImpressionLevelRevenue = EditorGUILayout.Toggle(
                new GUIContent("Impression Level Revenue", "Report each impression through AdsManager.OnAdRevenuePaid (and OnImpressionRevenue)"),
                cfg.useImpressionLevelRevenue);

            if (EditorGUI.EndChangeCheck()) MarkDirty();
            EditorGUI.indentLevel--;
        }

        // ── Unity Ads ──────────────────────────────────────────────────────────
        private void DrawUnityAdsSection()
        {
            var cfg = _cfg.unityAds;
            GUILayout.Label("⚫  Unity Ads (direct)", HeaderStyle());
            GUILayout.Space(4);

            EditorGUI.indentLevel++;
            EditorGUI.BeginChangeCheck();

            GUILayout.Label("Game IDs (Unity Cloud → Monetization → Apps)", SectionStyle());
            cfg.androidGameId = EditorGUILayout.TextField("Android Game ID", cfg.androidGameId);
            cfg.iosGameId     = EditorGUILayout.TextField("iOS Game ID",     cfg.iosGameId);

            DrawSeparator(0.5f, 4f);
            GUILayout.Label("Banner", SectionStyle());
            cfg.bannerEnabled = EditorGUILayout.Toggle("Banner Enabled", cfg.bannerEnabled);
            if (cfg.bannerEnabled)
            {
                cfg.androidBannerId = EditorGUILayout.TextField("Android Placement", cfg.androidBannerId);
                cfg.iosBannerId     = EditorGUILayout.TextField("iOS Placement",     cfg.iosBannerId);
                cfg.bannerPosition  = (UnityAdsBannerAnchor)EditorGUILayout.EnumPopup("Position", cfg.bannerPosition);
            }

            DrawSeparator(0.5f, 4f);
            GUILayout.Label("Interstitial", SectionStyle());
            cfg.interstitialEnabled = EditorGUILayout.Toggle("Interstitial Enabled", cfg.interstitialEnabled);
            if (cfg.interstitialEnabled)
            {
                cfg.androidInterstitialId = EditorGUILayout.TextField("Android Placement", cfg.androidInterstitialId);
                cfg.iosInterstitialId     = EditorGUILayout.TextField("iOS Placement",     cfg.iosInterstitialId);
            }

            DrawSeparator(0.5f, 4f);
            GUILayout.Label("Rewarded", SectionStyle());
            cfg.rewardedEnabled = EditorGUILayout.Toggle("Rewarded Enabled", cfg.rewardedEnabled);
            if (cfg.rewardedEnabled)
            {
                cfg.androidRewardedId = EditorGUILayout.TextField("Android Placement", cfg.androidRewardedId);
                cfg.iosRewardedId     = EditorGUILayout.TextField("iOS Placement",     cfg.iosRewardedId);
            }

            if (EditorGUI.EndChangeCheck()) MarkDirty();
            EditorGUI.indentLevel--;
        }
    }
}
