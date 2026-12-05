using System;
using UnityEngine;

#if UNITY_IOS && ATT_SUPPORT_ENABLED
using Unity.Advertisement.IosSupport;
#endif

namespace AdsIAPKit
{
    /// <summary>
    /// Owns the iOS App Tracking Transparency request for AdsIAPKit.
    /// Requires the "com.unity.ads.ios-support" package; without it the request is skipped.
    /// The ads providers ask through <see cref="AdsStartGate"/>, after UMP consent and before the ads SDK starts.
    /// </summary>
    public static class AttTracking
    {
        /// <summary>How long to wait for the user's answer before ads start anyway.</summary>
        public const float AnswerTimeoutSeconds = 30f;

        private const float PollIntervalSeconds = 0.25f;

        /// <summary>
        /// True on an iOS device when ATT is on in the settings, the ATT package is installed and the user
        /// has not answered the prompt yet. Always false on Android and in the Editor.
        /// </summary>
        public static bool IsRequestNeeded(AdsConfig config)
        {
#if UNITY_IOS && ATT_SUPPORT_ENABLED
            return config != null && config.enableATT && Application.platform == RuntimePlatform.IPhonePlayer &&
                   ATTrackingStatusBinding.GetAuthorizationTrackingStatus() ==
                   ATTrackingStatusBinding.AuthorizationTrackingStatus.NOT_DETERMINED;
#else
            return false;
#endif
        }

        /// <summary>Shows the ATT prompt when <see cref="IsRequestNeeded"/>, without waiting for the answer.</summary>
        public static void RequestIfNeeded(AdsConfig config)
        {
#if UNITY_IOS && ATT_SUPPORT_ENABLED
            if (IsRequestNeeded(config))
                ATTrackingStatusBinding.RequestAuthorizationTracking();
#endif
        }

        /// <summary>
        /// Shows the ATT prompt when <see cref="IsRequestNeeded"/> and runs <paramref name="onDone"/> on the main
        /// thread once the user answers, or after <see cref="AnswerTimeoutSeconds"/>. Runs it at once when no
        /// prompt is needed.
        /// </summary>
        public static void Request(AdsConfig config, Action onDone)
        {
#if UNITY_IOS && ATT_SUPPORT_ENABLED
            if (IsRequestNeeded(config))
            {
                AdsIAPSettings.Log("Requesting App Tracking Transparency.");
                ATTrackingStatusBinding.RequestAuthorizationTracking();
                // The binding has no callback: poll the status until the user answers.
                var deadline = Time.realtimeSinceStartup + AnswerTimeoutSeconds;
                AdsManager.RunDelayed(PollIntervalSeconds, () => WaitForAnswer(deadline, onDone));
                return;
            }
#endif
            onDone?.Invoke();
        }

#if UNITY_IOS && ATT_SUPPORT_ENABLED
        private static void WaitForAnswer(float deadline, Action onDone)
        {
            var status = ATTrackingStatusBinding.GetAuthorizationTrackingStatus();
            if (status != ATTrackingStatusBinding.AuthorizationTrackingStatus.NOT_DETERMINED)
            {
                AdsIAPSettings.Log($"App Tracking Transparency answer: {status}");
                onDone?.Invoke();
                return;
            }

            if (Time.realtimeSinceStartup >= deadline)
            {
                Debug.LogWarning($"[AdsIAPKit] No App Tracking Transparency answer after {AnswerTimeoutSeconds:0}s; starting ads anyway.");
                onDone?.Invoke();
                return;
            }

            AdsManager.RunDelayed(PollIntervalSeconds, () => WaitForAnswer(deadline, onDone));
        }
#endif
    }
}
