using System;
using System.Reflection;
using UnityEngine;

namespace AdsIAPKit
{
    /// <summary>
    /// Logs each paid impression to Firebase Analytics as an ad_impression event, when Log To Firebase is on.
    /// Firebase is found by reflection, so the kit needs no reference to it and works without it.
    /// </summary>
    internal static class FirebaseAdRevenue
    {
        internal const string EventName = "ad_impression";

        private static bool       _resolved;
        private static MethodInfo _logEvent;
        private static Type       _parameterType;
        private static bool       _warned;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _resolved = false;
            _logEvent = null;
            _parameterType = null;
            _warned = false;
        }

        /// <summary>The event parameters, in the names Firebase's ad revenue reports read.</summary>
        internal static (string name, object value)[] BuildParameters(AdRevenueInfo info) => new (string, object)[]
        {
            ("ad_platform",  info.AdPlatform ?? "unknown"),
            ("ad_source",    info.AdSource ?? info.AdPlatform ?? "unknown"),
            ("ad_format",    info.FormatName),
            ("ad_unit_name", info.AdUnitName ?? info.AdUnitId ?? "unknown"),
            ("currency",     info.Currency),
            ("value",        info.Revenue),
        };

        internal static void Log(AdRevenueInfo info)
        {
            if (info == null || !Resolve()) return;
            try
            {
                var parameters = BuildParameters(info);
                var array = Array.CreateInstance(_parameterType, parameters.Length);
                for (var i = 0; i < parameters.Length; i++)
                    array.SetValue(Activator.CreateInstance(_parameterType, parameters[i].name, parameters[i].value), i);
                _logEvent.Invoke(null, new object[] { EventName, array });
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[AdsIAPKit] Could not log ad revenue to Firebase: {exception.GetBaseException().Message}");
            }
        }

        private static bool Resolve()
        {
            if (_resolved) return _logEvent != null;
            _resolved = true;

            var analytics  = FindType("Firebase.Analytics.FirebaseAnalytics");
            _parameterType = FindType("Firebase.Analytics.Parameter");
            if (analytics != null && _parameterType != null)
            {
                var arrayType = _parameterType.MakeArrayType();
                _logEvent = analytics.GetMethod("LogEvent", BindingFlags.Public | BindingFlags.Static,
                                                null, new[] { typeof(string), arrayType }, null);
            }

            if (_logEvent == null && !_warned)
            {
                _warned = true;
                Debug.LogWarning("[AdsIAPKit] Log Ad Revenue To Firebase is on, but Firebase Analytics was not found. " +
                                 "Import the Firebase Analytics SDK, or turn the setting off.");
            }
            return _logEvent != null;
        }

        private static Type FindType(string fullName)
        {
            var type = Type.GetType(fullName + ", Firebase.Analytics");
            if (type != null) return type;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                type = assembly.GetType(fullName);
                if (type != null) return type;
            }
            return null;
        }
    }
}
