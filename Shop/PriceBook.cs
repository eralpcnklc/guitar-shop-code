using System;
using System.Collections.Generic;
using GuitarShop.Core;
using GuitarShop.Items;
using GuitarShop.Player;
using Unity.Netcode;
using UnityEngine;

namespace GuitarShop.Shop
{
    /// <summary>
    /// Ürünlerin satış fiyatları (ürün bazında, yuva bazında değil).
    ///
    /// Host'ta tutulan ve senkronlanan: sadece önerilen fiyattan (BasePrice) FARKLI olan fiyatlar,
    /// tek bir NetworkList'te (sadece host yazar). Listede olmayan ürünün fiyatı BasePrice'tır.
    /// Geç katılan oyuncu listeyi spawn verisiyle alır.
    /// Client fiyat değiştirmek için RPC gönderir; host ürünü ve 1 ile üst sınır arasında olduğunu kontrol eder.
    /// Sahnedeki "ShopSystems" NetworkObject'inde durur.
    /// </summary>
    public class PriceBook : NetworkBehaviour
    {
        public static PriceBook Instance { get; private set; }

        /// <summary>
        /// Bir ürünün fiyatı değişti (herkeste). 0 = hepsi (spawn / ilk senkron / bağlantı kesilmesi).
        /// Statik: etiketler PriceBook'tan önce de oluşsa abone olabilsin.
        /// </summary>
        public static event Action<int> PricesChanged;

        public const int MinPrice = 1;
        public const int AbsoluteMaxPrice = 9_999_999;

        [SerializeField] private ProductDatabase database;

        [Tooltip("Üst sınır = max(önerilen, toptan) × bu sayı. Host ve client aynı değeri kullanır.")]
        [SerializeField, Min(1)] private int maxPriceMultiplier = 10;

        [Tooltip("Aynı oyuncunun iki fiyat değişikliği arasındaki en kısa süre (çift tıklama koruması).")]
        [SerializeField, Min(0f)] private float changeCooldown = 0.2f;

        private readonly NetworkList<ProductPrice> _prices = new NetworkList<ProductPrice>(
            null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        // Yerel arama tablosu (listeden türetilir).
        private readonly Dictionary<int, int> _lookup = new Dictionary<int, int>();

        // Sadece host
        private readonly Dictionary<ulong, float> _lastChangeTime = new Dictionary<ulong, float>();

        public ProductDatabase Database => database;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogError($"[{nameof(PriceBook)}] Sahnede birden fazla PriceBook var.", this);
                return;
            }
            Instance = this;
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            if (database == null) Debug.LogError($"[{nameof(PriceBook)}] ProductDatabase atanmamış.", this);

            // İleride kayıt sistemi gelince kayıttaki fiyatlar burada (host) listeye yazılacak.
            _prices.OnListChanged += HandleListChanged;
            RebuildLookup();
            PricesChanged?.Invoke(0);
        }

        public override void OnNetworkDespawn()
        {
            _prices.OnListChanged -= HandleListChanged;
            _lookup.Clear();
            _lastChangeTime.Clear();
            PricesChanged?.Invoke(0);
        }

        private void HandleListChanged(NetworkListEvent<ProductPrice> change)
        {
            RebuildLookup();
            bool single = change.Type == NetworkListEvent<ProductPrice>.EventType.Value ||
                          change.Type == NetworkListEvent<ProductPrice>.EventType.Add;
            PricesChanged?.Invoke(single ? change.Value.ProductId : 0);
        }

        private void RebuildLookup()
        {
            _lookup.Clear();
            if (!IsSpawned) return;
            foreach (ProductPrice entry in _prices) _lookup[entry.ProductId] = entry.Price;
        }

        // ================= Okuma (herkes) =================

        /// <summary>Ürünün güncel satış fiyatı. Belirlenmemişse önerilen fiyat (BasePrice).</summary>
        public int GetPrice(ProductData product)
        {
            if (product == null) return 0;
            return _lookup.TryGetValue(product.NetId, out int price) ? price : DefaultPrice(product);
        }

        /// <summary>Fiyat belirlenmemiş ürünün fiyatı.</summary>
        public static int DefaultPrice(ProductData product) => Mathf.Clamp(product.BasePrice, MinPrice, AbsoluteMaxPrice);

        /// <summary>Bu ürün için kabul edilen en yüksek fiyat (host ve client aynı hesap).</summary>
        public int GetMaxPrice(ProductData product)
        {
            if (product == null) return MinPrice;
            long reference = Math.Max(Math.Max(product.BasePrice, product.WholesalePrice), MinPrice);
            return (int)Math.Clamp(reference * maxPriceMultiplier, MinPrice, AbsoluteMaxPrice);
        }

        // ================= İstek (yerel oyuncu) =================

        public void RequestSetPrice(ProductData product, int price)
        {
            if (!IsSpawned || product == null) return;
            SetPriceRpc(product.NetId, price);
        }

        // ================= Host =================

        [Rpc(SendTo.Server)]
        private void SetPriceRpc(int productId, int price, RpcParams rpcParams = default)
        {
            ulong senderId = rpcParams.Receive.SenderClientId;
            string error = ServerTrySetPrice(senderId, productId, price);
            if (error != null && PlayerCarry.TryGet(senderId, out var carry)) carry.ServerNotify(error);
        }

        /// <returns>null = başarılı, aksi halde ret sebebi.</returns>
        private string ServerTrySetPrice(ulong senderId, int productId, int price)
        {
            float now = Time.unscaledTime;
            if (_lastChangeTime.TryGetValue(senderId, out float last) && now - last < changeCooldown)
            {
                return "Çok hızlı, biraz bekle";
            }
            _lastChangeTime[senderId] = now;

            if (database == null || !database.TryGet(productId, out ProductData product)) return "Geçersiz ürün";

            int max = GetMaxPrice(product);
            if (price < MinPrice || price > max)
            {
                return $"Fiyat {MoneyFormat.Format(MinPrice)} ile {MoneyFormat.Format(max)} arasında olmalı";
            }

            ServerSetPrice(product, price);
            return null;
        }

        /// <summary>Sadece host (ileride kayıt yükleme de kullanır). Önerilen fiyata eşitse listeden çıkarılır.</summary>
        public void ServerSetPrice(ProductData product, int price)
        {
            if (!IsServer || product == null) return;

            int productId = product.NetId;
            int index = -1;
            for (int i = 0; i < _prices.Count; i++)
            {
                if (_prices[i].ProductId == productId)
                {
                    index = i;
                    break;
                }
            }

            if (price == DefaultPrice(product))
            {
                if (index >= 0) _prices.RemoveAt(index);
                return;
            }

            var entry = new ProductPrice(productId, price);
            if (index >= 0) _prices[index] = entry;
            else _prices.Add(entry);
        }

        // Domain reload kapalıyken Play Mode'lar arasında eski aboneler kalmasın.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => PricesChanged = null;
    }
}
