using System;
using System.Collections.Generic;
using GuitarShop.Core;
using GuitarShop.Items;
using Unity.Netcode;
using UnityEngine;

namespace GuitarShop.Shop
{
    /// <summary>
    /// Bilgisayardan toptan ürün siparişi ve kapıya teslimat.
    ///
    /// Host'ta tutulan (senkronlanmaz): bekleyen teslimatlar, spawn kuyruğu, oyuncu başına son sipariş zamanı.
    /// Client'tan host'a: sadece (ürün NetId, kutu adedi) listesi. Fiyatı ve tutarı HOST hesaplar.
    /// Host'tan dönen: sonuç mesajı sadece siparişi verene; "Siparişin kapıda!" herkese (tek seferlik RPC).
    /// Teslimatta oluşan kutular normal ProductBox NetworkObject'leridir.
    ///
    /// Not: Bekleyen teslimatlar şimdilik sadece host belleğinde; ileride kayıt sistemine dahil edilecek.
    /// </summary>
    public class OrderService : NetworkBehaviour
    {
        public static OrderService Instance { get; private set; }

        [Header("Bağlantılar")]
        [SerializeField] private ProductDatabase database;
        [SerializeField] private ShopEconomy economy;
        [SerializeField] private DeliveryZone deliveryZone;
        [Tooltip("Teslimatta spawn edilen kutu. NetworkPrefabs listesinde olmalı.")]
        [SerializeField] private ProductBox boxPrefab;

        [Header("Teslimat")]
        [Tooltip("Sipariş verildikten kaç saniye sonra kutular kapıda belirir.")]
        [SerializeField, Min(0f)] private float deliveryDelay = 10f;
        [Tooltip("Alan doluysa kaç saniyede bir yeniden yer aranır.")]
        [SerializeField, Min(0.1f)] private float retryInterval = 1f;
        [SerializeField, Min(1)] private int maxSpawnsPerFrame = 4;

        [Header("Sipariş sınırları (host denetler)")]
        [SerializeField, Min(1)] private int maxBoxesPerLine = 20;
        [SerializeField, Min(1)] private int maxBoxesPerOrder = 40;
        [SerializeField, Min(1)] private int maxLinesPerOrder = 32;
        [Tooltip("Aynı oyuncunun iki siparişi arasındaki en kısa süre (çift tıklama koruması).")]
        [SerializeField, Min(0f)] private float orderCooldown = 0.5f;

        public const string MsgInsufficientFunds = "Yetersiz bakiye";
        public const string MsgArrived = "Siparişin kapıda!";

        private struct PendingDelivery
        {
            public float DueTime;
            public OrderLine[] Lines;
        }

        private struct QueuedBox
        {
            public int ProductNetId;
            public bool FirstOfDelivery;
        }

        // ---- Sadece host ----
        private readonly List<PendingDelivery> _pending = new List<PendingDelivery>();
        private readonly Queue<QueuedBox> _spawnQueue = new Queue<QueuedBox>();
        private readonly Dictionary<ulong, float> _lastOrderTime = new Dictionary<ulong, float>();
        private float _nextSpawnAttempt;
        private bool _zoneFullAnnounced;

        public ProductDatabase Database => database;
        public ShopEconomy Economy => economy;
        public float DeliveryDelay => deliveryDelay;
        public int MaxBoxesPerLine => maxBoxesPerLine;
        public int MaxBoxesPerOrder => maxBoxesPerOrder;

        /// <summary>Sadece siparişi veren oyuncuda: (başarılı mı, mesaj).</summary>
        public event Action<bool, string> LocalOrderResult;

        /// <summary>Herkeste: kısa duyuru (ör. "Siparişin kapıda!").</summary>
        public event Action<string> Announcement;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogError($"[{nameof(OrderService)}] Sahnede birden fazla OrderService var.", this);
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
            if (!IsServer) return;

            if (database == null) Debug.LogError($"[{nameof(OrderService)}] ProductDatabase atanmamış.", this);
            if (economy == null) Debug.LogError($"[{nameof(OrderService)}] ShopEconomy atanmamış.", this);
            if (deliveryZone == null) Debug.LogError($"[{nameof(OrderService)}] DeliveryZone atanmamış.", this);
            if (boxPrefab == null) Debug.LogError($"[{nameof(OrderService)}] Kutu prefab'ı atanmamış.", this);
            else if (deliveryZone != null) deliveryZone.SetBoxShape(boxPrefab.gameObject);
        }

        public override void OnNetworkDespawn()
        {
            _pending.Clear();
            _spawnQueue.Clear();
            _lastOrderTime.Clear();
            _zoneFullAnnounced = false;
        }

        // ================= Client tarafı =================

        /// <summary>Yerel oyuncu: sepeti host'a gönderir. Sepet: ürün NetId -> kutu adedi.</summary>
        public void RequestOrder(IReadOnlyDictionary<int, int> cart)
        {
            if (!IsSpawned || cart == null) return;

            var lines = new List<OrderLine>(cart.Count);
            foreach (var pair in cart)
            {
                if (pair.Value > 0) lines.Add(new OrderLine(pair.Key, pair.Value));
            }
            if (lines.Count == 0) return;

            PlaceOrderRpc(lines.ToArray());
        }

        // ================= Host tarafı =================

        [Rpc(SendTo.Server)]
        private void PlaceOrderRpc(OrderLine[] lines, RpcParams rpcParams = default)
        {
            ulong senderId = rpcParams.Receive.SenderClientId;
            string error = ServerTryPlaceOrder(senderId, lines, out long cost);

            string message = error ??
                $"Sipariş verildi ({MoneyFormat.Format(cost)}). Yaklaşık {Mathf.CeilToInt(deliveryDelay)} sn içinde kapıda.";
            OrderResultRpc(error == null, message, RpcTarget.Single(senderId, RpcTargetUse.Temp));
        }

        /// <returns>null = başarılı; aksi halde oyuncuya gösterilecek ret sebebi.</returns>
        private string ServerTryPlaceOrder(ulong senderId, OrderLine[] lines, out long cost)
        {
            cost = 0;

            if (database == null || economy == null || deliveryZone == null || boxPrefab == null)
            {
                return "Teslimat sistemi kurulmamış";
            }

            float now = Time.unscaledTime;
            if (_lastOrderTime.TryGetValue(senderId, out float last) && now - last < orderCooldown)
            {
                return "Çok hızlı, biraz bekle";
            }
            _lastOrderTime[senderId] = now;

            if (lines == null || lines.Length == 0) return "Sepet boş";
            if (lines.Length > maxLinesPerOrder) return "Geçersiz sipariş";

            // Aynı ürün birden fazla satırda gelirse birleştir.
            var merged = new Dictionary<int, int>();
            var order = new List<int>();
            int totalBoxes = 0;

            foreach (OrderLine line in lines)
            {
                if (line.BoxCount <= 0 || line.BoxCount > maxBoxesPerLine) return "Geçersiz adet";
                if (!database.TryGet(line.ProductNetId, out ProductData product) || !product.IsOrderable)
                {
                    return "Geçersiz ürün";
                }

                merged.TryGetValue(line.ProductNetId, out int existing);
                int boxes = existing + line.BoxCount;
                if (boxes > maxBoxesPerLine) return $"Bir üründen en fazla {maxBoxesPerLine} kutu";
                if (existing == 0) order.Add(line.ProductNetId);
                merged[line.ProductNetId] = boxes;

                totalBoxes += line.BoxCount;
                if (totalBoxes > maxBoxesPerOrder) return $"Bir siparişte en fazla {maxBoxesPerOrder} kutu";

                cost += product.BoxWholesalePrice * line.BoxCount;
            }

            // Tutar host'ta hesaplandı; para yetmiyorsa hiçbir şey değişmez.
            if (!economy.ServerTrySpend(cost)) return MsgInsufficientFunds;

            var finalLines = new OrderLine[order.Count];
            for (int i = 0; i < order.Count; i++) finalLines[i] = new OrderLine(order[i], merged[order[i]]);

            _pending.Add(new PendingDelivery { DueTime = Time.time + deliveryDelay, Lines = finalLines });
            return null;
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer) return;

            MoveDueDeliveriesToQueue();
            SpawnQueuedBoxes();
        }

        private void MoveDueDeliveriesToQueue()
        {
            // Siparişler zaman sırasıyla eklenir; baştan bakmak yeterli.
            while (_pending.Count > 0 && Time.time >= _pending[0].DueTime)
            {
                bool first = true;
                foreach (OrderLine line in _pending[0].Lines)
                {
                    for (int i = 0; i < line.BoxCount; i++)
                    {
                        _spawnQueue.Enqueue(new QueuedBox { ProductNetId = line.ProductNetId, FirstOfDelivery = first });
                        first = false;
                    }
                }
                _pending.RemoveAt(0);
            }
        }

        private void SpawnQueuedBoxes()
        {
            if (_spawnQueue.Count == 0 || Time.time < _nextSpawnAttempt) return;

            for (int spawned = 0; spawned < maxSpawnsPerFrame && _spawnQueue.Count > 0; spawned++)
            {
                QueuedBox next = _spawnQueue.Peek();
                if (!database.TryGet(next.ProductNetId, out ProductData product))
                {
                    _spawnQueue.Dequeue();
                    continue;
                }

                if (!deliveryZone.TryFindSpot(out Vector3 position, out Quaternion rotation))
                {
                    // Alan dolu: kutuyu kuyrukta tut, biraz sonra tekrar dene. Asla iç içe doğurma.
                    _nextSpawnAttempt = Time.time + retryInterval;
                    if (!_zoneFullAnnounced)
                    {
                        _zoneFullAnnounced = true;
                        AnnounceRpc("Teslimat alanı dolu, kutular yer bekliyor");
                    }
                    return;
                }

                _spawnQueue.Dequeue();
                ServerSpawnBox(product, position, rotation);
                _zoneFullAnnounced = false;

                if (next.FirstOfDelivery) AnnounceRpc(MsgArrived);
            }
        }

        private void ServerSpawnBox(ProductData product, Vector3 position, Quaternion rotation)
        {
            ProductBox box = Instantiate(boxPrefab, position, rotation);
            box.NetworkObject.Spawn(destroyWithScene: true);
            box.ServerSetContents(product.NetId, product.UnitsPerBox);

            // Sonraki yer aramasında (aynı karede) bu kutu da görülsün.
            Physics.SyncTransforms();
        }

        // ================= Host -> client =================

        [Rpc(SendTo.SpecifiedInParams)]
        private void OrderResultRpc(bool success, string message, RpcParams rpcParams)
        {
            LocalOrderResult?.Invoke(success, message);
        }

        [Rpc(SendTo.Everyone)]
        private void AnnounceRpc(string message)
        {
            Announcement?.Invoke(message);
        }
    }
}
