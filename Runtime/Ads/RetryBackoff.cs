using UnityEngine;

namespace AdsIAPKit
{
    /// <summary>
    /// Wait time before reloading an ad that failed to load: 30s, then 60s, 120s and 240s, then
    /// 300s for every later failure, until a load succeeds and the wait goes back to 30s.
    /// </summary>
    internal sealed class RetryBackoff
    {
        internal const float FirstDelay = 30f;
        internal const float MaxDelay   = 300f;

        private int _failures;

        /// <summary>Counts a failed load and returns how long to wait before the next try.</summary>
        public float NextDelay()
        {
            var delay = Mathf.Min(FirstDelay * Mathf.Pow(2f, _failures), MaxDelay);
            if (delay < MaxDelay) _failures++;
            return delay;
        }

        /// <summary>Call when a load succeeds.</summary>
        public void Reset() => _failures = 0;
    }
}
