using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace AdsIAPKit.Tests
{
    public class IAPConfigTests
    {
        private IAPConfig _config;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<IAPConfig>();
            _config.products.Add(new IAPProduct { id = "coins_small", rewardAmount = 100 });
            _config.products.Add(new IAPProduct { id = "remove_ads", rewardType = RewardType.RemoveAds, androidId = "android.remove_ads" });
        }

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(_config);

        [Test]
        public void GetProduct_ReturnsMatchingProduct()
        {
            Assert.AreEqual(100, _config.GetProduct("coins_small").rewardAmount);
        }

        [Test]
        public void GetProduct_ReturnsNullForUnknownId()
        {
            Assert.IsNull(_config.GetProduct("missing"));
        }

        [Test]
        public void StoreIds_FallBackToProductId()
        {
            var product = _config.GetProduct("coins_small");
            Assert.AreEqual("coins_small", product.GetAndroidId());
            Assert.AreEqual("coins_small", product.GetIOSId());
        }

        [Test]
        public void StoreIds_UsePlatformOverride()
        {
            var product = _config.GetProduct("remove_ads");
            Assert.AreEqual("android.remove_ads", product.GetAndroidId());
            Assert.AreEqual("remove_ads", product.GetIOSId());
        }
    }

    public class IAPCatalogValidationTests
    {
        private IAPConfig _config;

        [SetUp]
        public void SetUp() => _config = ScriptableObject.CreateInstance<IAPConfig>();

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(_config);

        private static IAPProduct Coins(string id) => new IAPProduct
        {
            id = id, displayName = "Coins", productType = IAPProductType.Consumable,
            rewardType = RewardType.Currency, rewardId = "coins", rewardAmount = 100
        };

        private bool HasError(string fragment) => _config.Validate().Exists(i =>
            i.Severity == IAPIssueSeverity.Error && i.Message.Contains(fragment));

        [Test]
        public void ValidCatalog_HasNoIssues()
        {
            _config.products.Add(Coins("game.coins_small"));
            _config.products.Add(new IAPProduct
            {
                id = "game.remove_ads", displayName = "Remove Ads",
                productType = IAPProductType.NonConsumable, rewardType = RewardType.RemoveAds
            });
            CollectionAssert.IsEmpty(_config.Validate());
        }

        [Test]
        public void DuplicateId_IsError()
        {
            _config.products.Add(Coins("game.coins"));
            _config.products.Add(Coins("game.coins"));
            Assert.IsTrue(HasError("used by another product"));
        }

        [Test]
        public void UppercaseGooglePlayId_IsError()
        {
            _config.products.Add(Coins("Game.Coins"));
            Assert.IsTrue(HasError("Google Play ID"));
        }

        [Test]
        public void ConsumableRemoveAds_IsError()
        {
            var product = Coins("game.remove_ads");
            product.rewardType = RewardType.RemoveAds;
            _config.products.Add(product);
            Assert.IsTrue(HasError("Remove Ads must be Non-Consumable"));
        }

        [Test]
        public void RemovesAds_TrueForRemoveAdsAndBundles()
        {
            var removeAds = new IAPProduct { rewardType = RewardType.RemoveAds };
            var pack = Coins("game.coins_big");
            Assert.IsTrue(removeAds.RemovesAds());
            Assert.IsFalse(pack.RemovesAds());
            pack.alsoRemovesAds = true;
            Assert.IsTrue(pack.RemovesAds());
        }

        [Test]
        public void ConsumableBundleWithNoAds_IsWarning()
        {
            var pack = Coins("game.coins_big");
            pack.alsoRemovesAds = true;
            _config.products.Add(pack);
            Assert.IsTrue(_config.Validate().Exists(i =>
                i.Severity == IAPIssueSeverity.Warning && i.Message.Contains("not restored after a reinstall")));
            Assert.IsFalse(_config.Validate().Exists(i => i.Severity == IAPIssueSeverity.Error));
        }

        [Test]
        public void ConsumableBundleWithNoAds_IsInfoWhenRemoveAdsIsSold()
        {
            var pack = Coins("game.coins_big");
            pack.alsoRemovesAds = true;
            var removeAds = Coins("game.remove_ads");
            removeAds.rewardType  = RewardType.RemoveAds;
            removeAds.productType = IAPProductType.NonConsumable;
            _config.products.Add(pack);
            _config.products.Add(removeAds);
            var issues = _config.Validate();
            Assert.IsTrue(issues.Exists(i => i.Severity == IAPIssueSeverity.Info && i.Message.Contains("lost on reinstall")));
            Assert.IsFalse(issues.Exists(i => i.Severity == IAPIssueSeverity.Warning && i.Message.Contains("reinstall")));
        }

        [Test]
        public void BonusAmount_AddsToTotalAndLabel()
        {
            var pack = Coins("game.coins_bonus");
            Assert.AreEqual(100, pack.GetTotalAmount());
            pack.bonusAmount = 50;
            Assert.AreEqual(150, pack.GetTotalAmount());
            StringAssert.Contains("+", pack.GetRewardLabel());
        }

        [Test]
        public void NegativeBonusAmount_IsError()
        {
            var pack = Coins("game.coins_bonus");
            pack.bonusAmount = -5;
            _config.products.Add(pack);
            Assert.IsTrue(HasError("Bonus amount cannot be negative"));
        }

        [Test]
        public void DisabledProduct_SkipsStoreChecks()
        {
            var product = Coins("Bad ID");
            product.isEnabled = false;
            _config.products.Add(product);
            CollectionAssert.IsEmpty(_config.Validate());
        }

        [Test]
        public void ShopProducts_SkipDisabledHiddenAndOtherCategories()
        {
            var coins  = Coins("a"); coins.category = "Coins";
            var hidden = Coins("b"); hidden.category = "Coins"; hidden.hideInShop = true;
            var off    = Coins("c"); off.category = "Coins"; off.isEnabled = false;
            var item   = Coins("d"); item.category = "Items";
            _config.products.AddRange(new[] { coins, hidden, off, item });

            CollectionAssert.AreEqual(new[] { coins }, _config.GetShopProducts("Coins"));
            CollectionAssert.AreEqual(new[] { coins, item }, _config.GetShopProducts());
        }

        [Test]
        public void Badge_FallsBackToBestValueWhenFeatured()
        {
            var product = Coins("a");
            Assert.AreEqual("", product.GetBadgeText());
            product.isFeatured = true;
            Assert.AreEqual("BEST VALUE", product.GetBadgeText());
            product.badge = "-50%";
            Assert.AreEqual("-50%", product.GetBadgeText());
        }
    }

    public class PackageInstallerTests
    {
        [Test]
        public void MergeScopedRegistries_AddsRegistryAndMissingScopes()
        {
            var manifest = (Dictionary<string, object>)Editor.MiniJson.Parse(
                "{ \"dependencies\": {}, \"scopedRegistries\": [ { \"name\": \"OpenUPM\", \"url\": \"https://package.openupm.com/\", \"scopes\": [ \"com.other\" ] } ] }");

            var changed = Editor.KitManifest.MergeScopedRegistries(manifest,
                new[] { Editor.KitPackages.OpenUpmGoogle, new Editor.KitRegistry("Example", "https://registry.example.com/", "com.example") });

            Assert.IsTrue(changed);
            var registries = (List<object>)manifest["scopedRegistries"];
            Assert.AreEqual(2, registries.Count, "the OpenUPM URL with a trailing slash is the same registry");
            var openUpmScopes = (List<object>)((Dictionary<string, object>)registries[0])["scopes"];
            CollectionAssert.AreEqual(new object[] { "com.other", "com.google" }, openUpmScopes);

            Assert.IsFalse(Editor.KitManifest.MergeScopedRegistries(manifest,
                new[] { Editor.KitPackages.OpenUpmGoogle }), "a second merge changes nothing");
        }

        [Test]
        public void MiniJson_RoundTripsManifest()
        {
            const string json = "{\n  \"dependencies\": {\n    \"com.unity.ugui\": \"2.5.0\"\n  },\n  \"testables\": [],\n  \"n\": 3,\n  \"s\": \"a\\\"b\"\n}";
            Assert.AreEqual(json, Editor.MiniJson.Serialize(Editor.MiniJson.Parse(json)));
        }

        [Test]
        public void ParseCsv_HandlesQuotesCommasAndLineBreaks()
        {
            var rows = Editor.IAPTab.ParseCsv("ID,Description\r\ncoins,\"Big, \"\"shiny\"\"\npack\"\n");
            Assert.AreEqual(2, rows.Count);
            CollectionAssert.AreEqual(new[] { "coins", "Big, \"shiny\"\npack" }, rows[1]);
        }
    }

    public class AdsConfigTests
    {
        [Test]
        public void NewConfig_IsSafeByDefault()
        {
            var config = ScriptableObject.CreateInstance<AdsConfig>();
            try
            {
                Assert.AreEqual(AdsProviderType.None, config.activeProvider);
                Assert.IsTrue(config.enableTestMode);
                Assert.IsTrue(config.adMob.adaptiveFallbackToStandard);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        // AdsConfig assets store these numbers; changing one silently switches a game's provider or banner size.
        [Test]
        public void SavedEnumValues_NeverChange()
        {
            Assert.AreEqual(0, (int)AdsProviderType.None);
            Assert.AreEqual(1, (int)AdsProviderType.AdMob);
            Assert.AreEqual(3, (int)AdsProviderType.LevelPlay);
            Assert.AreEqual(5, (int)AdsProviderType.UnityAds); // 2 is retired: old configs holding it must stay "None"
            Assert.AreEqual(0, (int)LevelPlayBannerSizeOption.Banner);
            Assert.AreEqual(1, (int)LevelPlayBannerSizeOption.MediumRectangle);
            Assert.AreEqual(2, (int)LevelPlayBannerSizeOption.Adaptive);
            Assert.AreEqual(3, (int)LevelPlayBannerSizeOption.Large);
        }

        [Test]
        public void Mediation_AdMobOffersLevelPlayAndMeta_LevelPlayUsesNetworkManager()
        {
            var adapters = Editor.KitPackages.AdaptersFor(AdsProviderType.AdMob);
            CollectionAssert.AreEqual(
                new[] { "com.google.ads.mobile.mediation.ironsource", "com.google.ads.mobile.mediation.metaaudiencenetwork" },
                System.Linq.Enumerable.ToArray(System.Linq.Enumerable.SelectMany(adapters, a => a.PackageIds)));
            Assert.IsNull(Editor.KitPackages.AdaptersFor(AdsProviderType.LevelPlay));
            Assert.AreEqual("com.unity.services.levelplay", Editor.KitPackages.ForProvider(AdsProviderType.LevelPlay).Id);
        }

        [Test]
        public void UnityAds_UsesAdvertisementLegacyPackageAndDefine()
        {
            var package = Editor.KitPackages.ForProvider(AdsProviderType.UnityAds);
            Assert.AreEqual("com.unity.ads", package.Id);
            Assert.AreEqual("UNITY_ADS_ENABLED", package.RequiredDefine);
            Assert.IsNull(Editor.KitPackages.AdaptersFor(AdsProviderType.UnityAds));
        }
    }

    public class AdMobBannerFallbackTests
    {
        [TestCase(AdMobBannerSize.Adaptive, true)]
        [TestCase(AdMobBannerSize.SmartBanner, true)]
        [TestCase(AdMobBannerSize.Banner, false)]
        [TestCase(AdMobBannerSize.MediumRectangle, false)]
        public void IsAdaptiveSize(AdMobBannerSize size, bool expected)
        {
            Assert.AreEqual(expected, AdMobProvider.IsAdaptiveSize(size));
        }

        [Test]
        public void EffectiveSize_IsConfiguredSize_BeforeAnyFailure()
        {
            Assert.AreEqual(AdMobBannerSize.Adaptive, AdMobProvider.EffectiveBannerSize(AdMobBannerSize.Adaptive, false));
        }

        [Test]
        public void EffectiveSize_IsStandardBanner_WhileFallingBack()
        {
            Assert.AreEqual(AdMobBannerSize.Banner, AdMobProvider.EffectiveBannerSize(AdMobBannerSize.Adaptive, true));
            Assert.AreEqual(AdMobBannerSize.Banner, AdMobProvider.EffectiveBannerSize(AdMobBannerSize.SmartBanner, true));
        }

        [Test]
        public void EffectiveSize_LeavesFixedSizesAlone()
        {
            Assert.AreEqual(AdMobBannerSize.MediumRectangle, AdMobProvider.EffectiveBannerSize(AdMobBannerSize.MediumRectangle, true));
        }

        [Test]
        public void FirstAdaptiveFailure_FallsBack()
        {
            var settings = new AdMobSettings { bannerSize = AdMobBannerSize.Adaptive };
            Assert.IsTrue(AdMobProvider.ShouldFallBackToStandard(settings, false));
        }

        [Test]
        public void StandardFailureDuringFallback_DoesNotFallBackAgain()
        {
            var settings = new AdMobSettings { bannerSize = AdMobBannerSize.Adaptive };
            Assert.IsFalse(AdMobProvider.ShouldFallBackToStandard(settings, true));
        }

        [Test]
        public void FixedSizeFailure_DoesNotFallBack()
        {
            var settings = new AdMobSettings { bannerSize = AdMobBannerSize.Banner };
            Assert.IsFalse(AdMobProvider.ShouldFallBackToStandard(settings, false));
        }

        [Test]
        public void DisabledOption_DoesNotFallBack()
        {
            var settings = new AdMobSettings { bannerSize = AdMobBannerSize.Adaptive, adaptiveFallbackToStandard = false };
            Assert.IsFalse(AdMobProvider.ShouldFallBackToStandard(settings, false));
        }
    }

    public class UmpConsentTests
    {
        [TestCase(1, "1111111111", true)]
        [TestCase(1, "1",          true)]
        [TestCase(1, "0111111111", false)] // purpose 1 (store/access on device) refused
        [TestCase(1, "0",          false)]
        public void GdprApplies_ConsentFollowsPurposeOne(int gdprApplies, string purposes, bool expected)
        {
            Assert.AreEqual(expected, UmpConsent.GdprConsentFromTcf(gdprApplies, purposes));
        }

        [TestCase(0,  "1111111111")] // outside the EEA/UK
        [TestCase(-1, "1111111111")] // nothing stored
        [TestCase(1,  "")]           // GDPR applies but the user has not answered
        [TestCase(1,  null)]
        public void NoChoiceToPass_ReturnsNull(int gdprApplies, string purposes)
        {
            Assert.IsNull(UmpConsent.GdprConsentFromTcf(gdprApplies, purposes));
        }

        [Test]
        public void TcfConsent_IsNullInTheEditor()
        {
            Assert.IsNull(UmpConsent.GetGdprConsent());
        }

        [Test]
        public void LevelPlay_WithoutConsentEnabled_HasNoPrivacyOptions_AndClosesAtOnce()
        {
            var provider = new LevelPlayProvider();
            var closed = false;
            provider.ShowPrivacyOptions(() => closed = true);
            Assert.IsFalse(provider.IsPrivacyOptionsRequired);
            Assert.IsTrue(closed);
        }
    }

    public class LevelPlayBannerHeightTests
    {
        [Test]
        public void UsesTheLoadedSize_WhenAdaptiveFellBackToStandard()
        {
            Assert.AreEqual(50f, LevelPlayProvider.BannerHeightDp(50, 62, 50f));
        }

        [Test]
        public void UsesTheRequestedSize_WhenTheLoadedSizeIsUnknown()
        {
            Assert.AreEqual(62f, LevelPlayProvider.BannerHeightDp(0, 62, 50f));
        }

        [Test]
        public void UsesTheStandardHeight_WhenNoSizeIsKnown()
        {
            Assert.AreEqual(90f, LevelPlayProvider.BannerHeightDp(0, 0, 90f));
        }
    }

    public class AdsStartGateTests
    {
        private List<string> _steps;
        private bool _attNeeded;
        private Action _attAnswer;

        [SetUp]
        public void SetUp()
        {
            _steps = new List<string>();
            _attNeeded = true;
            _attAnswer = null;
        }

        private AdsStartGate CreateGate() => new AdsStartGate(
            () => _attNeeded,
            done => { _steps.Add("att"); _attAnswer = () => { _attNeeded = false; done(); }; },
            () => _steps.Add("sdk"));

        [Test]
        public void WithConsent_AsksAttAfterTheForm_ThenStartsSdk()
        {
            var gate = CreateGate();
            gate.OnConsent(true);   // update and form done
            CollectionAssert.AreEqual(new[] { "att" }, _steps, "SDK must wait for the ATT answer");

            _attAnswer();
            CollectionAssert.AreEqual(new[] { "att", "sdk" }, _steps);
        }

        [Test]
        public void EarlyConsentReport_WaitsForTheFormBeforeAtt()
        {
            var gate = CreateGate();
            gate.OnConsent(false);  // consent from an earlier session
            CollectionAssert.IsEmpty(_steps);

            gate.OnConsent(true);
            _attAnswer();
            CollectionAssert.AreEqual(new[] { "att", "sdk" }, _steps);
        }

        [Test]
        public void AttIsRequestedAtMostOnce()
        {
            var gate = CreateGate();
            gate.OnConsent(true);
            gate.OnConsent(true);
            CollectionAssert.AreEqual(new[] { "att" }, _steps);

            _attAnswer();
            gate.OnConsent(true);   // later consent changes still reach the SDK start
            CollectionAssert.AreEqual(new[] { "att", "sdk", "sdk" }, _steps);
        }

        [Test]
        public void AttAlreadyAnswered_StartsSdkOnEarlyReport()
        {
            _attNeeded = false;
            var gate = CreateGate();
            gate.OnConsent(false);
            CollectionAssert.AreEqual(new[] { "sdk" }, _steps);
        }

        [Test]
        public void WithoutConsent_AsksAttBeforeSdk()
        {
            var gate = CreateGate();
            gate.OnConsent(true);   // what AdsStartGate.Run does when GDPR Consent is off
            CollectionAssert.AreEqual(new[] { "att" }, _steps);
            _attAnswer();
            CollectionAssert.AreEqual(new[] { "att", "sdk" }, _steps);
        }

        [Test]
        public void InTheEditor_NoAttRequest_SdkStartsAtOnce()
        {
            var config = ScriptableObject.CreateInstance<AdsConfig>();
            try
            {
                config.enableATT = true;
                Assert.IsFalse(AttTracking.IsRequestNeeded(config));
                var started = 0;
                AdsStartGate.Run(config, () => started++);
                Assert.AreEqual(1, started);
            }
            finally { UnityEngine.Object.DestroyImmediate(config); }
        }
    }

    public class RetryBackoffTests
    {
        [Test]
        public void Delay_DoublesThenStopsAtMax()
        {
            var backoff = new RetryBackoff();
            var delays = new List<float>();
            for (var i = 0; i < 7; i++) delays.Add(backoff.NextDelay());
            CollectionAssert.AreEqual(new[] { 30f, 60f, 120f, 240f, 300f, 300f, 300f }, delays);
        }

        [Test]
        public void Reset_StartsAgainAtFirstDelay()
        {
            var backoff = new RetryBackoff();
            backoff.NextDelay();
            backoff.NextDelay();
            backoff.Reset();
            Assert.AreEqual(RetryBackoff.FirstDelay, backoff.NextDelay());
        }
    }

    public class RemoveAdsTests
    {
        private const System.Reflection.BindingFlags StaticPrivate =
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;

        private bool _hadKey;
        private int  _savedValue;

        // Clears the cached state and handlers, as entering play mode does.
        private static void ResetStatics()
        {
            typeof(AdsManager).GetMethod("ResetStatics", StaticPrivate).Invoke(null, null);
            typeof(IAPManager).GetMethod("ResetStatics", StaticPrivate).Invoke(null, null);
        }

        [SetUp]
        public void SetUp()
        {
            _hadKey = PlayerPrefs.HasKey(AdsManager.AdsRemovedKey);
            _savedValue = PlayerPrefs.GetInt(AdsManager.AdsRemovedKey, 0);
            PlayerPrefs.SetInt(AdsManager.AdsRemovedKey, 0);
            ResetStatics();
        }

        [TearDown]
        public void TearDown()
        {
            if (_hadKey) PlayerPrefs.SetInt(AdsManager.AdsRemovedKey, _savedValue);
            else PlayerPrefs.DeleteKey(AdsManager.AdsRemovedKey);
            ResetStatics();
        }

        private static IAPProduct Product(IAPProductType type, RewardType reward, bool alsoRemovesAds = false) =>
            new IAPProduct { id = "test.product", productType = type, rewardType = reward, alsoRemovesAds = alsoRemovesAds };

        [Test]
        public void SetAdsRemoved_SavesAndRaisesEvent()
        {
            var raised = 0;
            AdsManager.OnAdsRemovedChanged += () => raised++;

            AdsManager.SetAdsRemoved(true);
            Assert.IsTrue(AdsManager.AdsRemoved);
            Assert.AreEqual(1, PlayerPrefs.GetInt(AdsManager.AdsRemovedKey));
            Assert.AreEqual(1, raised);

            AdsManager.SetAdsRemoved(true);   // no change, no event
            Assert.AreEqual(1, raised);

            AdsManager.SetAdsRemoved(false);
            Assert.IsFalse(AdsManager.AdsRemoved);
            Assert.AreEqual(2, raised);
        }

        [Test]
        public void RemoveAds_IsGrantedWithoutPurchaseHandler()
        {
            var product = Product(IAPProductType.NonConsumable, RewardType.RemoveAds);
            Assert.IsTrue(IAPManager.GrantProduct(product.id, product));
            Assert.IsTrue(AdsManager.AdsRemoved);
        }

        [Test]
        public void BundleWithNoAds_RemovesAdsOnlyOnceHandlerGrantsIt()
        {
            var product = Product(IAPProductType.Consumable, RewardType.Currency, alsoRemovesAds: true);

            IAPManager.PurchaseHandler = _ => false;
            Assert.IsFalse(IAPManager.GrantProduct(product.id, product));
            Assert.IsFalse(AdsManager.AdsRemoved);

            IAPManager.PurchaseHandler = _ => true;
            Assert.IsTrue(IAPManager.GrantProduct(product.id, product));
            Assert.IsTrue(AdsManager.AdsRemoved);
        }

        [Test]
        public void CoinPack_WithoutHandler_IsNotGranted()
        {
            var product = Product(IAPProductType.Consumable, RewardType.Currency);
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("No PurchaseHandler"));
            Assert.IsFalse(IAPManager.GrantProduct(product.id, product));
            Assert.IsFalse(AdsManager.AdsRemoved);
        }

        [Test]
        public void Subscription_DoesNotRemoveAds()
        {
            var product = Product(IAPProductType.Subscription, RewardType.Custom, alsoRemovesAds: true);
            IAPManager.PurchaseHandler = _ => true;
            Assert.IsTrue(IAPManager.GrantProduct(product.id, product));
            Assert.IsFalse(AdsManager.AdsRemoved);
        }

        [Test]
        public void SubscriptionThatRemovesAds_IsWarning()
        {
            var config = ScriptableObject.CreateInstance<IAPConfig>();
            try
            {
                var product = Product(IAPProductType.Subscription, RewardType.Custom, alsoRemovesAds: true);
                product.id = "com.game.vip";
                config.products.Add(product);
                Assert.IsTrue(config.Validate().Exists(i =>
                    i.Severity == IAPIssueSeverity.Warning && i.Message.Contains("subscription")));
            }
            finally { UnityEngine.Object.DestroyImmediate(config); }
        }
    }

    public class InterstitialLimiterTests
    {
        private static InterstitialLimiter Limiter(float between = 0f, float first = 0f, int every = 1, int max = 0, bool rewardedRestarts = false) =>
            new InterstitialLimiter(new InterstitialLimits
            {
                minSecondsBetween = between, noAdsForFirstSeconds = first, showEveryNthCall = every,
                maxPerSession = max, rewardedRestartsTimer = rewardedRestarts
            });

        // Calls RegisterCall and, when allowed, shows and closes an ad at the same time.
        private static bool Call(InterstitialLimiter limiter, float now)
        {
            if (!limiter.RegisterCall(now, out _)) return false;
            limiter.OnShown();
            limiter.OnAdFinished(now);
            return true;
        }

        [Test]
        public void Defaults_AllowEveryCall()
        {
            var limiter = new InterstitialLimiter(new InterstitialLimits());
            for (var i = 0; i < 5; i++) Assert.IsTrue(Call(limiter, i));
        }

        [Test]
        public void NullLimits_AllowEveryCall()
        {
            var limiter = new InterstitialLimiter(null);
            Assert.IsTrue(Call(limiter, 0f));
            Assert.IsTrue(Call(limiter, 0f));
        }

        [Test]
        public void MinSecondsBetween_CountsFromWhenTheAdClosed()
        {
            var limiter = Limiter(between: 60f);
            Assert.IsTrue(Call(limiter, 100f));
            Assert.IsFalse(Call(limiter, 159f));
            Assert.IsTrue(Call(limiter, 160f));
        }

        [Test]
        public void NoAdsForFirstSeconds_BlocksEarlyCalls()
        {
            var limiter = Limiter(first: 90f);
            Assert.IsFalse(limiter.RegisterCall(30f, out var reason));
            StringAssert.Contains("first 90s", reason);
            Assert.IsTrue(Call(limiter, 90f));
        }

        [Test]
        public void ShowEveryNthCall_ShowsOnTheNthCall()
        {
            var limiter = Limiter(every: 3);
            var shown = new List<bool>();
            for (var i = 0; i < 6; i++) shown.Add(Call(limiter, i));
            CollectionAssert.AreEqual(new[] { false, false, true, false, false, true }, shown);
        }

        [Test]
        public void ShowEveryNthCall_KeepsTheTurnWhenTheAdWasNotShown()
        {
            var limiter = Limiter(every: 2);
            Assert.IsFalse(limiter.RegisterCall(0f, out _));
            Assert.IsTrue(limiter.RegisterCall(1f, out _));   // allowed, but no ad was ready: OnShown not called
            Assert.IsTrue(limiter.RegisterCall(2f, out _));   // so the next call may show one
        }

        [Test]
        public void MaxPerSession_StopsAfterTheCap()
        {
            var limiter = Limiter(max: 2);
            Assert.IsTrue(Call(limiter, 0f));
            Assert.IsTrue(Call(limiter, 1f));
            Assert.IsFalse(Call(limiter, 2f));
            Assert.AreEqual(2, limiter.ShownThisSession);
        }

        [Test]
        public void RewardedRestartsTimer_OnlyWhenTurnedOn()
        {
            var off = Limiter(between: 60f);
            off.OnRewardedFinished(100f);
            Assert.IsTrue(off.RegisterCall(110f, out _));

            var on = Limiter(between: 60f, rewardedRestarts: true);
            on.OnRewardedFinished(100f);
            Assert.IsFalse(on.RegisterCall(110f, out _));
            Assert.IsTrue(on.RegisterCall(160f, out _));
        }

        [Test]
        public void WouldAllow_DoesNotCountACall()
        {
            var limiter = Limiter(every: 2);
            Assert.IsFalse(limiter.WouldAllow(0f));
            Assert.IsFalse(limiter.WouldAllow(0f));
            Assert.IsFalse(limiter.RegisterCall(0f, out _));
            Assert.IsTrue(limiter.WouldAllow(0f));
        }

        [Test]
        public void NewConfig_HasNoInterstitialLimits()
        {
            var config = ScriptableObject.CreateInstance<AdsConfig>();
            try
            {
                var limits = config.interstitialLimits;
                Assert.AreEqual(0f, limits.minSecondsBetween);
                Assert.AreEqual(0f, limits.noAdsForFirstSeconds);
                Assert.AreEqual(1, limits.showEveryNthCall);
                Assert.AreEqual(0, limits.maxPerSession);
                Assert.IsFalse(limits.rewardedRestartsTimer);
            }
            finally { UnityEngine.Object.DestroyImmediate(config); }
        }
    }

    public class AppOpenRulesTests
    {
        private static string Block(AppOpenSettings settings, double away = 60, bool skip = false,
                                    bool adOpen = false, double sinceOwnAd = 1000, bool purchase = false) =>
            AppOpenRules.ResumeBlock(settings, away, skip, adOpen, sinceOwnAd, purchase);

        [Test]
        public void Defaults_ShowOnAnyReturn()
        {
            Assert.IsNull(Block(new AppOpenSettings(), away: 1));
        }

        [Test]
        public void ShowOnResumeOff_Blocks()
        {
            Assert.IsNotNull(Block(new AppOpenSettings { showOnResume = false }));
        }

        [Test]
        public void SkipNextAppOpen_Blocks()
        {
            Assert.IsNotNull(Block(new AppOpenSettings(), skip: true));
        }

        [Test]
        public void ReturningFromOwnAd_Blocks()
        {
            Assert.IsNotNull(Block(new AppOpenSettings(), adOpen: true));
            Assert.IsNotNull(Block(new AppOpenSettings(), sinceOwnAd: 0.5));
            Assert.IsNull(Block(new AppOpenSettings(), sinceOwnAd: AppOpenRules.AfterOwnAdSeconds));
        }

        [Test]
        public void PurchaseInProgress_Blocks()
        {
            Assert.IsNotNull(Block(new AppOpenSettings(), purchase: true));
        }

        [Test]
        public void MinSecondsInBackground_Blocks_ShortTrips()
        {
            var settings = new AppOpenSettings { minSecondsInBackground = 30 };
            Assert.IsNotNull(Block(settings, away: 29));
            Assert.IsNull(Block(settings, away: 30));
        }

        [Test]
        public void NewConfig_HasAppOpenOff()
        {
            var config = ScriptableObject.CreateInstance<AdsConfig>();
            try
            {
                Assert.IsFalse(config.adMob.appOpenEnabled);
                Assert.IsTrue(config.appOpen.showOnResume);
                Assert.IsFalse(config.appOpen.showOnColdStart);
            }
            finally { UnityEngine.Object.DestroyImmediate(config); }
        }
    }

    public class AdRevenueTests
    {
        [TearDown]
        public void TearDown() =>
            typeof(AdsManager).GetMethod("ResetStatics",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, null);

        [TestCase("banner", AdFormat.Banner)]
        [TestCase("Interstitial", AdFormat.Interstitial)]
        [TestCase("rewarded_video", AdFormat.Rewarded)]
        [TestCase("Rewarded", AdFormat.Rewarded)]
        [TestCase("app_open", AdFormat.AppOpen)]
        [TestCase("", AdFormat.Unknown)]
        [TestCase(null, AdFormat.Unknown)]
        public void ParseFormat_ReadsNetworkNames(string name, AdFormat expected)
        {
            Assert.AreEqual(expected, AdRevenueInfo.ParseFormat(name));
        }

        [Test]
        public void Info_FillsDefaultsForMissingFields()
        {
            var info = new AdRevenueInfo(double.NaN, null, AdRevenuePrecision.Unknown, AdFormat.Rewarded, "LevelPlay", "", "");
            Assert.AreEqual(0d, info.Revenue);
            Assert.AreEqual("USD", info.Currency);
            Assert.IsNull(info.AdSource);
            Assert.IsNull(info.AdUnitId);
            Assert.AreEqual("rewarded", info.FormatName);
        }

        [Test]
        public void FirebaseParameters_UseAdImpressionNames()
        {
            var info = new AdRevenueInfo(0.0015, "EUR", AdRevenuePrecision.Precise, AdFormat.AppOpen,
                                         "AdMob", "Meta Audience Network", "ca-app-pub-1/2", "meta-bidding");
            var parameters = FirebaseAdRevenue.BuildParameters(info);
            var byName = new Dictionary<string, object>();
            foreach (var (name, value) in parameters) byName[name] = value;

            Assert.AreEqual("AdMob", byName["ad_platform"]);
            Assert.AreEqual("Meta Audience Network", byName["ad_source"]);
            Assert.AreEqual("app_open", byName["ad_format"]);
            Assert.AreEqual("meta-bidding", byName["ad_unit_name"]);
            Assert.AreEqual("EUR", byName["currency"]);
            Assert.AreEqual(0.0015, byName["value"]);
        }

        [Test]
        public void FirebaseParameters_FallBackWhenNetworkSaysNothing()
        {
            var info = new AdRevenueInfo(0.01, "USD", AdRevenuePrecision.Unknown, AdFormat.Banner, "LevelPlay", null, "unit-1");
            var byName = new Dictionary<string, object>();
            foreach (var (name, value) in FirebaseAdRevenue.BuildParameters(info)) byName[name] = value;
            Assert.AreEqual("LevelPlay", byName["ad_source"]);
            Assert.AreEqual("unit-1", byName["ad_unit_name"]);
        }

        [Test]
        public void RaiseAdRevenue_RaisesBothEvents()
        {
            AdRevenueInfo received = null;
            double revenue = -1;
            AdsManager.OnAdRevenuePaid += info => received = info;
            AdsManager.OnImpressionRevenue += value => revenue = value;

            var paid = new AdRevenueInfo(0.002, "USD", AdRevenuePrecision.Estimated, AdFormat.Interstitial, "AdMob");
            AdsManager.RaiseAdRevenue(paid);

            Assert.AreSame(paid, received);
            Assert.AreEqual(0.002, revenue);
        }
    }

    public class KitDefineSymbolTests
    {
        private const string Symbol = Editor.KitDefineSymbol.Symbol;

        private static string[] With(bool on, params string[] defines) =>
            Editor.KitDefineSymbol.WithSymbol(defines, Symbol, on);

        [Test]
        public void Symbol_IsAdsIapKit() => Assert.AreEqual("ADS_IAP_KIT", Symbol);

        [Test]
        public void On_AddsTheSymbolOnceAtTheEnd()
        {
            CollectionAssert.AreEqual(new[] { "A", "B", Symbol }, With(true, "A", "B"));
            CollectionAssert.AreEqual(new[] { "A", Symbol }, With(true, "A", Symbol, Symbol));
        }

        [Test]
        public void On_KeepsTheSymbolWhereItAlreadyIs()
        {
            CollectionAssert.AreEqual(new[] { "A", Symbol, "B" }, With(true, "A", Symbol, "B"));
        }

        [Test]
        public void Off_RemovesOnlyTheSymbol()
        {
            CollectionAssert.AreEqual(new[] { "A", "B" }, With(false, "A", Symbol, "B"));
            CollectionAssert.AreEqual(new[] { "A" }, With(false, "A"));
        }

        [Test]
        public void TrimsAndDropsEmptyAndDuplicateEntries()
        {
            CollectionAssert.AreEqual(new[] { "A", "B", Symbol }, With(true, " A ", "", null, "B", "A"));
            CollectionAssert.AreEqual(new[] { Symbol }, With(true, null));
        }

        [Test]
        public void CoversAndroidIosAndStandalone()
        {
            CollectionAssert.AreEquivalent(
                new[] { UnityEditor.Build.NamedBuildTarget.Android, UnityEditor.Build.NamedBuildTarget.iOS,
                        UnityEditor.Build.NamedBuildTarget.Standalone },
                Editor.KitDefineSymbol.Targets);
        }

        [Test]
        public void PackageName_MatchesTheInstalledPackage()
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(Editor.KitDefineSymbol).Assembly);
            if (package == null) Assert.Ignore("The kit is not installed as a package here.");
            Assert.AreEqual(package.name, Editor.KitDefineSymbol.PackageName);
        }
    }
}
