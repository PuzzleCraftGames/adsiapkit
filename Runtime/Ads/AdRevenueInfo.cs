using System;

namespace AdsIAPKit
{
    /// <summary>The kind of ad that earned the revenue.</summary>
    public enum AdFormat { Unknown, Banner, Interstitial, Rewarded, AppOpen }

    /// <summary>How exact the revenue value is, as the network reports it.</summary>
    public enum AdRevenuePrecision { Unknown, Estimated, PublisherProvided, Precise }

    /// <summary>
    /// One paid ad impression, as AdsManager.OnAdRevenuePaid reports it. Fields the network does not
    /// report are null (strings) or Unknown (enums).
    /// </summary>
    public sealed class AdRevenueInfo
    {
        /// <summary>Revenue in whole currency units (not micros), e.g. 0.0012.</summary>
        public double Revenue { get; }

        /// <summary>ISO 4217 currency code, e.g. "USD".</summary>
        public string Currency { get; }

        public AdRevenuePrecision Precision { get; }
        public AdFormat Format { get; }

        /// <summary>The platform that ran the auction: "AdMob" or "LevelPlay".</summary>
        public string AdPlatform { get; }

        /// <summary>The network that served the ad, e.g. "AdMob Network", "Meta Audience Network", "UnityAds".</summary>
        public string AdSource { get; }

        /// <summary>The ad unit ID the ad was requested with, when known.</summary>
        public string AdUnitId { get; }

        /// <summary>The network's name for the ad unit or instance, when known.</summary>
        public string AdUnitName { get; }

        public AdRevenueInfo(double revenue, string currency, AdRevenuePrecision precision, AdFormat format,
                             string adPlatform, string adSource = null, string adUnitId = null, string adUnitName = null)
        {
            Revenue    = double.IsNaN(revenue) || double.IsInfinity(revenue) ? 0d : revenue;
            Currency   = string.IsNullOrEmpty(currency) ? "USD" : currency;
            Precision  = precision;
            Format     = format;
            AdPlatform = adPlatform;
            AdSource   = string.IsNullOrEmpty(adSource) ? null : adSource;
            AdUnitId   = string.IsNullOrEmpty(adUnitId) ? null : adUnitId;
            AdUnitName = string.IsNullOrEmpty(adUnitName) ? null : adUnitName;
        }

        /// <summary>The ad_format value Firebase and most analytics tools expect.</summary>
        public string FormatName
        {
            get
            {
                switch (Format)
                {
                    case AdFormat.Banner:       return "banner";
                    case AdFormat.Interstitial: return "interstitial";
                    case AdFormat.Rewarded:     return "rewarded";
                    case AdFormat.AppOpen:      return "app_open";
                    default:                    return "unknown";
                }
            }
        }

        /// <summary>Reads a network's format name, such as "rewarded_video" or "Interstitial".</summary>
        public static AdFormat ParseFormat(string name)
        {
            if (string.IsNullOrEmpty(name)) return AdFormat.Unknown;
            var n = name.ToLowerInvariant();
            if (n.Contains("interstitial")) return AdFormat.Interstitial;   // before "reward": no rewarded interstitials here
            if (n.Contains("reward"))       return AdFormat.Rewarded;
            if (n.Contains("banner") || n.Contains("mrec")) return AdFormat.Banner;
            if (n.Contains("app_open") || n.Contains("appopen") || n.Contains("app open")) return AdFormat.AppOpen;
            return AdFormat.Unknown;
        }

        public override string ToString() =>
            $"{Revenue:0.######} {Currency} ({Precision}) {FormatName} via {AdPlatform}" +
            (AdSource != null ? $"/{AdSource}" : "") + (AdUnitId != null ? $" [{AdUnitId}]" : "");
    }
}
