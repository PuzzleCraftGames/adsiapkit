namespace AdsIAPKit
{
    /// <summary>
    /// Applies <see cref="InterstitialLimits"/> to ShowInterstitial calls. Times are seconds since the
    /// game started (Time.realtimeSinceStartup), passed in so the rules can be tested.
    /// </summary>
    internal sealed class InterstitialLimiter
    {
        private readonly InterstitialLimits _limits;
        private int   _callsSinceLastAd;
        private int   _shownThisSession;
        private float _lastAdEnd = float.NegativeInfinity;

        public InterstitialLimiter(InterstitialLimits limits)
        {
            _limits = limits ?? new InterstitialLimits();
        }

        public int ShownThisSession => _shownThisSession;

        /// <summary>
        /// Counts a ShowInterstitial call and says whether the limits allow an ad now.
        /// When they don't, <paramref name="reason"/> says which limit stopped it.
        /// </summary>
        public bool RegisterCall(float now, out string reason)
        {
            _callsSinceLastAd++;
            return Allows(now, _callsSinceLastAd, out reason);
        }

        /// <summary>Whether the next ShowInterstitial call would be allowed, without counting a call.</summary>
        public bool WouldAllow(float now) => Allows(now, _callsSinceLastAd + 1, out _);

        /// <summary>Call when an interstitial starts to show.</summary>
        public void OnShown()
        {
            _shownThisSession++;
            _callsSinceLastAd = 0;
        }

        /// <summary>Call when a full-screen ad closes; the time between interstitials counts from here.</summary>
        public void OnAdFinished(float now) => _lastAdEnd = now;

        /// <summary>Call when a rewarded ad closes.</summary>
        public void OnRewardedFinished(float now)
        {
            if (_limits.rewardedRestartsTimer) _lastAdEnd = now;
        }

        private bool Allows(float now, int calls, out string reason)
        {
            if (_limits.maxPerSession > 0 && _shownThisSession >= _limits.maxPerSession)
            {
                reason = $"{_limits.maxPerSession} interstitial(s) already shown this session";
                return false;
            }
            if (now < _limits.noAdsForFirstSeconds)
            {
                reason = $"no interstitials in the first {_limits.noAdsForFirstSeconds:0}s ({_limits.noAdsForFirstSeconds - now:0}s left)";
                return false;
            }
            var sinceLast = now - _lastAdEnd;
            if (_limits.minSecondsBetween > 0f && sinceLast < _limits.minSecondsBetween)
            {
                reason = $"last ad closed {sinceLast:0}s ago, the limit is {_limits.minSecondsBetween:0}s";
                return false;
            }
            var every = _limits.showEveryNthCall < 1 ? 1 : _limits.showEveryNthCall;
            if (calls < every)
            {
                reason = $"call {calls} of {every}";
                return false;
            }
            reason = null;
            return true;
        }
    }
}
