# Ads & IAP Kit

One API for mobile ads and in-app purchases in Unity. Pick an ad network in a setup window, call `AdsManager` and `IAPManager` from your game, and switch networks later without touching game code.

- **Ads:** banner, interstitial and rewarded through AdMob, Unity LevelPlay (formerly IronSource) or Unity Ads directly, plus App Open ads with AdMob
- **Mediation:** AdMob, LevelPlay and Meta Audience Network bid against each other through AdMob or LevelPlay, and LevelPlay adds Unity Ads
- **IAP:** Unity IAP 5 with a product catalog editor (templates, store ID checks, CSV), restore, localized prices and purchases that are never lost
- **Shop UI:** uGUI components that build a shop from the catalog, with prices, badges, owned state and restore
- **One-click setup:** the setup window shows the SDKs your settings need and installs them, scoped registries included
- **Privacy:** Google UMP consent (GDPR) and iOS App Tracking Transparency
- **Safe by default:** test ad IDs in test mode, SDK callbacks moved to the main thread, and no free rewards or items in a build when an SDK is missing

**New here? Follow the [Setup Guide](Documentation~/SetupGuide.md)**: SDKs, mediation, store products and the shop window, step by step.

## Requirements

- Unity 2022.3 or newer (tested on Unity 6000.5)
- Android or iOS build target
- The SDKs for the features you use (all optional, see below)

## Installation

### 1. Add the package

#### From OpenUPM (recommended)

Installing from [OpenUPM](https://openupm.com/packages/com.puzzlecraftgames.adsiapkit/) lists the kit under **My Registries** in Package Manager, with every version and an **Update** button when a new one is out.

With the [OpenUPM CLI](https://openupm.com/docs/getting-started-cli.html):

```bash
openupm add com.puzzlecraftgames.adsiapkit
```

Or add the registry and the package to `Packages/manifest.json`:

```json
{
  "scopedRegistries": [
    {
      "name": "package.openupm.com",
      "url": "https://package.openupm.com",
      "scopes": ["com.puzzlecraftgames.adsiapkit"]
    }
  ],
  "dependencies": {
    "com.puzzlecraftgames.adsiapkit": "2.6.0"
  }
}
```

If your manifest already has a `package.openupm.com` registry (the setup window adds one for the ad SDKs), add `com.puzzlecraftgames.adsiapkit` to its `scopes` instead of adding a second entry.

#### From the git URL

**Package Manager → + → Add package from git URL…**

```
https://github.com/kuntal-gupta/adsiapkit.git#v2.6.0
```

Or add it to `Packages/manifest.json`:

```json
"com.puzzlecraftgames.adsiapkit": "https://github.com/kuntal-gupta/adsiapkit.git#v2.6.0"
```

The `#v2.6.0` tag pins a version. Use `#main` to follow the latest changes. Package Manager does not show updates for git packages: change the tag to upgrade.

### 2. Install the SDKs you need

Pick an ad network and turn on IAP in the setup window: it lists the packages your settings need with an **Install** button for each, and adds the OpenUPM scoped registry to your manifest. The kit turns each integration on automatically when it finds the matching package:

| Feature | Package | Enables |
|---|---|---|
| In-app purchases | `com.unity.purchasing` 5.0+ | `UNITY_IAP_ENABLED` |
| AdMob | `com.google.ads.mobile` (Google Mobile Ads, UPM/OpenUPM) | `ADMOB_ENABLED` |
| LevelPlay | `com.unity.services.levelplay` 9.0+ | `LEVELPLAY_ENABLED` |
| Unity Ads (direct) | `com.unity.ads` 4.0+ (Advertisement Legacy) | `UNITY_ADS_ENABLED` |
| iOS ATT prompt | `com.unity.ads.ios-support` | `ATT_SUPPORT_ENABLED` |

> AdMob must be installed as a **UPM package**. The old `.unitypackage` import does not set `ADMOB_ENABLED`.

**Mediation:** with AdMob active, **Ads → Mediation** installs the LevelPlay (IronSource) and Meta Audience Network adapters. With LevelPlay active, install the AdMob and Meta adapters from LevelPlay's Network Manager. Then add the networks in the provider's dashboard; no code changes. Meta Audience Network serves bids only through mediation, so it is never an active provider of its own. See the [guide](Documentation~/SetupGuide.md#32-mediation).

**LevelPlay dashboard:** create the app and its banner, interstitial and rewarded ad units at [platform.ironsrc.com](https://platform.ironsrc.com) to get the app key and ad unit IDs. Unity Cloud's Monetization section is the Unity Ads dashboard and has no app keys. Then set up **Unity Ads** under **Setup → Networks**: ironSource Ads stopped serving its own ads on 30 April 2026, so without Unity Ads LevelPlay fills few ads. Bidder auto-setup does not work for accounts on the new Unity dashboard, so use the manual steps in the [guide](Documentation~/SetupGuide.md#levelplay-mediation).

**Unity Ads directly:** the **Unity Ads** provider shows Unity Ads with no mediation, through the Advertisement Legacy package. Unity recommends LevelPlay for new games, since direct Unity Ads can earn less from April 2026. Use it when you want only Unity Ads with no mediation setup. See the [guide](Documentation~/SetupGuide.md#unity-ads-direct).

### 3. Configure

Open **Tools → AdsIAPKit → Setup Window**. The first time, it creates the settings in `Assets/Resources/AdsIAPKit/`:

- `AdsIAPSettings.asset`: the master asset the kit loads at runtime
- `AdsConfig.asset`: active ad network, ad unit IDs, test mode, consent, ATT
- `IAPConfig.asset`: your product catalog

These assets belong to your project, so commit them. Updating the package never overwrites them.

The window warns you when an SDK that your settings need is missing.

### Scripting define

Installing the kit adds the scripting define `ADS_IAP_KIT` for Android, iOS and Standalone, and removing the package takes it away again, just before the package goes. Use it to keep game code compiling without the kit:

```csharp
#if ADS_IAP_KIT
using AdsIAPKit;
#endif

public bool IsRewardedReady()
{
#if ADS_IAP_KIT
    return AdsManager.Instance.IsRewardedReady();
#else
    return false;
#endif
}
```

The kit's own code never uses the define. The other PuzzleCraft kits work the same way, each with its own define: `PLAYER_KIT`, `FIREBASE_KIT` and `NOTIFICATIONS_KIT`.

## Quick start

### Ads

With **Initialize On Start** on (the default), ads start when the first scene loads. No scene setup is needed.

```csharp
using AdsIAPKit;

AdsManager.Instance.ShowBanner();

// Interstitial: the callback runs when the ad closes, or right away if no ad is shown.
// Call it at every natural break; Interstitial Limits in the Ads tab decide when an ad actually shows.
AdsManager.Instance.ShowInterstitial(() => ResumeGame());

// Rewarded: only grant the reward when `rewarded` is true.
if (AdsManager.Instance.IsRewardedReady())
{
    AdsManager.Instance.ShowRewarded(rewarded =>
    {
        if (rewarded) GiveCoins(50);
    });
}
```

Ads load again by themselves after each show. A failed load is retried after 30 seconds, then after a longer wait each time (up to 5 minutes).

**Remove Ads is built in.** When a player buys or restores a product that removes ads (a **Remove Ads** product, or a pack with **Also Removes Ads** ticked), `AdsManager.AdsRemoved` turns on and is saved. From then on `ShowBanner()` and `ShowInterstitial()` do nothing (the interstitial callback still runs at once), and rewarded ads keep working. You don't need to write any code for it.

### In-app purchases

Set a **purchase handler** that gives the player the product and returns `true` once it is saved. The kit confirms a purchase with the store only after your handler returns `true`. If it returns `false` or throws, the purchase stays pending and the store delivers it again on the next launch, so players never lose a purchase.

```csharp
using AdsIAPKit;

void Start()
{
    IAPManager.PurchaseHandler = productId =>
    {
        var product = AdsIAPSettings.Instance.iapConfig.GetProduct(productId);
        if (product == null) return false;

        if (product.rewardType != RewardType.RemoveAds) AddCoins(product.GetTotalAmount());   // Amount + Bonus Amount

        // No code for Remove Ads: once this returns true, the kit turns banners and interstitials off.
        return true;
    };

    // Set the handler before Initialize, so purchases waiting from a previous session are granted.
    IAPManager.Instance.Initialize(AdsIAPSettings.Instance.iapConfig);
}

public void OnBuyClicked(string productId)
{
    IAPManager.Instance.Purchase(productId, (success, error) =>
    {
        if (!success) ShowMessage("Purchase failed: " + error);
    });
}
```

Use `IAPManager.Instance.GetLocalizedPrice(id)` for price labels and `RestorePurchases()` for a **Restore** button (required on iOS). `IsPurchased(id)` reports owned non-consumables.

### Shop

**IAP tab → Shop UI → Create Shop Catalog** (or **GameObject → AdsIAPKit → Shop Catalog**) builds a scrolling mobile-game shop on your Canvas: one row per enabled product, in catalog order, with the icon, amount, **+ bonus icons**, a corner ribbon badge, a HOT/NEW sticker, the store's localized price on the Buy button, an Owned state for non-consumables and a Restore button on iOS. Change the catalog and the shop follows.

- `ShopCatalogView`: copies a card template per product; filter by **Category**, optionally featured first.
- `ShopProductView`: one row (or any card layout you build). **Auto-Assign by Name** in its Inspector wires a custom card from child names. A product's **Card Override** gives it its own card prefab. Every field is optional and text accepts `Text` or TextMeshPro, so you can wire it to your own design. `onPurchased` and `onPurchaseFailed` UnityEvents for sounds and messages.

Granting still happens in `PurchaseHandler`. See the [guide](Documentation~/SetupGuide.md#5-the-shop-window) for layouts, tabs and custom cards.

### Privacy (GDPR / UMP)

With **GDPR Consent (UMP)** on, the kit asks Google whether consent is needed and shows Google's consent form before any ad is requested. This works with AdMob and LevelPlay (the Unity Ads provider does not use it yet; see the [guide](Documentation~/SetupGuide.md#unity-ads-direct)):

- **AdMob** starts once consent allows ad requests.
- **LevelPlay** starts once consent allows ad requests, and the kit passes the player's choice to LevelPlay (`LevelPlayPrivacySettings.SetGDPRConsent`), which forwards it to the mediated networks.

UMP ships in the Google Mobile Ads package (`com.google.ads.mobile`), so install it with LevelPlay as well. AdMob as a LevelPlay network brings it in already. Set the AdMob app ID in **Google Mobile Ads Settings**, since UMP needs it, and create the consent message in the AdMob console under **Privacy & messaging**. Without the package, no form is shown and a warning is logged.

Google requires a way for users to change their choice later. Add a button to your settings screen:

```csharp
privacyButton.SetActive(AdsManager.Instance.IsPrivacyOptionsRequired);
privacyButton.onClick.AddListener(() => AdsManager.Instance.ShowPrivacyOptions());
```

### iOS App Tracking Transparency

With **ATT** on and `com.unity.ads.ios-support` installed, the kit requests tracking permission when ads start and writes `NSUserTrackingUsageDescription` to `Info.plist` during the iOS build.

The kit follows Google's recommended order:

1. **UMP consent** (when GDPR Consent is on): the consent form, and Google's IDFA explainer if you created one under **Privacy & messaging**.
2. **ATT prompt**, once the consent form is done and only if the player has not answered it yet. It is asked once per launch.
3. **Ads SDK start** and the first ad requests, after the player answers the ATT prompt (or after 30 seconds without an answer).

With GDPR Consent off, the ATT prompt comes first and the ads SDK starts after the answer. A player whose consent and ATT answer are already stored starts ads at once. Android and the Editor are unchanged: there is no ATT prompt.

## API reference

### `AdsManager.Instance`

| Member | Description |
|---|---|
| `IsInitialized`, `ProviderName` | SDK state and active network |
| `ShowBanner()`, `HideBanner()`, `DestroyBanner()` | Banner control |
| `IsBannerRequested`, `IsBannerLoaded`, `BannerHeightPixels`, `BannerEdge` (static) | Banner layout: whether a banner is wanted, on screen, its height in screen pixels and its edge |
| `GetBannerHeight(Canvas)`, `DpToPixels(float)` (static) | Banner height in canvas units; dp to screen pixels |
| `IsInterstitialReady()`, `ShowInterstitial(Action onClosed)` | Interstitial, within the Interstitial Limits |
| `ShowInterstitial(Action onClosed, bool ignoreLimits)` | Interstitial that skips the limits (it still counts toward them) |
| `IsAppOpenReady()`, `ShowAppOpen(Action onClosed)`, `SkipNextAppOpen()` | App Open ads (AdMob). They show by themselves on return from the background; call `SkipNextAppOpen()` before a share sheet or link |
| `IsInterstitialAllowed()`, `InterstitialsShownThisSession` | Whether the next `ShowInterstitial` would show an ad; how many were shown since launch |
| `IsRewardedReady()`, `ShowRewarded(Action<bool> onResult)` | Rewarded; `true` means the user earned the reward |
| `IsPrivacyOptionsRequired`, `ShowPrivacyOptions(Action onClosed)` | UMP privacy options, with AdMob or LevelPlay |
| `OpenAdDebugger()` | AdMob Ad Inspector or LevelPlay Test Suite (needs **Test Mode**), for test builds |
| `AdsRemoved`, `SetAdsRemoved(bool)` (static) | Whether Remove Ads is owned. The kit sets it when a Remove Ads product is granted; call `SetAdsRemoved` yourself only for other ways of removing ads, or to test |

Static events: `OnAdsInitialized`, `OnInterstitialClosed`, `OnRewardedResult(bool)`, `OnAdRevenuePaid(AdRevenueInfo)`, `OnImpressionRevenue(double)`, `OnBannerLayoutChanged`, `OnAdsRemovedChanged`, `OnAppOpenClosed`.

`OnAdRevenuePaid` reports every paid impression with `Revenue` (whole units, not micros), `Currency`, `Precision`, `Format`, `AdPlatform` (AdMob or LevelPlay), `AdSource` (the network that served the ad), `AdUnitId` and `AdUnitName`. `OnImpressionRevenue` passes the revenue alone. Turn on **Log Ad Revenue To Firebase** to send each one to Firebase Analytics as `ad_impression`. Unity Ads (direct) reports no revenue.

### `IAPManager`

| Member | Description |
|---|---|
| `PurchaseHandler` (static) | `Func<string, bool>` that grants a product. Required, except in a game that sells only Remove Ads |
| `Instance.Initialize(IAPConfig)`, `Instance.InitializeFromSettings()` | Connects to the store and fetches products |
| `Instance.Purchase(id, Action<bool, string>)` | Starts a purchase |
| `Instance.RestorePurchases()` | Restores purchases (iOS) |
| `Instance.IsPurchased(id)` | Owned non-consumables |
| `Instance.GetLocalizedPrice(id)` | Store price string |
| `Instance.IsAvailable(id)`, `Instance.IsPurchaseInProgress(id)` | Store state for your own UI. A purchase counts as in progress with or without a callback |

Static events: `OnIAPInitialized`, `OnPurchaseSuccess(id)`, `OnPurchaseFailure(id, message)`, `OnPurchaseDeferred(id)`, `OnPurchaseRestored(id)`, `OnRestoreSuccess`, `OnRestoreFailed`.

`OnPurchaseRestored` fires when a non-consumable the player already owned is granted again (reinstall, new device or Restore Purchases); `OnPurchaseSuccess` does not fire for it. `OnRestoreSuccess` fires after the restored products were granted.

## Ad network support

| Network | Banner | Interstitial | Rewarded | Consent (UMP) | Status |
|---|---|---|---|---|---|
| AdMob | ✓ | ✓ | ✓ | ✓ | Stable |
| LevelPlay | ✓ | ✓ | ✓ | ✓ (needs `com.google.ads.mobile`) | Preview (LevelPlay 9 API) |
| Unity Ads (direct) | ✓ (320x50) | ✓ | ✓ | | Preview (Advertisement Legacy) |
| Meta Audience Network | through AdMob or LevelPlay mediation | | | | |

**Preview** networks have not yet been tested against the current SDK releases. Test them in your project before shipping. AppLovin MAX was removed as a provider in 2.0.0; see the [changelog](CHANGELOG.md) to migrate. Unity Ads was removed in 2.0.0 and is back as a provider of its own, stored as a new value, so a config saved with the old Unity Ads value still loads as no provider.

## Testing in the Editor

- In **Test Mode**, AdMob uses Google's official test ad units, Unity Ads serves Unity's test ads, and LevelPlay turns on its Test Suite. Never ship with Test Mode on; the kit logs a warning if a Google test ID is used with Test Mode off.
- When an ad or IAP SDK is missing, the kit runs a stub in the Editor so you can click through your flows: ads are always "ready" and purchases always succeed. In a build, a missing SDK reports "not initialized", so nothing is granted for free.
- AdMob's Editor placeholder banner is recreated after each scene load so it behaves like the device banner.
- Enter Play Mode without a domain reload is supported.

## Sample

**Package Manager → Ads & IAP Kit → Samples → Basic Integration → Import**, then add `AdsIAPKitDemo` to an empty GameObject and press Play.

## Troubleshooting

| Problem | Fix |
|---|---|
| "AdsIAPSettings not found in Resources" | Open **Tools → AdsIAPKit → Setup Window** once to create the settings |
| AdMob never initializes | Check that `com.google.ads.mobile` is installed as a package and the AdMob app IDs are set in **Assets → Google Mobile Ads → Settings** |
| No ads in the EEA/UK | Publish a consent message in AdMob **Privacy & messaging** |
| Purchase succeeded but nothing was granted | Set `IAPManager.PurchaseHandler` before `Initialize`; the purchase is delivered again on the next launch |
| Verbose logs | Turn on **Verbose Logs** in the Settings tab |

## Known limitations

- Server-side receipt validation is not implemented.
- Subscription expiry is not tracked; `IsPurchased` only reports non-consumables reliably, and shop cards never show subscriptions as owned.

## License

See [LICENSE.md](LICENSE.md).
