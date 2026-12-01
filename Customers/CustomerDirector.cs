using System;
using System.Collections.Generic;
using GuitarShop.Items;
using GuitarShop.Shop;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace GuitarShop.Customers
{
    /// <summary>Bir mobilyadaki bir yuva (host'ta rezervasyon anahtarı).</summary>
    public readonly struct SlotKey : IEquatable<SlotKey>
    {
        public readonly DisplayFurniture Furniture;
        public readonly int SlotIndex;

        public SlotKey(DisplayFurniture furniture, int slotIndex)
        {
            Furniture = furniture;
            SlotIndex = slotIndex;
        }

        public bool IsValid => Furniture != null && Furniture.IsSpawned && SlotIndex >= 0 && SlotIndex < Furniture.Slots.Count;
        public DisplaySlot Slot => Furniture.Slots[SlotIndex];
        public SlotContent Content => Furniture.GetContent(SlotIndex);

        public bool Equals(SlotKey other) => Furniture == other.Furniture && SlotIndex == other.SlotIndex;
        public override bool Equals(object obj) => obj is SlotKey other && Equals(other);
        public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Furniture) * 397 ^ SlotIndex;
    }

    /// <summary>
    /// SADECE HOST: müşterileri getirir ve ayarlarını verir. Ağ bileşeni yok (MonoBehaviour);
    /// oluşturduğu müşteriler normal NetworkObject'lerdir. Sahnedeki "ShopSystems" objesinde durur.
    ///
    /// Host'ta tutulan (senkronlanmaz): spawn zamanlayıcısı, aktif müşteri listesi, yuva rezervasyonları.
    /// Tabela (ShopSign) açıkken belirli aralıklarla müşteri gelir; kapalıyken gelmez.
    /// </summary>
    public class CustomerDirector : MonoBehaviour
    {
        public static CustomerDirector Instance { get; private set; }

        [Header("Kurulum — kod bu objeleri kullanır, SİLME")]
        [Tooltip("Müşteri prefab'ı. NetworkPrefabs listesinde olmalı.")]
        [SerializeField] private Customer customerPrefab;
        [Tooltip("Müşterilerin doğduğu yer (kapının dışı). NavMesh'in üstünde olmalı.")]
        [SerializeField] private Transform entrancePoint;
        [Tooltip("Müşterilerin çıkıp kaybolduğu yer. Boşsa giriş noktası kullanılır.")]
        [SerializeField] private Transform exitPoint;
        [Tooltip("Ürün bulamayan müşterinin gezindiği noktalar. Boşsa rastgele yakın noktalar seçilir.")]
        [SerializeField] private Transform[] browsePoints;

        [Header("Geliş")]
        [Tooltip("İki müşteri arasındaki süre (saniye), bu aralıkta rastgele.")]
        [SerializeField] private Vector2 spawnIntervalRange = new Vector2(8f, 15f);
        [Tooltip("Dükkan açılınca ilk müşterinin gelme süresi (saniye).")]
        [SerializeField, Min(0f)] private float firstSpawnDelay = 3f;
        [Tooltip("Aynı anda dükkanda en fazla kaç müşteri olabilir.")]
        [SerializeField, Min(1)] private int maxCustomers = 4;

        [Header("Müşteri davranışı")]
        [SerializeField, Min(0.1f)] private float walkSpeed = 1.6f;
        [Tooltip("Kasa sırasında en fazla bekleme süresi (saniye). Sonra ürünü tezgaha bırakıp çıkar.")]
        [SerializeField, Min(1f)] private float patienceSeconds = 45f;
        [Tooltip("Fiyat toleransı aralığı (0.3 = %30). Her müşteriye bu aralıkta rastgele bir değer verilir. " +
                 "Fiyat ≤ önerilen × (1 + tolerans) ise alır.")]
        [SerializeField] private Vector2 priceToleranceRange = new Vector2(0f, 0.3f);
        [Tooltip("Rafın önünde ürüne bakma süresi (saniye).")]
        [SerializeField, Min(0f)] private float inspectSeconds = 1.5f;
        [Tooltip("Pahalı bulup vazgeçtikten sonra en fazla kaç ürüne daha bakar (toplam bakış).")]
        [SerializeField, Min(1)] private int maxProductLooks = 3;
        [Tooltip("Ürün bulamazsa çıkmadan önce bu kadar gezinir (saniye).")]
        [SerializeField, Min(0f)] private float browseSeconds = 12f;

        private readonly List<Customer> _customers = new List<Customer>();
        private readonly Dictionary<SlotKey, int> _reservations = new Dictionary<SlotKey, int>();
        private readonly List<SlotKey> _candidates = new List<SlotKey>();

        private float _nextSpawnTime = -1f;
        private bool _wasOpen;
        private bool _loggedNavMeshError;

        public Transform ExitPoint => exitPoint != null ? exitPoint : entrancePoint;
        public int ActiveCustomerCount => _customers.Count;

        private static bool IsServer
        {
            get
            {
                NetworkManager nm = NetworkManager.Singleton;
                return nm != null && nm.IsListening && nm.IsServer;
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogError($"[{nameof(CustomerDirector)}] Sahnede birden fazla CustomerDirector var.", this);
                return;
            }
            Instance = this;
            if (customerPrefab == null) Debug.LogError($"[{nameof(CustomerDirector)}] Müşteri prefab'ı atanmamış.", this);
            if (entrancePoint == null) Debug.LogError($"[{nameof(CustomerDirector)}] Giriş noktası atanmamış.", this);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!IsServer)
            {
                // Bağlantı kapandı (ya da client'ız): host'a ait kayıtlar temizlensin.
                if (_customers.Count > 0 || _reservations.Count > 0) ResetState();
                return;
            }

            _customers.RemoveAll(c => c == null || !c.IsSpawned);

            ShopSign sign = ShopSign.Instance;
            bool open = sign != null && sign.IsOpen;
            if (open && !_wasOpen) _nextSpawnTime = Time.time + firstSpawnDelay;
            _wasOpen = open;

            if (!open || _customers.Count >= maxCustomers || Time.time < _nextSpawnTime) return;

            TrySpawnCustomer();
            _nextSpawnTime = Time.time + Random.Range(Mathf.Min(spawnIntervalRange.x, spawnIntervalRange.y),
                                                      Mathf.Max(spawnIntervalRange.x, spawnIntervalRange.y));
        }

        private void ResetState()
        {
            _customers.Clear();
            _reservations.Clear();
            _wasOpen = false;
        }

        private void TrySpawnCustomer()
        {
            if (customerPrefab == null || entrancePoint == null) return;

            if (!NavMesh.SamplePosition(entrancePoint.position, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                if (!_loggedNavMeshError)
                {
                    _loggedNavMeshError = true;
                    Debug.LogError($"[{nameof(CustomerDirector)}] Giriş noktasının yakınında NavMesh yok. " +
                                   "Sahnedeki 'NavMesh' objesinde Bake'e bas ve giriş noktasını zemine koy.", this);
                }
                return;
            }

            Customer customer = Instantiate(customerPrefab, hit.position, entrancePoint.rotation);
            float tolMin = Mathf.Max(0f, Mathf.Min(priceToleranceRange.x, priceToleranceRange.y));
            float tolMax = Mathf.Max(0f, Mathf.Max(priceToleranceRange.x, priceToleranceRange.y));
            customer.ServerPrepare(new CustomerConfig
            {
                WalkSpeed = walkSpeed,
                PatienceSeconds = patienceSeconds,
                PriceTolerance = Random.Range(tolMin, tolMax),
                InspectSeconds = inspectSeconds,
                MaxProductLooks = maxProductLooks,
                BrowseSeconds = browseSeconds,
            });
            customer.NetworkObject.Spawn(destroyWithScene: true);
            _customers.Add(customer);
        }

        // ================= Yuva seçimi ve rezervasyon (host) =================

        /// <summary>
        /// Host: dolu, yeterince rezerve edilmemiş ve müşterinin daha önce reddetmediği rastgele bir yuva seçip rezerve eder.
        /// </summary>
        public bool TryReserveSlot(ICollection<int> rejectedProducts, ICollection<SlotKey> skipSlots, out SlotKey key)
        {
            key = default;
            _candidates.Clear();

            foreach (DisplayFurniture furniture in DisplayFurniture.Active)
            {
                if (furniture == null || !furniture.IsSpawned) continue;
                for (int i = 0; i < furniture.Slots.Count; i++)
                {
                    SlotContent content = furniture.GetContent(i);
                    if (content.IsEmpty || furniture.GetProduct(content.ProductId) == null) continue;
                    if (rejectedProducts != null && rejectedProducts.Contains(content.ProductId)) continue;

                    var candidate = new SlotKey(furniture, i);
                    if (skipSlots != null && skipSlots.Contains(candidate)) continue;
                    if (GetReserved(candidate) >= content.Count) continue;
                    _candidates.Add(candidate);
                }
            }

            if (_candidates.Count == 0) return false;
            key = _candidates[Random.Range(0, _candidates.Count)];
            _reservations[key] = GetReserved(key) + 1;
            return true;
        }

        /// <summary>Host: yuvada müşterinin alabileceği ürün var mı (rezervasyon yapmadan)?</summary>
        public bool HasAnyCandidate(ICollection<int> rejectedProducts)
        {
            bool found = TryReserveSlot(rejectedProducts, null, out SlotKey key);
            if (found) ReleaseSlot(key);
            return found;
        }

        public void ReleaseSlot(SlotKey key)
        {
            if (ReferenceEquals(key.Furniture, null)) return; // boş anahtar
            if (!_reservations.TryGetValue(key, out int count)) return;
            if (count <= 1) _reservations.Remove(key);
            else _reservations[key] = count - 1;
        }

        private int GetReserved(SlotKey key) => _reservations.TryGetValue(key, out int count) ? count : 0;

        /// <summary>Host: gezinme hedefi.</summary>
        public bool TryGetBrowsePoint(Vector3 from, out Vector3 point)
        {
            if (browsePoints != null && browsePoints.Length > 0)
            {
                Transform t = browsePoints[Random.Range(0, browsePoints.Length)];
                if (t != null && NavMesh.SamplePosition(t.position, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
                {
                    point = hit.position;
                    return true;
                }
            }

            for (int attempt = 0; attempt < 6; attempt++)
            {
                Vector2 offset = Random.insideUnitCircle * 4f;
                Vector3 sample = from + new Vector3(offset.x, 0f, offset.y);
                if (NavMesh.SamplePosition(sample, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
                {
                    point = hit.position;
                    return true;
                }
            }
            point = from;
            return false;
        }

        internal void ServerUnregister(Customer customer) => _customers.Remove(customer);

        // ================= Test yardımcısı =================

        [ContextMenu("Test: Ürün sayımı (Console'a yaz)")]
        private void LogProductCount()
        {
            int inSlots = 0, inBoxes = 0, looseOnGround = 0, inPlayerHands = 0, inCustomerHands = 0;

            foreach (DisplayFurniture furniture in FindObjectsByType<DisplayFurniture>())
            {
                if (!furniture.IsSpawned) continue;
                for (int i = 0; i < furniture.Slots.Count; i++) inSlots += furniture.GetContent(i).Count;
            }
            foreach (ProductBox box in FindObjectsByType<ProductBox>())
            {
                if (box.IsSpawned) inBoxes += box.Count;
            }
            foreach (LooseProduct item in FindObjectsByType<LooseProduct>())
            {
                if (!item.IsSpawned) continue;
                ItemHolder holder = item.Holder;
                if (holder is CustomerHolder) inCustomerHands++;
                else if (holder != null) inPlayerHands++;
                else looseOnGround++;
            }

            int total = inSlots + inBoxes + looseOnGround + inPlayerHands + inCustomerHands;
            Debug.Log($"[Ürün sayımı] TOPLAM {total} = yuvalar {inSlots} + kutular {inBoxes} + yerde/tezgahta {looseOnGround} " +
                      $"+ oyuncu elinde {inPlayerHands} + müşteri elinde {inCustomerHands}", this);
        }
    }
}
