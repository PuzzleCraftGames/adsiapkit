namespace AdsIAPKit
{
    /// <summary>
    /// Decides whether returning to the game may show an App Open ad. Kept apart from AdsManager so
    /// the rules can be tested. Returns null when the ad may show, otherwise the reason it may not.
    /// </summary>
    internal static class AppOpenRules
    {
        // Returning from our own full-screen ad looks like a return from the background on Android
        // (the ad is its own activity). Ignore returns this soon after one of our ads closed.
        internal const double AfterOwnAdSeconds = 2.0;

        internal static string ResumeBlock(AppOpenSettings settings, double secondsAway, bool skipRequested,
                                           bool fullScreenAdOpen, double secondsSinceOwnAdClosed, bool purchaseInProgress)
        {
            if (settings == null || !settings.showOnResume) return "Show On Resume is off";
            if (skipRequested)                              return "skipped once by SkipNextAppOpen";
            if (fullScreenAdOpen || secondsSinceOwnAdClosed < AfterOwnAdSeconds)
                return "returning from one of the kit's own ads";
            if (purchaseInProgress)                         return "returning from a store purchase";
            if (secondsAway < settings.minSecondsInBackground)
                return $"in the background {secondsAway:0}s, the limit is {settings.minSecondsInBackground:0}s";
            return null;
        }
    }
}
