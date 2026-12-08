# Changelog

All notable changes to this package are documented here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the package uses [Semantic Versioning](https://semver.org/).

## [2.6.1] - 2026-12-08

### Fixed
- Unity IAP no longer logs "Connect called without a callback defined" warnings when the kit starts purchases: the kit now listens for the store connecting and disconnecting (a disconnect is logged with the store's message) and for a confirmed purchase.

## [2.6.0] - 2026-12-08

### Added
- The kit sets the scripting define `ADS_IAP_KIT` for Android, iOS and Standalone when it loads, and removes it just before its package is removed, so game code can wrap kit calls in `#if ADS_IAP_KIT`. The other PuzzleCraft kits use `PLAYER_KIT`, `FIREBASE_KIT` and `NOTIFICATIONS_KIT` the same way.

## [2.5.0] - 2026-12-07

### Added
- **Full ad revenue data:** `AdsManager.OnAdRevenuePaid(AdRevenueInfo)` fires for every paid impression with revenue, currency, precision, ad format, ad platform, the network that served the ad, the ad unit ID and the ad unit name. AdMob fills every field from `AdValue` and the loaded adapter's response info; LevelPlay fills revenue (USD), network, format and instance name. `OnImpressionRevenue(double)` still fires.
- **Log Ad Revenue To Firebase** in the Ads tab's General Settings logs each impression to Firebase Analytics as `ad_impression` (`ad_platform`, `ad_source`, `ad_format`, `ad_unit_name`, `currency`, `value`). Firebase is found by reflection, so the kit needs no reference to it. Off by default; the Ads tab warns about double counting when AdMob is linked to Firebase.

## [2.4.0] - 2026-12-07

### Added
- **App Open ads** with AdMob: **App Open Enabled** and unit IDs in the AdMob section, with Google's test units in Test Mode. They show when the player returns from the background (**Show On Return**, with **Min Seconds Away**) and optionally when the game starts (**Show On Start**, waiting up to **Start Wait**). Returns from the kit's own ads, store purchases, Restore Purchases and the privacy form are left out, and `SkipNextAppOpen()` leaves out the next one. They follow Remove Ads, restart the interstitial timer, and are reloaded after 4 hours. `ShowAppOpen(onClosed)`, `IsAppOpenReady()` and `OnAppOpenClosed` are public. LevelPlay and Unity Ads skip App Open ads.
- `IAppOpenAdsProvider` for networks that can show App Open ads.
- **Interstitial Limits** in the Ads tab's General Settings: Seconds Between Ads, No Ads For First (s), Show Every Nth Call, Max Per Session, and Rewarded Restarts Timer. `ShowInterstitial` then shows an ad only when the limits allow it, and otherwise runs its callback at once. All are off by default, so games that upgrade behave as before.
- `ShowInterstitial(onClosed, ignoreLimits)` skips the limits, `IsInterstitialAllowed()` says whether the next call would show an ad, and `InterstitialsShownThisSession` counts them.
- **Remove Ads is built in.** When a product that removes ads (Reward Type **Remove Ads**, or **Also Removes Ads** ticked) is granted or restored, `AdsManager.AdsRemoved` turns on and is saved in PlayerPrefs. `ShowBanner()` then does nothing and removes a banner on screen, `ShowInterstitial()` runs its callback at once, interstitials stop preloading, and rewarded ads keep working. `AdsManager.SetAdsRemoved(bool)` and `OnAdsRemovedChanged` are public for other ways of removing ads and for UI.
- A Remove Ads product is granted without a `PurchaseHandler`. Bundles still need the handler to grant their coins; the kit removes the ads once it returns `true`.
- A Remove Ads bought with an earlier version (marked owned by `IAPManager`) carries over on the first launch.
- The Ads tab shows whether Remove Ads is owned in the Editor, with a **Reset** button to test buying it again.
- The catalog check warns about a subscription that removes ads: the kit does not track expiry, so it never turns ads off for a subscription.

### Changed
- An ad that fails to load is retried after 30 seconds, then 60, 120 and 240, and then every 5 minutes, instead of every 30 seconds. The wait goes back to 30 seconds once a load succeeds.
- `IAPManager.IsPurchaseInProgress` now also counts purchases started without a callback.
- Calling `IAPManager.Purchase` again for a product whose purchase is still waiting for the store no longer replaces the first callback. The second call gets `false` with `IAPManager.PurchaseInProgressMessage`, and the first caller still gets the result.
- Without Unity IAP, `RestorePurchases()` logs that `com.unity.purchasing` is needed, instead of "Restore only needed on iOS". In the Editor it raises `OnRestoreSuccess`, and in a build `OnRestoreFailed`, so a shop waiting for the result does not hang.

### Removed
- AdMob's **Rewarded Interstitial** settings (`rewardedInterstitialEnabled` and its ad unit IDs). No code ever loaded or showed that ad.
- `AdMobSettings.enabled` and `LevelPlaySettings.enabled`. Nothing has read them since their checkboxes were removed in 2.3.1.

## [2.3.3] - 2026-12-07

### Changed
- **Test Mode** in the Ads tab is the only test switch. AdMob's **Use Google Test IDs** and LevelPlay's **Enable Test Suite** checkboxes are gone, with the `AdMobSettings.useTestIds` and `LevelPlaySettings.enableTestSuite` fields. With Test Mode on, AdMob always uses Google's test ad units and LevelPlay turns on its Test Suite, which `OpenAdDebugger()` opens. With Test Mode off, the LevelPlay Test Suite no longer opens.

## [2.3.2] - 2026-12-07

### Changed
- Unity Ads follows the general **Test Mode** in the Ads tab. Its own **Unity Ads Test Mode** checkbox and the `UnityAdsSettings.testMode` field are gone, so turning Test Mode off for release now turns off Unity's test ads too. A project that had the two switches set differently now gets what **Test Mode** says.

## [2.3.1] - 2026-12-07

### Changed
- The setup window's Ads tab shows only the settings of the provider picked in **Active Provider**, below the general, mediation and privacy settings. The other providers' sections, the **Set as Active Provider** buttons, and the unused **Enable AdMob** and **Enable LevelPlay** checkboxes are gone. Settings already saved for other providers are kept.

## [2.3.0] - 2026-12-06

### Added
- **Unity Ads** is back as a direct provider (`AdsProviderType.UnityAds`), through the Advertisement Legacy package (`com.unity.ads` 4.0 or newer, detected as `UNITY_ADS_ENABLED`). It shows banner (320x50), interstitial and rewarded ads with no mediation. It is stored as a new value (5), so a config saved with the 2.0.0-era Unity Ads value (2) still loads as no provider. On iOS it asks for App Tracking Transparency before Unity Ads starts, like the other providers. Unity recommends LevelPlay for new games, since direct Unity Ads can earn less from April 2026.
- **Unity Ads (direct)** section in the setup window's Ads tab: Game IDs, Unity Ads test mode, placement IDs per format, banner position and **Set as Active Provider**.
- Setup Guide and README: how to get the LevelPlay app key and ad units, set up Unity Ads, AdMob and Meta as LevelPlay networks (manual Unity Ads steps, since bidder auto-setup does not work on the new Unity dashboard), register test devices, and fix an ad-blocking DNS.

### Notes
- ironSource Ads stopped serving its own ads on 30 April 2026. With LevelPlay, set up Unity Ads under **Setup → Networks**, or fill rates stay low.
- The Unity Ads provider does not use GDPR Consent (UMP), `ShowPrivacyOptions()`, `OpenAdDebugger()` or `OnImpressionRevenue` yet.

## [2.2.0] - 2026-12-05

### Changed
- **iOS App Tracking Transparency now comes after UMP consent**, in the order Google recommends: UMP consent form (with its IDFA explainer) → ATT prompt → ads SDK start. Before, the ATT prompt was shown when `AdsManager` started, ahead of the consent form. With GDPR Consent on, the ATT prompt is asked once the consent update and form are done, at most once per launch, and only while the player has not answered it. With GDPR Consent off, the ATT prompt still comes before the provider starts.
- The ads SDK (AdMob or LevelPlay) now waits for the ATT answer before it starts and requests its first ads. The kit polls the ATT status, since the binding has no callback, and starts anyway after 30 seconds (`AttTracking.AnswerTimeoutSeconds`). A returning player whose ATT answer is stored starts ads at once, as before.
- No change on Android or in the Editor.

### Fixed
- LevelPlay with the **Adaptive** banner size now reserves the height of the banner that actually loaded. When the winning network has no adaptive support, LevelPlay serves a standard banner (50 dp, or 90 dp on tablets), but the kit reported the taller adaptive height, so `BannerSafeArea` left an empty gap above it. The height now comes from the ad info LevelPlay passes on load.

### Added
- `AttTracking.IsRequestNeeded(config)` and `AttTracking.Request(config, onDone)`, which runs `onDone` once the player answers. `AttTracking.RequestIfNeeded(config)` stays.

## [2.1.0] - 2026-11-30

### Added
- **GDPR Consent (UMP)** now works with LevelPlay. With LevelPlay active and the setting on, the kit shows Google's UMP consent form when required (EEA/UK) before `LevelPlay.Init`, starts LevelPlay only once consent allows ad requests, and passes the choice to LevelPlay (`LevelPlayPrivacySettings.SetGDPRConsent` on 9.6 and newer, `LevelPlay.SetConsent` before). Before, LevelPlay ignored the setting. UMP ships in the Google Mobile Ads package (`com.google.ads.mobile`); without it LevelPlay starts as before and a warning is logged.
- `AdsManager.IsPrivacyOptionsRequired` and `AdsManager.ShowPrivacyOptions()` work with LevelPlay too, so one Privacy settings button covers either provider. A new choice made there reaches LevelPlay at once.
- `UmpConsent`: the consent helper both providers share. `UmpConsent.GetGdprConsent()` reads the player's choice from the IAB TCF values UMP stores on the device.
- The Ads tab warns when GDPR Consent is on but the Google Mobile Ads package is missing.

### Changed
- AdMob gathers consent through `UmpConsent`. Its behaviour and public members are unchanged.

## [2.0.0] - 2026-11-25

The kit now supports two ad providers, AdMob and Unity LevelPlay, with Meta Audience Network through mediation in either.

### Removed (breaking)
- **Unity Ads** and **AppLovin MAX** as ad providers: `UnityAdsProvider`, `AppLovinProvider`, `UnityAdsSettings`, `AppLovinSettings`, their enums and `AdsConfig.unityAds` / `AdsConfig.appLovin`. A config set to one of them loads as no provider. Switch it to AdMob or LevelPlay in the setup window. Both of those can still mediate Unity Ads and AppLovin as networks.
- AppLovin's scoped registry and adapter list in the setup window.
- AdMob mediation adapters other than LevelPlay (IronSource) and Meta Audience Network.
- The manual `IRONSOURCE_ENABLED` define. LevelPlay is now detected from its package, like the other SDKs.

### Changed (breaking)
- `AdsProviderType.IronSource` is now `AdsProviderType.LevelPlay`, with the same stored value (3), so a saved config keeps its provider.
- `IronSourceSettings` is now `LevelPlaySettings` and `AdsConfig.ironSource` is now `AdsConfig.levelPlay`. Saved app keys and options carry over. `IronSourceBannerPosition` and `IronSourceBannerSize` are now `LevelPlayBannerAnchor` and `LevelPlayBannerSizeOption`, named apart from the SDK's own types; the stored values keep their meaning (Smart is now Adaptive).
- The LevelPlay provider is rewritten on the LevelPlay 9 API (`com.unity.services.levelplay` 9.0 or newer) and replaces the legacy `IronSource.Agent` calls. LevelPlay needs an ad unit ID per format: enter them in the new banner, interstitial and rewarded fields.

### Fixed
- LevelPlay banners are now loaded and only reported to Banner Safe Area once they are on screen. Before, a banner was never loaded but its space was still reserved.
- LevelPlay interstitials and rewarded ads always call back, including when the ad fails to show or the player closes it without earning the reward. The reward is reported after the ad closes, and it is still counted when the SDK sends it after the close. Interstitials are loaded after initialization and after every show, and failed loads are retried after 30 seconds.
- AdMob's reward callback is moved to the main thread, so it is ordered with the close event.

### Added
- `LevelPlaySettings.enableTestSuite`: `AdsManager.OpenAdDebugger()` opens the LevelPlay Test Suite.
- LevelPlay impression-level revenue is raised through `AdsManager.OnImpressionRevenue` when **Impression Level Revenue** is on.

## [1.5.2] - 2026-11-25

### Fixed
- Players who restored a Remove Ads or feature unlock on 1.5.0 or earlier get it granted on the next launch. Those restores were only marked as owned, and 1.5.1 skipped anything already marked. The kit now records separately that `PurchaseHandler` granted a product. For products owned before this version, it grants again only Remove Ads (including **Also Removes Ads**) and Feature rewards, which are safe to apply twice; other non-consumables are left as they are.
- Confirmed subscriptions are no longer granted through `PurchaseHandler` at startup or on restore, because the kit does not track expiry and an expired subscription would have given its reward permanently. They keep the owned flag as in 1.5.0.
- `OnRestoreSuccess` now fires after the restored products were granted, not before, so the shop and game UI see the new ownership.
- Shop cards refresh on `OnPurchaseRestored`, so a product restored at startup shows **Owned** without reopening the shop.

## [1.5.1] - 2026-11-21

### Fixed
- Non-consumables restored from the store (reinstall, new device or **Restore Purchases**) are now granted through `IAPManager.PurchaseHandler`, not only marked as owned. Before, the shop showed **Owned** while the game never re-applied the entitlement, so a restored Remove Ads left ads on.
- **Restore Purchases** fetches purchases again after a successful restore, so restored orders are processed straight away.

### Added
- `IAPManager.OnPurchaseRestored` event for products granted by a restore. `OnPurchaseSuccess` does not fire for them, so games can skip their purchase message.

## [1.5.0] - 2026-11-21

### Added
- AdMob **Fall Back To Standard** option for Adaptive and SmartBanner sizes (on by default). When the adaptive banner fails to load, the kit retries straight away with the standard 320x50 banner; if that fails too it waits the usual 30 seconds and tries the adaptive size again. The next banner after a scene change or Remove Ads asks for the adaptive size first.
- `AdMobProvider.IsAdaptiveSize`, `EffectiveBannerSize` and `ShouldFallBackToStandard` helpers, covered by Editor tests.

## [1.4.0] - 2026-11-06

### Added
- Banner layout state: `AdsManager.IsBannerRequested`, `IsBannerLoaded`, `BannerHeightPixels`, `BannerEdge`, `GetBannerHeight(Canvas)` and the `OnBannerLayoutChanged` event. AdMob reports the real loaded height (adaptive banners included) and AppLovin MAX the adaptive height; Unity Ads and IronSource report their standard size. Without an ad SDK the Editor simulates a 50 dp banner.
- **Banner Safe Area** component (`BannerSafeArea`). Put it on a scene's content panel to inset it by the banner height, so UI never sits under the banner. It can reserve the space as soon as a banner is requested so the layout does not jump when the ad loads.

### Changed
- AppLovin MAX creates the banner once and reuses it on later `ShowBanner()` calls instead of creating it on every call.

## [1.3.3] - 2026-11-06

### Added
- **Auto-Approve Test Purchases** toggle in the IAP tab. It sets `IAP_FAKE_STORE_DEFAULT` (Android, iOS, Standalone) so Unity IAP's Editor fake store approves purchases without its Buy/Cancel dialog, which cannot be clicked in the Device Simulator. Device builds are unaffected.

## [1.3.2] - 2026-11-06

### Fixed
- Deferred purchases (iOS Ask to Buy, Google Play pending payments) are handled. Unity IAP no longer warns "Purchase called without a callback defined for IPurchaseService.OnPurchaseDeferred", and the Purchase callback ends with `IAPManager.DeferredMessage` instead of waiting forever.

### Added
- `IAPManager.OnPurchaseDeferred` event. Nothing is granted until the store approves; the purchase then arrives through `PurchaseHandler` and `OnPurchaseSuccess` as usual.

## [1.3.1] - 2026-11-06

### Changed
- The setup window menu moved from **Window → AdsIAPKit** to **Tools → AdsIAPKit** (Setup Window, Quick Select Settings).
- Catalog check: No Ads on a Consumable pack is now an info note instead of a warning when the catalog also sells a Non-Consumable Remove Ads, since players can get No Ads back that way.

### Added
- `IAPIssueSeverity.Info` for notes that need no fix. The catalog editor shows them as info and counts them separately.

## [1.3.0] - 2026-11-06

### Added
- Product **Bonus Amount** (`IAPProduct.bonusAmount`): extra currency or items on top of the amount, e.g. a +500 coins promotion, set in the catalog editor and CSV (`BonusAmount` column).
- `IAPProduct.GetTotalAmount()`: amount plus bonus, for purchase handlers.
- `GetRewardLabel()` shows the bonus, e.g. "1,000 + 500".
- Catalog check: a negative bonus is an error; a bonus on Remove Ads or Feature products is a warning.

## [1.2.0] - 2026-11-06

### Added
- Product **Also Removes Ads** option (`IAPProduct.alsoRemovesAds`) for bundles such as a coin pack with No Ads, set in the catalog editor and CSV (`AlsoRemovesAds` column).
- `IAPProduct.RemovesAds()`: true for Remove Ads products and for bundles with Also Removes Ads, so a purchase handler needs one check.
- Catalog check warns that No Ads from a Consumable is not restored after a reinstall.

## [1.1.0] - 2026-11-02

### Added
- Setup window lists the packages the active ad network and IAP need, with **Install** buttons that also add the OpenUPM and AppLovin scoped registries to the manifest.
- Mediation section: install or remove AdMob and AppLovin MAX adapters for 12 networks; links to the AppLovin Integration Manager and LevelPlay Network Manager.
- `AdsManager.OpenAdDebugger()`: AdMob Ad Inspector or AppLovin Mediation Debugger.
- iOS ATT settings and package row in the Ads tab.
- IAP catalog editor: product templates, search, reorder, duplicate, store ID preview, bundle-ID suggestions, CSV import, undo.
- Catalog check (`IAPConfig.Validate()`): duplicate and invalid store IDs, Remove Ads set to Consumable, empty rewards and more.
- Product shop fields: category, badge (corner ribbon), sticker, show title, bonus icons, card override and hide in shop.
- Custom shop cards: **Auto-Assign by Name** in the `ShopProductView` Inspector wires fields from child names and warns about a missing Buy button or price; a product's **Card Override** prefab replaces the template for that product.
- Shop UI: `ShopCatalogView` and `ShopProductView`, with **GameObject → AdsIAPKit** menu items that build a shop on a Canvas. Works with TextMeshPro or legacy Text.
- `IAPManager.InitializeFromSettings()`, `IsAvailable()`, `IsPurchaseInProgress()`, `IsInitializing`.
- `[IAPProductId]` attribute: a catalog dropdown for string fields.
- Setup Guide (`Documentation~/SetupGuide.md`), opened from the window's **Guide** button.

### Changed
- The setup window no longer opens a modal dialog for missing SDKs.
- CSV export quotes fields correctly and includes the new columns.

## [1.0.0] - 2026-11-02

First release as a Unity package.

### Added
- `AdsManager`: one API for banner, interstitial and rewarded ads across AdMob, Unity Ads, IronSource and AppLovin MAX.
- `IAPManager`: Unity IAP 5 wrapper with a product catalog, restore and localized prices.
- `IAPManager.PurchaseHandler`: purchases are confirmed with the store only after the game grants them.
- Google UMP consent before ads are requested, plus `IsPrivacyOptionsRequired` and `ShowPrivacyOptions()`.
- iOS App Tracking Transparency request and `Info.plist` usage description.
- Setup window (**Window → AdsIAPKit**) that creates the settings and checks for missing SDKs.
- Optional SDK detection through version defines, including AppLovin MAX and iOS support packages.
- "Initialize On Start" option that starts ads without any scene setup.
- AdMob: interstitial and rewarded ads with automatic reload, retry after a failed load and impression revenue.
- Basic Integration sample and EditMode tests.

### Changed
- SDK callbacks are moved to the Unity main thread.
- SDK stubs are only active in the Editor; a build with a missing SDK grants nothing.
- Consumable purchases are no longer stored as owned.

### Fixed
- AdMob iOS test ad unit IDs for interstitial and rewarded ads.
- AdMob Editor placeholder banner disappearing after a scene load.
- Remove-ads purchases did not clear the banner request.
