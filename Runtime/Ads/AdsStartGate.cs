using System;

namespace AdsIAPKit
{
    /// <summary>
    /// Puts the start of an ads SDK in Google's recommended order: UMP consent (with its IDFA explainer)
    /// → iOS App Tracking Transparency prompt → ads SDK start. The steps are passed in, so the order can be
    /// tested without any SDK. All calls run on the main thread.
    /// </summary>
    internal sealed class AdsStartGate
    {
        private readonly Func<bool>     _isAttRequestNeeded;
        private readonly Action<Action> _requestAtt;
        private readonly Action         _startSdk;

        private bool _attRequested;
        private bool _attDone;

        /// <param name="isAttRequestNeeded">True when the ATT prompt still has to be shown.</param>
        /// <param name="requestAtt">Shows the ATT prompt and runs its argument once the user answered (or it timed out).</param>
        /// <param name="startSdk">Starts the ads SDK when consent allows it. Must be safe to run more than once.</param>
        public AdsStartGate(Func<bool> isAttRequestNeeded, Action<Action> requestAtt, Action startSdk)
        {
            _isAttRequestNeeded = isAttRequestNeeded ?? (() => false);
            _requestAtt         = requestAtt ?? (done => done());
            _startSdk           = startSdk ?? (() => { });
        }

        /// <summary>
        /// Starts everything for a game for which UMP is not used, or reports a UMP consent result.
        /// <paramref name="consentDone"/> is true once the consent update and form are finished, and false for
        /// the early report UMP gives when consent from an earlier session already allows ads.
        /// </summary>
        public void OnConsent(bool consentDone)
        {
            if (_attDone) { _startSdk(); return; }

            if (!_isAttRequestNeeded())
            {
                _attDone = true;
                _startSdk();
                return;
            }

            // The prompt is still to come: wait for the consent form to finish, then ask once.
            if (!consentDone || _attRequested) return;
            _attRequested = true;
            _requestAtt(() =>
            {
                _attDone = true;
                _startSdk();
            });
        }

        /// <summary>Runs the start sequence for a provider: consent (when GDPR Consent is on), then ATT, then the SDK.</summary>
        /// <param name="startSdk">With GDPR Consent on, starts the SDK only when UMP allows ad requests.</param>
        public static AdsStartGate Run(AdsConfig config, Action startSdk)
        {
            var gate = new AdsStartGate(
                () => AttTracking.IsRequestNeeded(config),
                done => AttTracking.Request(config, done),
                startSdk);

            if (config != null && config.enableGDPRConsent)
                UmpConsent.Gather(gate.OnConsent);
            else
                gate.OnConsent(true);
            return gate;
        }
    }
}
