using System;
using UnityEngine;

#if ADMOB_ENABLED
using GoogleMobileAds.Ump.Api;
#endif

namespace AdsIAPKit
{
    /// <summary>
    /// Google User Messaging Platform (UMP) consent, shared by every ad provider. UMP is a Google-certified
    /// IAB TCF consent platform and ships in the Google Mobile Ads package (<c>com.google.ads.mobile</c>).
    /// Without that package, <see cref="IsSupported"/> is false and the other members do nothing.
    /// </summary>
    public static class UmpConsent
    {
        /// <summary>True when the Google Mobile Ads package (which contains UMP) is installed.</summary>
        public static bool IsSupported =>
#if ADMOB_ENABLED
            true;
#else
            false;
#endif

        /// <summary>
        /// Updates the consent information and shows Google's consent form when the user must answer it (EEA/UK).
        /// <paramref name="onConsentChanged"/> runs on the main thread: right away when consent from an earlier
        /// session already allows ads, and again once the update and the form are done (also after an error).
        /// Check <see cref="CanRequestAds"/> in it, and make the work it starts safe to run twice.
        /// </summary>
        public static void Gather(Action onConsentChanged) =>
            Gather(onConsentChanged == null ? (Action<bool>)null : _ => onConsentChanged());

        /// <summary>
        /// Same as <see cref="Gather(Action)"/>, but tells the callback which report it is: false for the early
        /// one (consent from an earlier session), true once the update and the form are done.
        /// </summary>
        internal static void Gather(Action<bool> onConsentChanged)
        {
#if ADMOB_ENABLED
            // Consent from a previous session lets ads start without waiting for the form.
            if (ConsentInformation.CanRequestAds()) onConsentChanged?.Invoke(false);

            ConsentInformation.Update(new ConsentRequestParameters(), updateError =>
                AdsManager.RunOnMainThread(() =>
                {
                    if (updateError != null)
                    {
                        Debug.LogWarning($"[AdsIAPKit] Consent info update failed: {updateError.Message}");
                        onConsentChanged?.Invoke(true);
                        return;
                    }

                    ConsentForm.LoadAndShowConsentFormIfRequired(formError =>
                        AdsManager.RunOnMainThread(() =>
                        {
                            if (formError != null)
                                Debug.LogWarning($"[AdsIAPKit] Consent form failed: {formError.Message}");
                            onConsentChanged?.Invoke(true);
                        }));
                }));
#else
            Debug.LogWarning("[AdsIAPKit] GDPR Consent needs Google UMP from the Google Mobile Ads package " +
                             "(com.google.ads.mobile). No consent form is shown.");
            onConsentChanged?.Invoke(true);
#endif
        }

        /// <summary>
        /// True when ads may be requested: consent was given or is not needed. Always true without UMP,
        /// so a game without the package keeps its ads.
        /// </summary>
        public static bool CanRequestAds =>
#if ADMOB_ENABLED
            ConsentInformation.CanRequestAds();
#else
            true;
#endif

        /// <summary>True when the user must be offered a way to change consent (e.g. a Privacy settings button).</summary>
        public static bool IsPrivacyOptionsRequired =>
#if ADMOB_ENABLED
            ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;
#else
            false;
#endif

        /// <summary>Re-opens the consent form. <paramref name="onClosed"/> runs on the main thread.</summary>
        public static void ShowPrivacyOptions(Action onClosed = null)
        {
#if ADMOB_ENABLED
            ConsentForm.ShowPrivacyOptionsForm(error =>
                AdsManager.RunOnMainThread(() =>
                {
                    if (error != null)
                        Debug.LogWarning($"[AdsIAPKit] Privacy options form failed: {error.Message}");
                    onClosed?.Invoke();
                }));
#else
            onClosed?.Invoke();
#endif
        }

        // ── GDPR consent from the IAB TCF strings ─────────────────────────────
        private const string GdprAppliesKey     = "IABTCF_gdprApplies";
        private const string PurposeConsentsKey = "IABTCF_PurposeConsents";

        /// <summary>
        /// The user's GDPR choice as UMP stored it on the device: true when they consented to TCF purpose 1
        /// (store and access information on a device), false when they did not, and null when GDPR does not
        /// apply to them or no choice is stored yet. Networks that need a plain consent flag get it from here.
        /// </summary>
        public static bool? GetGdprConsent()
        {
            ReadTcf(out var gdprApplies, out var purposeConsents);
            return GdprConsentFromTcf(gdprApplies, purposeConsents);
        }

        /// <summary>
        /// Turns the stored TCF values into a consent flag. <paramref name="gdprApplies"/> is
        /// <c>IABTCF_gdprApplies</c> (1 = applies, 0 = does not, -1 = not stored) and
        /// <paramref name="purposeConsents"/> is <c>IABTCF_PurposeConsents</c>, one '0' or '1' per purpose.
        /// </summary>
        public static bool? GdprConsentFromTcf(int gdprApplies, string purposeConsents)
        {
            if (gdprApplies != 1) return null;
            if (string.IsNullOrEmpty(purposeConsents)) return null; // the user has not answered yet
            return purposeConsents[0] == '1';
        }

        private static void ReadTcf(out int gdprApplies, out string purposeConsents)
        {
            gdprApplies = -1;
            purposeConsents = null;
#if UNITY_ANDROID && !UNITY_EDITOR
            // UMP writes to the app's default SharedPreferences, which Unity's PlayerPrefs does not read.
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    var prefsName = activity.Call<string>("getPackageName") + "_preferences";
                    using (var prefs = activity.Call<AndroidJavaObject>("getSharedPreferences", prefsName, 0))
                    {
                        gdprApplies = prefs.Call<int>("getInt", GdprAppliesKey, -1);
                        purposeConsents = prefs.Call<string>("getString", PurposeConsentsKey, "");
                    }
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[AdsIAPKit] Could not read the TCF consent: {exception.Message}");
            }
#elif UNITY_IOS && !UNITY_EDITOR
            // On iOS, PlayerPrefs is NSUserDefaults.standardUserDefaults, where UMP writes the TCF keys.
            gdprApplies = PlayerPrefs.GetInt(GdprAppliesKey, -1);
            purposeConsents = PlayerPrefs.GetString(PurposeConsentsKey, "");
#endif
        }
    }
}
