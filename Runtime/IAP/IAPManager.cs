using System;
using System.Collections.Generic;
using UnityEngine;

namespace AdsIAPKit
{
    /// <summary>Unity IAP v5 wrapper used by AdsIAPKit.</summary>
    public class IAPManager : MonoBehaviour
    {
        private static IAPManager _instance;
        private IAPConfig _config;
        private bool _isInitializing;
        private readonly Dictionary<string, Action<bool, string>> _pendingPurchases = new Dictionary<string, Action<bool, string>>();

        public static IAPManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("[IAPManager]");
                    _instance = go.AddComponent<IAPManager>();
                    DontDestroyOnLoad(go);
                }
                return _instance;
            }
        }

        public bool IsInitialized { get; private set; }
        public bool IsInitializing => _isInitializing;
        public static event Action OnIAPInitialized;
        public static event Action<string> OnPurchaseSuccess;
        public static event Action<string, string> OnPurchaseFailure;
        /// <summary>
        /// The purchase waits for approval or payment (iOS Ask to Buy, Google Play cash payments).
        /// Nothing is granted yet; once approved it arrives as a normal purchase and OnPurchaseSuccess fires.
        /// </summary>
        public static event Action<string> OnPurchaseDeferred;
        /// <summary>
        /// A non-consumable the player already owned came back from the store (reinstall, new device or
        /// Restore Purchases). It has been granted through PurchaseHandler like a purchase, but
        /// OnPurchaseSuccess does not fire, so the game can skip its "thanks for buying" message.
        /// </summary>
        public static event Action<string> OnPurchaseRestored;

        /// <summary>Message passed to Purchase callbacks for a deferred purchase.</summary>
        public const string DeferredMessage = "Purchase pending approval";

        /// <summary>Message passed to a Purchase callback when that product's purchase is already waiting for the store.</summary>
        public const string PurchaseInProgressMessage = "Purchase already in progress";
        public static event Action<string> OnRestoreSuccess;
        public static event Action OnRestoreFailed;

        /// <summary>
        /// Grants the product to the player and returns true once it is saved.
        /// A purchase is only confirmed with the store after this returns true; otherwise it stays
        /// pending and is delivered again on the next launch, so the player never loses it.
        /// </summary>
        /// <remarks>
        /// Removing ads is done by the kit: once this returns true for a product that removes ads,
        /// <see cref="AdsManager.AdsRemoved"/> turns on. A Remove Ads product needs no handler at all.
        /// </remarks>
        public static Func<string, bool> PurchaseHandler { get; set; }

#if UNITY_IAP_ENABLED
        private UnityEngine.Purchasing.StoreController _controller;
        private bool _restoreAwaitingFetch;
#endif

        // Supports Enter Play Mode without a domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            PurchaseHandler = null;
            OnIAPInitialized = null;
            OnPurchaseSuccess = null;
            OnPurchaseFailure = null;
            OnPurchaseDeferred = null;
            OnPurchaseRestored = null;
            OnRestoreSuccess = null;
            OnRestoreFailed = null;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            DontDestroyOnLoad(gameObject);
        }

        /// <summary>Initializes with the catalog in AdsIAPSettings. Safe to call more than once.</summary>
        public void InitializeFromSettings()
        {
            var settings = AdsIAPSettings.Instance;
            if (settings != null && settings.iapConfig != null) Initialize(settings.iapConfig);
            else Debug.LogWarning("[AdsIAPKit] No IAP Config in AdsIAPSettings. Open Tools > AdsIAPKit > Setup Window.");
        }

        public void Initialize(IAPConfig config)
        {
            _config = config;
            if (config == null || !config.enableIAP || _isInitializing || IsInitialized) return;

#if UNITY_IAP_ENABLED
            _isInitializing = true;
            InitializeIAP5Async();
#else
            Debug.LogWarning("[AdsIAPKit] Unity IAP not found. Install 'com.unity.purchasing' from Package Manager.");
            IsInitialized = Application.isEditor; // stub mode only in the Editor, never grant free items in a build
#endif
        }

#if UNITY_IAP_ENABLED
        private async void InitializeIAP5Async()
        {
            try
            {
                _controller = UnityEngine.Purchasing.UnityIAPServices.StoreController();
                _controller.OnPurchasePending += OnPurchasePending;
                _controller.OnPurchaseFailed += OnPurchaseFailed;
                _controller.OnPurchaseDeferred += OnPurchaseDeferredByStore;
                _controller.OnProductsFetched += OnProductsFetched;
                _controller.OnProductsFetchFailed += OnProductsFetchFailed;
                _controller.OnPurchasesFetched += OnPurchasesFetched;
                _controller.OnPurchasesFetchFailed += OnPurchasesFetchFailed;
                _controller.OnPurchaseConfirmed += OnPurchaseConfirmed;
                _controller.OnStoreDisconnected += OnStoreDisconnected;
#if UNITY_IAP_5_2_OR_NEWER
                _controller.OnStoreConnected += OnStoreConnected;
#endif
                await _controller.Connect();

                var definitions = new List<UnityEngine.Purchasing.ProductDefinition>();
                foreach (var product in _config.products)
                {
                    if (!product.isEnabled) continue;
#if UNITY_ANDROID
                    var storeId = product.GetAndroidId();
#elif UNITY_IOS
                    var storeId = product.GetIOSId();
#else
                    var storeId = product.id;
#endif
                    definitions.Add(new UnityEngine.Purchasing.ProductDefinition(product.id, storeId,
                        (UnityEngine.Purchasing.ProductType)(int)product.productType));
                }

                if (definitions.Count == 0)
                {
                    Debug.LogWarning("[AdsIAPKit] No enabled IAP products are configured.");
                    IsInitialized = true;
                    _isInitializing = false;
                    OnIAPInitialized?.Invoke();
                    return;
                }
                _controller.FetchProducts(definitions);
            }
            catch (Exception exception)
            {
                _isInitializing = false;
                Debug.LogError($"[AdsIAPKit] IAP initialization failed: {exception.Message}");
            }
        }

        private void OnProductsFetched(List<UnityEngine.Purchasing.Product> products)
        {
            IsInitialized = true;
            _isInitializing = false;
            AdsIAPSettings.Log($"IAP initialized with {products.Count} product(s).");
            OnIAPInitialized?.Invoke();
            _controller.FetchPurchases();
        }

        // Unity IAP warns in the console when Connect or ConfirmPurchase is called with no listener for these.
        private void OnStoreConnected() => AdsIAPSettings.Log("IAP store connected.");

        private void OnStoreDisconnected(UnityEngine.Purchasing.StoreConnectionFailureDescription failure) =>
            Debug.LogWarning($"[AdsIAPKit] The store disconnected: {failure?.message}");

        private void OnPurchaseConfirmed(UnityEngine.Purchasing.Order order) { }

        private void OnProductsFetchFailed(UnityEngine.Purchasing.ProductFetchFailed failure)
        {
            _isInitializing = false;
            Debug.LogError($"[AdsIAPKit] Product fetch failed: {failure.FailureReason}");
        }

        private void OnPurchasesFetched(UnityEngine.Purchasing.Orders orders)
        {
            foreach (var order in orders.ConfirmedOrders) MarkOrderProductsAsOwned(order);
            foreach (var order in orders.PendingOrders) OnPurchasePending(order);
            FinishRestore();
        }

        private void OnPurchasesFetchFailed(UnityEngine.Purchasing.PurchasesFetchFailureDescription failure)
        {
            Debug.LogWarning($"[AdsIAPKit] Existing purchases could not be restored: {failure.Message}");
            FinishRestore();
        }

        // OnRestoreSuccess fires once the restored orders were granted, so listeners see the new ownership.
        private void FinishRestore()
        {
            if (!_restoreAwaitingFetch) return;
            _restoreAwaitingFetch = false;
            OnRestoreSuccess?.Invoke("restored");
        }

        private void OnPurchasePending(UnityEngine.Purchasing.PendingOrder order)
        {
            var items = order.CartOrdered.Items();
            if (items == null || items.Count == 0) { _controller.ConfirmPurchase(order); return; }

            var allGranted = true;
            foreach (var item in items)
            {
                var id = item.Product.definition.id;
                if (!GrantProduct(id))
                {
                    allGranted = false;
                    continue;
                }
                if (item.Product.definition.type != UnityEngine.Purchasing.ProductType.Consumable)
                    MarkOwned(id);
                if (_pendingPurchases.TryGetValue(id, out var callback))
                {
                    callback.Invoke(true, "");
                    _pendingPurchases.Remove(id);
                }
                AdsIAPSettings.Log($"Purchase success: {id}");
                OnPurchaseSuccess?.Invoke(id);
            }

            // Leave the order pending if anything was not granted; the store delivers it again later.
            if (allGranted) _controller.ConfirmPurchase(order);
            else Debug.LogWarning("[AdsIAPKit] Purchase not confirmed because it could not be granted yet.");
        }

        private void OnPurchaseDeferredByStore(UnityEngine.Purchasing.DeferredOrder order)
        {
            var items = order.CartOrdered.Items();
            if (items == null) return;
            foreach (var item in items)
            {
                var id = item.Product.definition.id;
                if (_pendingPurchases.TryGetValue(id, out var callback))
                {
                    callback.Invoke(false, DeferredMessage);
                    _pendingPurchases.Remove(id);
                }
                AdsIAPSettings.Log($"Purchase deferred: {id}");
                OnPurchaseDeferred?.Invoke(id);
            }
        }

        private void OnPurchaseFailed(UnityEngine.Purchasing.FailedOrder failedOrder)
        {
            var items = failedOrder.CartOrdered.Items();
            var id = items != null && items.Count > 0 ? items[0].Product.definition.id : "unknown";
            var message = string.IsNullOrEmpty(failedOrder.Details) ? failedOrder.FailureReason.ToString() : failedOrder.Details;
            if (_pendingPurchases.TryGetValue(id, out var callback))
            {
                callback.Invoke(false, message);
                _pendingPurchases.Remove(id);
            }
            AdsIAPSettings.Log($"Purchase failed: {id} — {message}");
            OnPurchaseFailure?.Invoke(id, message);
        }

        // Confirmed orders the store returns at startup or after Restore Purchases. A non-consumable the
        // device has not granted yet (reinstall, new device) is granted again through PurchaseHandler,
        // so entitlements such as Remove Ads come back, not just the shop's "Owned" label.
        private void MarkOrderProductsAsOwned(UnityEngine.Purchasing.Order order)
        {
            var items = order.CartOrdered.Items();
            if (items == null) return;
            foreach (var item in items)
            {
                var id = item.Product.definition.id;
                var type = item.Product.definition.type;

                // Subscription expiry is not tracked, so a confirmed subscription is never granted here:
                // an expired one would otherwise hand out its reward for good. It keeps the owned flag only.
                if (type == UnityEngine.Purchasing.ProductType.Subscription) { SetOwnedFlag(id); continue; }
                if (type != UnityEngine.Purchasing.ProductType.NonConsumable) continue;
                if (IsGrantedOnDevice(id)) continue;

                // Owned before 1.5.2, which did not record grants: bought ones were granted, but restored ones
                // were only marked owned. Grant again only rewards that are safe to apply twice.
                if (IsOwnedOnDevice(id) && !IsSafeToGrantAgain(id)) { MarkOwned(id); continue; }

                if (!GrantProduct(id)) continue; // try again on the next launch
                MarkOwned(id);
                AdsIAPSettings.Log($"Purchase restored: {id}");
                OnPurchaseRestored?.Invoke(id);
            }
        }

        // Remove Ads and feature unlocks only switch something on, so granting them twice changes nothing.
        private bool IsSafeToGrantAgain(string productId)
        {
            var product = _config?.GetProduct(productId);
            return product != null && (product.RemovesAds() || product.rewardType == RewardType.Feature);
        }
#endif

        private static bool GrantProduct(string productId) => GrantProduct(productId, FindProduct(productId));

        // Runs PurchaseHandler, then turns ads off for a product that removes them.
        internal static bool GrantProduct(string productId, IAPProduct product)
        {
            bool granted;
            if (PurchaseHandler != null)
            {
                try { granted = PurchaseHandler(productId); }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                    granted = false;
                }
            }
            else if (product != null && product.rewardType == RewardType.RemoveAds && KitRemovesAds(product))
            {
                // Remove Ads grants nothing else, so the kit can grant it without a handler.
                granted = true;
            }
            else
            {
                Debug.LogWarning($"[AdsIAPKit] No PurchaseHandler set, cannot grant {productId}.");
                granted = false;
            }

            if (granted && product != null && KitRemovesAds(product)) AdsManager.SetAdsRemoved(true);
            return granted;
        }

        /// <summary>
        /// True when the kit turns ads off for this product. Subscriptions are left out: the kit does not
        /// track their expiry, so No Ads would never end. Handle a subscription's No Ads in your own code.
        /// </summary>
        internal static bool KitRemovesAds(IAPProduct product) =>
            product != null && product.RemovesAds() && product.productType != IAPProductType.Subscription;

        private static IAPProduct FindProduct(string productId)
        {
            var config = _instance != null && _instance._config != null
                ? _instance._config
                : AdsIAPSettings.Instance != null ? AdsIAPSettings.Instance.iapConfig : null;
            return config != null ? config.GetProduct(productId) : null;
        }

        private static bool IsOwnedOnDevice(string productId) => PlayerPrefs.GetInt($"IAP_{productId}", 0) == 1;
        // Set only once PurchaseHandler granted the product, unlike the owned flag before 1.5.2.
        private static bool IsGrantedOnDevice(string productId) => PlayerPrefs.GetInt($"IAP_granted_{productId}", 0) == 1;

        private static void SetOwnedFlag(string productId)
        {
            if (IsOwnedOnDevice(productId)) return;
            PlayerPrefs.SetInt($"IAP_{productId}", 1);
            PlayerPrefs.Save();
        }

        // Call only after PurchaseHandler returned true.
        private static void MarkOwned(string productId)
        {
            PlayerPrefs.SetInt($"IAP_{productId}", 1);
            PlayerPrefs.SetInt($"IAP_granted_{productId}", 1);
            PlayerPrefs.Save();
        }

        public void Purchase(string productId, Action<bool, string> onResult = null)
        {
            if (!IsInitialized) { onResult?.Invoke(false, "IAP not initialized"); return; }
            // A second tap while the store is still busy with this product: keep the first caller's callback.
            if (_pendingPurchases.ContainsKey(productId))
            {
                AdsIAPSettings.Log($"Purchase of {productId} is already in progress.");
                onResult?.Invoke(false, PurchaseInProgressMessage);
                return;
            }
            // Tracked with or without a callback, so IsPurchaseInProgress (and App Open ads) know the store is open.
            _pendingPurchases[productId] = onResult ?? ((_, __) => { });

#if UNITY_IAP_ENABLED
            var product = _controller.GetProductById(productId);
            if (product != null && product.availableToPurchase) _controller.PurchaseProduct(product);
            else
            {
                onResult?.Invoke(false, "Product unavailable");
                _pendingPurchases.Remove(productId);
            }
#else
            // Editor stub (see Initialize): grant through the same path as a real purchase.
            var granted = GrantProduct(productId);
            onResult?.Invoke(granted, granted ? "" : "Not granted");
            _pendingPurchases.Remove(productId);
            if (granted) OnPurchaseSuccess?.Invoke(productId);
#endif
        }

        public void RestorePurchases()
        {
            AdsManager.SkipNextAppOpenIfRunning(); // iOS asks for the Apple ID, which pauses the game
#if UNITY_IAP_ENABLED
            if (!IsInitialized) { OnRestoreFailed?.Invoke(); return; }
            _controller.RestoreTransactions((success, message) =>
            {
                if (success)
                {
                    AdsIAPSettings.Log("Restore complete.");
                    // Delivers the restored orders to OnPurchasesFetched, which then fires OnRestoreSuccess.
                    _restoreAwaitingFetch = true;
                    _controller.FetchPurchases();
                }
                else
                {
                    Debug.LogWarning($"[AdsIAPKit] Restore failed: {message}");
                    OnRestoreFailed?.Invoke();
                }
            });
#else
            // Editor stub: nothing to restore, but report back so a waiting shop does not hang.
            Debug.LogWarning("[AdsIAPKit] Restore needs Unity IAP. Install 'com.unity.purchasing' from Package Manager.");
            if (Application.isEditor) OnRestoreSuccess?.Invoke("restored");
            else OnRestoreFailed?.Invoke();
#endif
        }

        /// <summary>True when the store returned the product and it can be bought now.</summary>
        public bool IsAvailable(string productId)
        {
            if (!IsInitialized) return false;
#if UNITY_IAP_ENABLED
            var product = _controller.GetProductById(productId);
            return product != null && product.availableToPurchase;
#else
            return _config?.GetProduct(productId) != null;
#endif
        }

        /// <summary>True while a purchase of this product is waiting for the store.</summary>
        public bool IsPurchaseInProgress(string productId) => _pendingPurchases.ContainsKey(productId);

        // True while any purchase is waiting for the store, whose dialog sends the game to the background.
        internal static bool AnyPurchaseInProgress => _instance != null && _instance._pendingPurchases.Count > 0;

        public bool IsPurchased(string productId)
        {
            return PlayerPrefs.GetInt($"IAP_{productId}", 0) == 1;
        }

        public string GetLocalizedPrice(string productId)
        {
#if UNITY_IAP_ENABLED
            if (!IsInitialized) return "";
            return _controller.GetProductById(productId)?.metadata.localizedPriceString ?? "";
#else
            return _config?.GetProduct(productId)?.displayPrice ?? "";
#endif
        }
    }
}
