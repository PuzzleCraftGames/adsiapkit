# Ads & IAP Kit: Setup Guide

This guide takes a project from an empty install to a shipped game with ads, mediation, in-app purchases and a working shop. Each step happens in the setup window (**Tools → AdsIAPKit → Setup Window**) unless it says otherwise.

1. [Install the kit](#1-install-the-kit)
2. [The setup window](#2-the-setup-window)
3. [Ads](#3-ads)
4. [In-app purchases](#4-in-app-purchases)
5. [The shop window](#5-the-shop-window)
6. [Testing](#6-testing)
7. [Release checklist](#7-release-checklist)
8. [Troubleshooting](#8-troubleshooting)

---

## 1. Install the kit

Install it from OpenUPM:

```bash
openupm add com.puzzlecraftgames.adsiapkit
```

Or use **Package Manager → + → Add package from git URL…**:

```
https://github.com/kuntal-gupta/adsiapkit.git#v2.6.0
```

The [README](../README.md#1-add-the-package) shows how to add the OpenUPM registry to `manifest.json` by hand.

Then open **Tools → AdsIAPKit → Setup Window**. The first time, it creates three assets in `Assets/Resources/AdsIAPKit/`:

| Asset | Holds |
|---|---|
| `AdsIAPSettings.asset` | Links the two configs; loaded by the kit at runtime |
| `AdsConfig.asset` | Ad network, ad unit IDs, test mode, consent, ATT |
| `IAPConfig.asset` | Your product catalog |

Commit these assets. They belong to your project, and updating the package never touches them.

You do not install any SDK by hand. The window shows what your settings need and installs it for you (next section).

### Scripting define `ADS_IAP_KIT`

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

## 2. The setup window

| Area | What it does |
|---|---|
| Header | Active network and IAP status, and **📖 Guide** opens this page |
| Package banner | Appears when your settings need a package that is missing. **Install Missing Packages** installs all of them |
| **Ads** tab | Network choice, required SDK, mediation adapters, ad unit IDs, consent and ATT |
| **IAP** tab | Required SDK, product catalog, catalog check, shop UI and CSV tools |
| **Settings** tab | Verbose logs, detected defines, SDK documentation links |

### How package installs work

Every package row shows its state:

| Icon | Meaning |
|---|---|
| ✓ and a version | Installed and active |
| ○ and **Install** | Not installed |

Pressing **Install**:

1. Adds the package's scoped registry to `Packages/manifest.json` if it comes from outside the Unity registry (OpenUPM for Google). Existing registries are kept, and only missing scopes are added.
2. Asks the Package Manager to install the newest version.
3. Unity recompiles. The kit detects the SDK through version defines and switches from its Editor stub to the real SDK.

You can watch progress at the bottom of the panel and in the Console. If an install fails, the window shows the Package Manager's error.

| Feature | Package | Registry | Define set automatically |
|---|---|---|---|
| In-app purchases | `com.unity.purchasing` 5.0+ | Unity | `UNITY_IAP_ENABLED` |
| AdMob | `com.google.ads.mobile` | OpenUPM (`com.google`) | `ADMOB_ENABLED` |
| LevelPlay (IronSource) | `com.unity.services.levelplay` 9.0+ | Unity | `LEVELPLAY_ENABLED` |
| Unity Ads (direct) | `com.unity.ads` 4.0+ (Advertisement Legacy) | Unity | `UNITY_ADS_ENABLED` |
| iOS ATT prompt | `com.unity.ads.ios-support` | Unity | `ATT_SUPPORT_ENABLED` |

> **LevelPlay is in preview.** The provider uses the LevelPlay 9 API (`LevelPlay.Init`, `LevelPlayBannerAd`, `LevelPlayInterstitialAd`, `LevelPlayRewardedAd`) and has not yet been tested on a device. LevelPlay needs an ad unit ID per format from the LevelPlay dashboard, as well as the app key.

---

## 3. Ads

### 3.1 Choose a network

**Ads → General Settings → Active Provider.** As soon as you pick one, the **Required for …** panel shows its SDK with an **Install** button.

| Setting | Use |
|---|---|
| Test Mode | Every provider serves test ads: Google's test ad units with AdMob, Unity's test ads with Unity Ads, and the Test Suite with LevelPlay (register test devices in the LevelPlay dashboard to get test ads from live ad units). Keep it on until release |
| Initialize On Start | Starts ads when the first scene loads, with no scene setup |
| GDPR Consent (UMP) | Shows Google's consent form in the EEA/UK before ads load, with AdMob or LevelPlay (needs the Google Mobile Ads package) |
| Log Ad Revenue To Firebase | Logs every paid impression to Firebase Analytics as `ad_impression`. See section 3.10 |
| Interstitial Limits | When `ShowInterstitial` may show an ad. See section 3.8 |

For AdMob or LevelPlay, open the network's section (**🟠 AdMob** or **🟣 LevelPlay**), turn it on, and enter your app ID (AdMob) or app key (LevelPlay) and the ad unit IDs for Android and iOS.

**AdMob only:** also enter the app IDs in **Assets → Google Mobile Ads → Settings**. Google's SDK reads them from there at build time.

#### Get your LevelPlay app key and ad unit IDs

Apps, app keys and ad units live in the **LevelPlay dashboard** at [platform.ironsrc.com](https://platform.ironsrc.com), where you sign in with your Unity ID. The **Monetization** section of the Unity Cloud dashboard is the Unity Ads dashboard: it shows Game IDs and placements, not LevelPlay app keys. You need it later, to set up Unity Ads as a network (section 3.2).

1. **Apps → Add app.** Choose **Not live yet** if the game is not in a store, enter the name, pick the platform, and answer **COPPA**: *Not directed* unless the game is made for children under 13.
2. Press **Save and set up ad units**. The app key appears next to the app in the **Apps** list.
3. On the **Ad units** page, press **Create ad unit** once for each format: **Banner**, **Interstitial** and **Rewarded**. A rewarded unit asks for a reward name and amount. The kit grants rewards in your code, so any value works, for example `Reward` × 1.
4. Copy the app key and the three ad unit IDs into the kit's **🟣 LevelPlay** section.

Each platform is its own app in LevelPlay, so Android and iOS each have their own app key and ad unit IDs.

#### Unity Ads (direct)

The **Unity Ads** provider shows Unity Ads on its own, with no mediation, through the Advertisement Legacy package (`com.unity.ads`). Unity recommends LevelPlay for new games, since direct Unity Ads can earn less from April 2026. LevelPlay can also bid Unity Ads against other networks (section 3.2). Pick this provider only when you want Unity Ads alone.

1. **Ads → General Settings → Active Provider → Unity Ads**, then press **Install** for `com.unity.ads`.
2. In Unity Cloud, go to **Monetization → Apps → Add app** and create the game for each platform. Then use **Placements → Create placement** to add banner, interstitial and rewarded placements. The app page shows the **Game ID**, and the placements page shows each placement ID.
3. Open the **⚫ Unity Ads (direct)** section and fill it in:

   | Field | Value |
   |---|---|
   | Android / iOS Game ID | The Game ID of each platform's app |
   | Banner / Interstitial / Rewarded placements | The placement IDs. The defaults (`Banner_Android`, `Interstitial_Android`, …) only work if your placements use those names |
   | Position | Top or bottom. Unity Ads offers only the 320x50 banner |

What this provider does not do yet: **GDPR Consent (UMP)**, `ShowPrivacyOptions()`, `OpenAdDebugger()` and `OnImpressionRevenue`. If your game needs consent in the EEA/UK, use AdMob or LevelPlay, or pass consent to Unity Ads yourself with its `MetaData` API (`gdpr.consent`).

> If platform.ironsrc.com does not load (for example `ERR_CONNECTION_REFUSED`), an ad-blocking DNS on your network is blocking it. Router filters and Pi-hole lists often do. Switch your computer to a public DNS such as `8.8.8.8`. The same block stops ads loading on a phone on that network, so set the phone's **Private DNS** to `dns.google` while testing.

### 3.2 Mediation

Mediation lets several ad networks compete for each ad request, so you earn more per impression. The kit's code does not change: you install an **adapter** per network, then configure the networks in the network's dashboard. The SDK does the rest.

Open **Ads → 🔀 Mediation**. What you see depends on the active network.

#### AdMob mediation

1. Install the Google Mobile Ads SDK (the row above).
2. Press **Install** next to each network you want. Adapters come from Google on OpenUPM (`com.google.ads.mobile.mediation.<network>`) and include Android and iOS.

   Available: LevelPlay (IronSource) and Meta Audience Network.
3. In the **AdMob console → Mediation → Create mediation group**, create one group per ad format (banner, interstitial, rewarded). Add your ad units, then add each network as a bidding source with the IDs from that network's dashboard. Meta Audience Network supports bidding only.
4. Test on a device (section 3.5).

#### LevelPlay mediation

LevelPlay installs adapters with its own Network Manager. Press **Open LevelPlay Network Manager** and install the **Google AdMob** and **Meta Audience Network** adapters; if your LevelPlay version uses a different menu, the button opens LevelPlay's documentation instead. The **Unity Ads** adapter comes with LevelPlay.

Then set up each network in the LevelPlay dashboard under **Setup → Networks**. A network you have not set up shows a **Setup** button there and never bids.

**Unity Ads (set this up first).** ironSource Ads stopped serving its own ads on 30 April 2026. The ironSource Exchange still bids, but Unity Ads is now Unity's main network in LevelPlay. Without it, fill is low.

1. **Link the account.** In **Networks → Unity Ads → Setup**, turn **Bidder auto-setup** off: it is not available for accounts on the new Unity dashboard. Enter:
   - **Organization Core ID**: Unity Cloud → **Monetization → Settings → Organization**.
   - **API Key**: Unity Cloud → **Monetization → Settings → API management → Monetization Stats API Access**.
2. **Create the game in Unity Ads.** In Unity Cloud → **Monetization → Apps → Add app**, tick **I don't have a store URL yet** if needed, and pick the platform. Then go to **Placements → Create placement**, choose the app, and keep all three formats. The last step shows the **Game ID** and a placement ID per format.
3. **Add the instances.** In LevelPlay → **Setup → Instances**, choose your app and open **UnityAds**. Enter the Game ID, then use **Add instance** to add one per format with its placement ID. Leave the mediation group on **All Countries**, then save.

**Google AdMob.** In **Networks → Google AdMob → Setup**, press **Log in with Google** and pick the Google account that owns your AdMob account. This sets up AdMob bidding for you. The manual fields (Client ID, Client Secret, Refresh Token) need a Google Cloud API project. Also enter your AdMob app ID in LevelPlay's mediated network settings in Unity (`Assets/LevelPlay/Resources/LevelPlayMediatedNetworkSettings.asset`). The AdMob SDK closes the app at launch when it is missing.

**Meta Audience Network.** Create the app in Meta's Monetization Manager, then set it up in **Networks → Meta Audience Network**. Meta usually fills only once the game is live in a store.

Finally, open **Management → Mediation** and check that each ad unit's group lists every network you set up.

#### Meta Audience Network

Meta no longer serves ads to apps directly: it only bids through a mediation platform. Add it as an adapter under AdMob or LevelPlay as above. On iOS, Meta also reads the App Tracking Transparency result, so keep **ATT** on (section 3.6).

#### Privacy and mediation

**GDPR Consent (UMP)** stores the player's choice as an IAB TCF consent string on the device, and networks that support TCF read it from there. Networks that do not, and US state privacy or COPPA rules, can need their own calls. Check each adapter's documentation before release.

### 3.3 Show ads from code

```csharp
using AdsIAPKit;

AdsManager.Instance.ShowBanner();

AdsManager.Instance.ShowInterstitial(() => LoadNextLevel());

if (AdsManager.Instance.IsRewardedReady())
    AdsManager.Instance.ShowRewarded(rewarded => { if (rewarded) GiveCoins(50); });
```

With AdMob, a banner **Size** of **Adaptive** or **SmartBanner** asks for a full-width banner sized to the device. If that request fails, **Fall Back To Standard** (on by default) retries straight away with the standard 320×50 banner. If the standard banner fails too, the kit waits (30 seconds at first, longer after each failure in a row) and tries the adaptive size again. A banner shown at the fallback size stays until it is destroyed (a scene change or Remove Ads), and the next banner asks for the adaptive size first.

Add a **Privacy settings** button to your settings screen when consent is on. Google requires one:

```csharp
privacyButton.SetActive(AdsManager.Instance.IsPrivacyOptionsRequired);
privacyButton.onClick.AddListener(() => AdsManager.Instance.ShowPrivacyOptions());
```

### 3.4 Keep UI clear of the banner

Add **Add Component → AdsIAPKit → Banner Safe Area** to each scene's content panel (a RectTransform stretched over the screen that holds the buttons and gameplay, not the background). While a banner is showing, the panel's bottom edge (top edge for a top banner) moves in by the banner's height; when the banner hides or ads are removed, it goes back.

| Field | Description |
|---|---|
| Reserve Before Load | Keep the space free from the moment `ShowBanner()` is called, so the layout does not jump when the ad arrives |
| Reserved Height Dp | Space reserved before the real height is known. Phone banners are 50–60 dp, tablet banners 90 dp |
| Padding | Extra gap above the banner, in canvas units |

For custom layouts, read the state from code:

```csharp
AdsManager.OnBannerLayoutChanged += () =>
{
    float height = AdsManager.IsBannerLoaded ? AdsManager.GetBannerHeight(myCanvas) : 0f;
    bottomBar.anchoredPosition = new Vector2(0f, height);
};
```

### 3.5 Check mediation on a device

Add a hidden debug button to a test build:

```csharp
AdsManager.Instance.OpenAdDebugger();
```

This opens AdMob's **Ad Inspector** or the **LevelPlay Test Suite**. They list each network, whether its adapter loaded, and let you request test ads from each one. For AdMob, register your device as a test device in the AdMob console first. For LevelPlay, the Test Suite opens only while **Test Mode** is on.

### 3.6 iOS App Tracking Transparency

**Ads → 🔒 iOS App Tracking Transparency.** With **Request ATT** on, install the **iOS 14 Advertising Support** package from the row that appears. The kit asks for permission when ads start, after the UMP consent form when GDPR Consent is on, and starts the ads SDK once the player answers. It writes your **Usage Description** to `Info.plist` during the iOS build.

### 3.7 Remove Ads

The kit turns ads off by itself when a player owns Remove Ads. A product removes ads when its Reward Type is **Remove Ads**, or when **Also Removes Ads** is ticked (for example a big coin pack with No Ads). Once your purchase handler grants such a product, or the store restores it on a reinstall or **Restore Purchases**, `AdsManager.AdsRemoved` turns on and is saved on the device. Then:

- `ShowBanner()` does nothing, and a banner already on screen is removed. `BannerSafeArea` gives the space back.
- `ShowInterstitial(onClosed)` shows nothing and runs `onClosed` at once, so your game flow carries on.
- Rewarded ads keep working, because players choose to watch them.

A plain **Remove Ads** product needs no purchase handler code. For a bundle, your handler grants the coins and returns `true`, and the kit removes the ads.

Subscriptions are the exception: the kit does not track when they expire, so it never turns ads off for one. The catalog check warns about this. Call `AdsManager.SetAdsRemoved(true)` and `SetAdsRemoved(false)` yourself as the subscription starts and ends.

To react in your UI, for example to hide a Remove Ads button:

```csharp
removeAdsButton.SetActive(!AdsManager.AdsRemoved);
AdsManager.OnAdsRemovedChanged += () => removeAdsButton.SetActive(!AdsManager.AdsRemoved);
```

To test buying it again in the Editor, press **Reset** next to **Remove Ads** in the Ads tab's General Settings.

### 3.8 Interstitial limits

Call `ShowInterstitial` at every natural break, such as each level end, and let **Ads → General Settings → Interstitial Limits** decide when an ad really shows. When a limit stops the ad, nothing shows and the callback runs at once. Every limit is off by default.

| Setting | Effect |
|---|---|
| Seconds Between Ads | Shortest time between two interstitials, counted from when the last one closed |
| No Ads For First (s) | No interstitials in the first seconds after the game starts |
| Show Every Nth Call | Only every Nth `ShowInterstitial` call can show an ad, e.g. 3 = every third level. When no ad is ready on that call, the next call gets the turn |
| Max Per Session | Most interstitials from launch until the game is closed |
| Rewarded Restarts Timer | A rewarded ad also restarts **Seconds Between Ads**, so players don't see an interstitial right after watching one |

A line under the settings sums them up, for example "Interstitials show every 3 calls, at least 60s apart."

For a break the player asks for, skip the limits: `ShowInterstitial(onClosed, ignoreLimits: true)`. That ad still counts toward them. To skip an "Ad break" message when no ad will follow, check `IsInterstitialAllowed()` first. With **Verbose Logs** on, the Console says which limit stopped each ad.

### 3.9 App Open ads

App Open ads show when the player opens the game or comes back to it. They work with **AdMob**; LevelPlay and Unity Ads skip them.

1. In AdMob, go to **Apps → your app → Ad units → Add ad unit → App open** for each platform.
2. In the **🟠 AdMob** section, turn on **App Open Enabled** and paste the Android and iOS unit IDs. With **Test Mode** on, Google's test App Open units are used.
3. Choose when they show:

| Setting | Effect |
|---|---|
| Show On Return | Show one when the player comes back from the background (on by default) |
| Min Seconds Away | Only after at least this long in the background, so a quick switch to another app shows nothing. 0 = any time |
| Show On Start | Also show one when the game starts, if it loads within **Start Wait**. Google asks for a loading screen behind it, so turn this on only if your game has one |
| Start Wait (s) | How long to wait for that first ad (5 seconds by default) |

The kit leaves out returns that aren't real: from its own interstitial or rewarded ad, from a store purchase, from **Restore Purchases** and from the privacy form. If your game sends the player away on purpose (a share sheet, a link, a rating dialog), call `AdsManager.Instance.SkipNextAppOpen()` first.

App Open ads follow **Remove Ads**, and an App Open ad restarts the interstitial timer (**Seconds Between Ads**), so the player doesn't get two ads in a row. A loaded ad is replaced after 4 hours, as Google requires. To show one yourself, for example behind your own loading screen, call `AdsManager.Instance.ShowAppOpen(onClosed)`.

### 3.10 Ad revenue

`AdsManager.OnAdRevenuePaid` fires on the main thread for every paid impression, with everything analytics and attribution tools ask for:

| Field | Example | Notes |
|---|---|---|
| `Revenue` | `0.0012` | Whole currency units, not micros |
| `Currency` | `USD` | AdMob reports the account currency; LevelPlay always reports USD |
| `Precision` | `Precise` | AdMob only; LevelPlay reports `Unknown` |
| `Format` / `FormatName` | `Rewarded` / `rewarded` | Banner, Interstitial, Rewarded or AppOpen |
| `AdPlatform` | `AdMob` | The platform that ran the auction |
| `AdSource` | `Meta Audience Network` | The network that served this ad |
| `AdUnitId`, `AdUnitName` | | AdMob gives both; LevelPlay gives the instance name |

Send it wherever you track revenue:

```csharp
AdsManager.OnAdRevenuePaid += info =>
{
    // e.g. AppsFlyer, Adjust or your own server
    MyAnalytics.LogAdRevenue(info.AdSource, info.FormatName, info.Revenue, info.Currency);
};
```

**Log Ad Revenue To Firebase** (General Settings) does this for Firebase Analytics without code: it logs an `ad_impression` event with `ad_platform`, `ad_source`, `ad_format`, `ad_unit_name`, `currency` and `value`, which Firebase's revenue reports read. The kit finds Firebase by itself, so install the Firebase Analytics SDK first; with **Verbose Logs** on, each impression is also printed to the Console. If your AdMob app is linked to Firebase, Google already logs AdMob impressions there, so leave this off with AdMob or revenue is counted twice. With LevelPlay, keep **Impression Level Revenue** on in its section.

If your build strips code at **High** level, keep Firebase's `Parameter` and `LogEvent` in a `link.xml`, because the kit calls them through reflection.

Unity Ads (direct) does not report revenue per impression.

---

## 4. In-app purchases

### 4.1 Product types

| Type | Bought | Restorable | Use for |
|---|---|---|---|
| **Consumable** | Again and again | No | Coins, gems, hints, lives |
| **Non-Consumable** | Once | Yes | Remove Ads, level packs, permanent unlocks |
| **Subscription** | Renews until cancelled | Yes | VIP, premium, season pass |

### 4.2 Add products

**IAP tab → Enable IAP**, install **Unity In-App Purchasing 5** from the row below it, then **+ Add Product** and choose a template:

| Template | Creates |
|---|---|
| Coin Pack | Consumable, Currency reward `coins` × 500, category `Coins` |
| Remove Ads | Non-Consumable, Remove Ads reward, `POPULAR` badge |
| Unlock Feature | Non-Consumable, Feature reward `unlock_all` |
| Item Pack | Consumable, Item reward `hint` × 10, category `Items` |
| Subscription | Subscription, Feature reward `vip`, featured |
| Empty Product | A blank product |

Templates build the ID from your bundle identifier (**Player Settings → Identification**), for example `com.puzzlecraft.wordfinder.coins_small`. Edit everything afterwards.

Each product card has four groups:

**Identity**

| Field | Meaning |
|---|---|
| Product ID | Your ID for the product. Code, the shop and your purchase handler use it. **Suggest** builds one from the display name |
| Display Name | Card title |
| Description | Card text |

**Store**

| Field | Meaning |
|---|---|
| Type | Consumable, Non-Consumable or Subscription; must match the store |
| Google Play ID / App Store ID | The ID in each store. Leave blank to use the Product ID. The line below shows the ID each store will receive |
| Fallback Price | Shown **in the Editor only**. On a device the shop always shows the store's localized price (`₹89.00`, `€0,99`…) |

**Reward**: what your purchase handler grants. The fields change with the type:

| Reward Type | Fields | Typical handling |
|---|---|---|
| Currency | Currency ID, Amount | `wallet.Add(rewardId, rewardAmount)` |
| Item | Item ID, Amount | `inventory.Add(rewardId, rewardAmount)` |
| Remove Ads | – | Nothing: the kit turns ads off (section 3.7) |
| Feature | Feature ID | `unlocks.Set(rewardId, true)` |
| Custom | Reward ID, Amount | Anything your handler understands |

**Shop**

| Field | Meaning |
|---|---|
| Icon | Reward icon at the left of the row, e.g. a coin stack |
| Category | Groups products into shop tabs, e.g. `Coins`, `Items`, `Bundles` |
| Featured | Highlights the row; shows **BEST VALUE** unless a badge is set |
| Badge | Corner ribbon text, e.g. `20% MORE`, `POPULAR`, `x2` |
| Sticker | Small top-left sticker, e.g. `HOT`, `NEW` |
| Show Title | Shows the display name as a header strip above the row, e.g. `Mega Pack` |
| Bonus Icons | Icons shown after the amount as **+ icon**, e.g. a no-ads icon on a coin bundle. Display only: your purchase handler grants the bonus |
| Card Override | Optional card prefab for this product only, e.g. a big special-offer card. Empty = the shop's Card Template (see 5.6) |
| Hide In Shop | Purchasable from code (e.g. a level-end offer) but not listed in the shop |

The header buttons **▲ ▼** set the order of cards in the shop, **⧉** duplicates and **✕** removes. The checkbox enables or disables a product; disabled products are not sent to the store. Undo (Ctrl/Cmd+Z) works for every change.

### 4.3 Create the products in the stores

The catalog only describes products. Each one must also exist in the store with **the same ID and type**.

**Google Play Console**

1. Upload a build with the Billing permission to a testing track (internal testing is enough). Play only allows products after the app has a build.
2. **Monetize → Products → In-app products → Create product.** Product ID = the card's **Google Play ID**. Set the name, description and price, then **Activate**.
3. Subscriptions: **Monetize → Products → Subscriptions**. Create the subscription with the same ID, then add a base plan.
4. **Setup → License testing**: add your testers' Google accounts so they can buy without being charged.

Google Play IDs must start with a lowercase letter or number and use only `a-z`, `0-9`, `_` and `.`. They cannot be reused after deletion.

**App Store Connect**

1. Sign the **Paid Apps** agreement and fill in banking and tax (**Business**). Products stay unavailable until this is done.
2. **Your app → Monetization → In-App Purchases → +**. Choose the type, enter the **App Store ID** as Product ID, add a price and a localized display name. Add a review screenshot.
3. Subscriptions: **Monetization → Subscriptions**. Create a group, then the subscription.
4. **Users and Access → Sandbox → Testers**: create sandbox accounts for testing.

Use the same ID in both stores when you can. Then you only fill in the Product ID and leave the store IDs blank.

### 4.4 Catalog check

The IAP tab checks the catalog on every change and lists problems above the products. **Show** opens the product.

| Severity | Examples |
|---|---|
| ⛔ Error (the store will reject it, or players lose purchases) | Empty or duplicate IDs; a Google Play ID with uppercase letters or spaces; Remove Ads set to Consumable |
| ⚠ Warning (works, but probably a mistake) | `com.company` placeholder ID; no display name; reward amount 0; empty reward ID; Currency that is not Consumable |

Fix every error before you build. From code you can run the same check with `IAPConfig.Validate()`.

### 4.5 Grant purchases

The kit never decides what a purchase gives. You set one **purchase handler** that grants the product and returns `true` once it is saved. Only then does the kit confirm the purchase with the store. If the handler returns `false` or throws, the purchase stays pending and the store delivers it again on the next launch, so a crash can never lose a player's purchase.

The same handler also runs when a Non-Consumable comes back from the store on a reinstall, a new device or **Restore Purchases**, so Remove Ads and unlocks are re-applied. Subscriptions are not granted on restore, because the kit does not track their expiry.

Set the handler in `Awake` of an object in your first scene, before IAP initializes. If it is not set yet, restored products are granted on the next launch:

```csharp
using AdsIAPKit;
using UnityEngine;

public class Purchases : MonoBehaviour
{
    private void Awake()
    {
        IAPManager.PurchaseHandler = Grant;
        IAPManager.Instance.InitializeFromSettings();
    }

    private bool Grant(string productId)
    {
        var product = AdsIAPSettings.Instance.iapConfig.GetProduct(productId);
        if (product == null) return false;           // unknown product: leave it pending

        switch (product.rewardType)
        {
            case RewardType.Currency:
                Wallet.Add(product.rewardId, product.rewardAmount);
                break;
            case RewardType.Item:
                Inventory.Add(product.rewardId, product.rewardAmount);
                break;
            case RewardType.RemoveAds:
                break;                                // the kit turns ads off (section 3.7)
            case RewardType.Feature:
                PlayerPrefs.SetInt("feature_" + product.rewardId, 1);
                break;
            default:
                return false;
        }
        PlayerPrefs.Save();
        return true;                                  // saved: the kit confirms with the store
    }
}
```

Other useful calls:

| Call | Use |
|---|---|
| `IAPManager.Instance.Purchase(id, (ok, error) => …)` | Buy from your own UI |
| `IAPManager.Instance.GetLocalizedPrice(id)` | Store price string |
| `IAPManager.Instance.IsAvailable(id)` | The store returned the product |
| `IAPManager.Instance.IsPurchased(id)` | Owned non-consumable |
| `IAPManager.Instance.RestorePurchases()` | Restore button (required on iOS) |

### 4.6 CSV import and export

**Tools → Export CSV** writes the whole catalog, so you can edit it in a spreadsheet or share it with a designer. **Import CSV** reads it back: rows are matched by `ID`, existing products are updated, new IDs are added, and icons are kept. Columns:

```
ID, DisplayName, Description, Type, GooglePlayID, AppStoreID, FallbackPrice,
RewardType, RewardID, RewardAmount, Category, Badge, Sticker, ShowTitle,
Featured, Enabled, HideInShop
```

Icons, bonus icons and card overrides are assets, so CSV leaves them unchanged.

Only `ID` is required; missing columns leave fields unchanged.

---

## 5. The shop window

The kit includes uGUI components that build the shop from your catalog. Add, reorder or change products in the IAP tab and the shop follows. No code is needed.

### 5.1 Create a shop

**IAP tab → Shop UI → Create Shop Catalog**, or **GameObject → AdsIAPKit → Shop Catalog**. The kit uses the selected Canvas, or creates a Canvas (1080 × 1920, scale with screen) and an EventSystem for your input system. It builds:

```
Shop                     ← ShopCatalogView
├── Header → Title, Close Button (hides the shop)
├── Scroll View
│   └── Viewport
│       └── Content      ← Vertical Layout Group: one row per product
│           └── Card Template (hidden at runtime)   ← ShopProductView
│               ├── Title (strip, only with Show Title)
│               ├── Row
│               │   ├── Icon
│               │   ├── Amount (pill) → Text
│               │   ├── Bonus → Bonus Item (+ Icon), copied per bonus icon
│               │   └── Buy Button → Text (price)
│               ├── Badge → Ribbon → Text (corner ribbon)
│               ├── Sticker → Text
│               └── Owned → Text
└── Restore Button (underlined link)
```

Every product is one full-width row, the usual layout for mobile game shops:

```
┌──────────────────────────────────────────────────────╲20%╲
│ (HOT)                                                    │
│  [coins]  ( 2880 )  + [no-ads]          [ BDT 1,200.00 ] │
└──────────────────────────────────────────────────────────┘
┌─────────────────── Mega Pack ────────────────────────────┐   ← Show Title
│  [coins]  ( 16000 ) + [no-ads] + [hint] [ BDT 6,000.00 ] │
└──────────────────────────────────────────────────────────┘
┌──────────────────────────────────────────────────────────┐
│  [no-ads]  Remove Ads                   [   BDT 700.00 ] │   ← name instead of an amount
└──────────────────────────────────────────────────────────┘
                          Restore
```

Press Play. You get one row per product in catalog order, with Editor fallback prices and working Buy buttons through the Editor stub. The generated art is plain colored shapes; drop your game's sprites onto the card's Images (background, pill, ribbon, sticker, button) to match your style.

It uses TextMeshPro when your project has it (Unity 6, or the TextMeshPro package), and legacy Text otherwise. TextMeshPro asks to import its essentials the first time.

### 5.2 How a product becomes a card

`ShopCatalogView` copies **Card Template** once for each product that is **enabled**, not **Hide In Shop**, and in the view's **Category** (blank = all). Then `ShopProductView` fills each card:

| Card element | Comes from |
|---|---|
| Title strip | Display Name; shown only with **Show Title** |
| Amount | Reward Amount in a pill for Currency/Item (`2,880`); the Display Name without the pill for Remove Ads, unlocks and subscriptions |
| Icon | Icon (hidden when empty) |
| Bonus | One **+ icon** per Bonus Icon; hidden when there are none |
| Corner ribbon | Badge, or **BEST VALUE** when Featured; hidden when neither |
| Sticker | Sticker; hidden when empty |
| Price (on the Buy button) | The store's localized price |
| Owned overlay | Shown when a Non-Consumable is owned |

#### Example: the bundle rows above

| Product | Reward | Badge | Sticker | Bonus Icons |
|---|---|---|---|---|
| 720 coins | Currency `coins` × 720 | | | |
| 2880 coins + no ads | Currency `coins` × 2880 | `20% MORE` | | no-ads sprite |
| 6000 coins + no ads | Currency `coins` × 6000 | `30% MORE` | `HOT` | no-ads sprite |
| Remove Ads | Remove Ads (Non-Consumable) | | | |

For the bundles, your `PurchaseHandler` adds the coins and the kit turns off ads (see 3.7): the bonus icon only shows it.

### 5.3 Card states

| State | Price label | Buy button |
|---|---|---|
| Store still connecting (device) | `…` | Disabled |
| Store still connecting (Editor) | Fallback Price | Disabled until the stub is ready |
| Ready | `$0.99`, `₹89.00`… | Enabled |
| Purchase in progress | Price | Disabled |
| Owned (Non-Consumable) | `Owned` | Disabled, overlay shown |
| Not returned by the store | `Unavailable` | Disabled |

Cards refresh themselves when the store connects, after each purchase and after a restore. The labels `Owned`, `…` and `Unavailable` are fields on `ShopProductView`, so you can translate them.

"Unavailable" on a device almost always means the product ID or type does not match the store, the product is not active, or (on iOS) the Paid Apps agreement is not signed.

### 5.4 Restore button

Apple requires a way to restore purchases. **Restore Button** calls `IAPManager.RestorePurchases()`. With **Show Restore Only On iOS** on (the default), the button is hidden on Android, where purchases restore automatically.

### 5.5 Tabs by category

Put several `ShopCatalogView`s on different tab pages, each with its own **Category**, or switch one view from code:

```csharp
[SerializeField] private ShopCatalogView shop;

public void ShowCoins() => shop.Category = "Coins";
public void ShowItems() => shop.Category = "Items";
public void ShowAll()   => shop.Category = "";
```

Turn on **Featured First** to move featured products to the top.

### 5.6 Use your own design

The product data always comes from the catalog; the card is only how it looks. There are three levels.

**Restyle the generated card.** Select **Shop → … → Content → Card Template** and change it: put your sprites on its Images (background, pill, ribbon, sticker, Buy button), change fonts, colors and sizes, move or delete parts. Every row at runtime is a copy of the template, so one change restyles the whole shop. Deleting a part is safe: its field becomes empty and the card simply does without it.

**Build your own card.**

1. Build the card however you like: any layout, any art, a vertical tile instead of a row.
2. Add **Shop Product View** to its root.
3. Click **Auto-Assign by Name** in its Inspector. It fills the empty fields from child names:

   | Field | Child named (case, spaces and `_` ignored) |
   |---|---|
   | Buy Button | `Buy Button`, `Buy`, `Purchase` (or the card's only Button) |
   | Price Text | `Price`, or the text inside the Buy Button |
   | Reward Text | `Amount`, `Reward`, `Quantity`; an Image on that object becomes the pill |
   | Title Text | `Title`, `Header`, `Product Name`; a `Title` object holding a text becomes the strip hidden unless **Show Title** |
   | Description Text | `Description`, `Desc` |
   | Icon Image | `Icon`, `Product Icon`, `Reward Icon` |
   | Badge Root / Text | `Badge`, `Ribbon`, `Corner`, and the text inside |
   | Sticker Root / Text | `Sticker`, and the text inside |
   | Bonus Root / Item Template | `Bonus` (or `Bonuses`, `Extras`) and `Bonus Item`, or its first child |
   | Featured Root | `Featured`, `Glow`, `Highlight` |
   | Owned Root | `Owned`, `Purchased`, `Sold Out` |

   It never overwrites a field you set, and Undo reverts it. Fill in anything it missed by dragging. The Inspector warns when the card has no Buy Button or no Price Text.
4. Save it as a prefab, or keep it as a disabled child of the content, and drag it into **Card Template** on `ShopCatalogView`.

Text fields accept `Text` or `TextMeshProUGUI`, and every field is optional.

**A different card for one product.** Build a second card the same way, save it as a prefab, and drag it into that product's **Card Override** in the IAP tab. That product uses its own card, e.g. a big gift bundle, while the rest keep the template. The override prefab needs a **Shop Product View**; the IAP tab warns if it has none.

**Featured Root** is an extra object shown only for featured products (a glow or frame, for example). **Title Root**, **Sticker Root**, **Badge Root** and **Bonus Root** are hidden automatically when the product does not use them; leave **Title Root** empty to always show the title, e.g. on a vertical card.

### 5.7 A single product anywhere

**GameObject → AdsIAPKit → Shop Product Card** creates one card. Pick its product from the **Product Id** dropdown, which lists your catalog. Use it for a Remove Ads button in your settings screen or a special offer pop-up.

### 5.8 React to purchases

Each `ShopProductView` has two UnityEvents:

| Event | When |
|---|---|
| `onPurchased (string productId)` | After your purchase handler granted the product. Play a sound, update the coin counter, close the pop-up |
| `onPurchaseFailed (string productId, string message)` | The player cancelled or the store failed. Show a message |

Granting itself always happens in your `PurchaseHandler` (section 4.5), never in these events, so the reward is given even when the shop is closed.

---

## 6. Testing

### In the Editor

Without an SDK installed, or in the Editor, the kit runs stubs so you can click through every flow:

- Ads are always "ready", and rewarded ads always reward.
- Purchases call your purchase handler and succeed. Prices show the Fallback Price.

In a build, a missing SDK reports "not initialized", so nothing is ever granted for free.

### Ads on a device

- Keep **Test Mode** on. Clicking real ads on your own app can get your AdMob account suspended.
- For mediation, register your device as a test device and use `OpenAdDebugger()` (section 3.5). With LevelPlay, add it under **Setup → Test devices** in the LevelPlay dashboard, and for Unity Ads under **Monetization → Settings → Test device** in Unity Cloud.

### Purchases on Android

1. Upload the build to **Internal testing** and install it from the Play Store link. Sideloaded builds with a different signature cannot buy.
2. Use a Google account listed under **License testing**. Test purchases show "Test card, always approves".
3. Purchases can take a few hours to work after you create a product.

### Purchases on iOS

1. Sign in with a **sandbox tester** on the device: **Settings → App Store → Sandbox Account**.
2. Run a development or TestFlight build. In sandbox, subscriptions renew every few minutes.

---

## 7. Release checklist

- [ ] **Test Mode** off; real ad unit IDs entered for both platforms
- [ ] AdMob app IDs set in **Assets → Google Mobile Ads → Settings**
- [ ] A consent message published in AdMob **Privacy & messaging**, and a Privacy settings button in your game
- [ ] Mediation groups (AdMob) or network settings (LevelPlay) set up for every installed adapter
- [ ] LevelPlay: Unity Ads set up under **Networks**, with an instance for every ad unit
- [ ] `app-ads.txt` published on your developer website
- [ ] The IAP catalog check shows no errors
- [ ] Every enabled product exists and is active in both stores with the same ID and type
- [ ] `PurchaseHandler` set before IAP initializes, and saves before returning `true`
- [ ] Restore button visible on iOS
- [ ] ATT usage description written in your own words (iOS)
- [ ] Tested a real purchase with a license tester (Android) and a sandbox tester (iOS)

---

## 8. Troubleshooting

| Problem | Fix |
|---|---|
| **Install** fails with "unable to find package" | The registry is unreachable or blocked by a proxy. Check `scopedRegistries` in `Packages/manifest.json`, then **Window → Package Manager → ⋮ → Refresh** |
| Package installed but the window still says missing | Wait for the recompile to finish. LevelPlay needs version 9.0 or newer |
| Ads never initialize on a device | AdMob app IDs missing from Google Mobile Ads Settings, or consent not given (check the log with Verbose Logs on) |
| A mediation network never fills | The adapter is missing (check `OpenAdDebugger()`), or the network is not in a mediation group / not turned on in the dashboard |
| Log says "Unity Ads Game ID is empty" | The Unity Ads provider is active but the Game ID for this platform is blank. Fill it in under **⚫ Unity Ads (direct)** in the Ads tab (section 3.1) |
| LevelPlay fills very few ads | Only ironSource is set up. Set up Unity Ads (and AdMob) under **Setup → Networks** (section 3.2) |
| The LevelPlay dashboard does not load, or ads never load on your Wi-Fi | An ad-blocking DNS on the network blocks LevelPlay's domains. Use a public DNS such as `8.8.8.8` on the computer and Private DNS `dns.google` on the phone |
| Shop shows `…` forever on a device | IAP did not initialize: Unity IAP not installed, IAP disabled, or no internet. With **Initialize IAP** off on the shop, call `IAPManager.Instance.InitializeFromSettings()` yourself |
| Card shows `Unavailable` | The product's ID or type does not match the store, or it is not active (see 5.3) |
| Purchase succeeded but nothing was granted | `PurchaseHandler` was not set, or returned `false`. The purchase is delivered again on the next launch |
| Shop is empty | No enabled products, all are **Hide In Shop**, or **Category** does not match any product |
| Card text is blank with TextMeshPro | Import TMP Essentials: **Window → TextMeshPro → Import TMP Essential Resources** |

More detail on the API is in the [README](../README.md).
