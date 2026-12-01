using System;
using GuitarShop.Core;
using GuitarShop.Customers;
using GuitarShop.Items;
using GuitarShop.Player;
using Unity.Netcode;
using UnityEngine;
using GuitarShop.Audio;

namespace GuitarShop.Shop
{
    /// <summary>
    /// Kasa tezgahı: müşteri sırası ve satış.
    ///
    /// Host'ta tutulan ve senkronlanan: sıra (müşterilerin NetworkObjectId listesi, NetworkList, sadece host yazar).
    /// Geç katılan oyuncu sırayı spawn verisiyle alır.
    /// Satış: client "Satışı tamamla" der → CompleteSaleRpc → host doğrular, tutarı MÜŞTERİNİN KİLİTLİ FİYATINDAN
    /// (raftan aldığı andaki fiyat, sadece host'ta) alır, parayı ekler, ürünü yok eder, müşteriyi gönderir.
    /// Senkronlanmayan: sıra noktaları ve bırakma noktaları (prefab'daki sabit Transform'lar).
    ///
    /// Sahneye konmuş veya runtime'da spawn edilmiş halde çalışır (NetworkObject, hareket etmez).
    /// </summary>
    public class CheckoutCounter : NetworkBehaviour
    {
        public static CheckoutCounter Instance { get; private set; }

        [Header("Noktalar — kod bu objeleri kullanır, SİLME")]
        [Tooltip("Sıra noktaları, öndeki ilk. Mavi ok (+Z) tezgaha baksın.")]
        [SerializeField] private Transform[] queuePoints;
        [Tooltip("Sıra doluyken müşterilerin beklediği yer (son noktanın arkası).")]
        [SerializeField] private Transform overflowPoint;
        [Tooltip("Sabrı biten müşterinin ürünü bıraktığı yerler (tezgahın üstü).")]
        [SerializeField] private Transform[] dropPoints;
        [Tooltip("Kasanın collider'ı. Oyuncunun kasaya mesafesi buna göre ölçülür.")]
        [SerializeField] private Collider registerCollider;

        [Header("Host kuralları")]
        [SerializeField] private float maxUseDistance = 3.5f;
        [Tooltip("Bırakma noktasının dolu sayılması için kontrol yarıçapı (metre).")]
        [SerializeField] private float dropCheckRadius = 0.1f;
        [SerializeField] private LayerMask dropBlockMask = ~0;

        private readonly NetworkList<ulong> _queue = new NetworkList<ulong>(
            null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Sıra değişti (herkeste).</summary>
        public event Action QueueChanged;

        public event Action<SaleRecord> SaleCompleted;
        

        public int Capacity => queuePoints != null ? queuePoints.Length : 0;
        public int QueueCount => IsSpawned ? _queue.Count : 0;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogError($"[{nameof(CheckoutCounter)}] Sahnede birden fazla kasa var (şimdilik tek kasa destekleniyor).", this);
                return;
            }
            Instance = this;
            if (Capacity == 0) Debug.LogError($"[{nameof(CheckoutCounter)}] Sıra noktası atanmamış.", this);
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            // "Reload Scene" kapalıyken eski oturumdan kalan liste temizlensin.
            if (IsServer) _queue.Clear();
            _queue.OnListChanged += HandleQueueChanged;
            QueueChanged?.Invoke();
        }

        public override void OnNetworkDespawn()
        {
            _queue.OnListChanged -= HandleQueueChanged;
            QueueChanged?.Invoke();
        }

        private void HandleQueueChanged(NetworkListEvent<ulong> change) => QueueChanged?.Invoke();

        // ================= Okuma (herkes) =================

        /// <summary>Müşterinin sıradaki yeri (0 = önde); sırada değilse -1.</summary>
        public int GetQueueIndex(Customer customer)
        {
            if (!IsSpawned || customer == null || !customer.IsSpawned) return -1;
            ulong id = customer.NetworkObjectId;
            for (int i = 0; i < _queue.Count; i++)
            {
                if (_queue[i] == id) return i;
            }
            return -1;
        }

        /// <summary>Sıranın önündeki müşteri; yoksa veya bu bilgisayarda bulunamıyorsa null.</summary>
        public Customer FrontCustomer
        {
            get
            {
                if (!IsSpawned || _queue.Count == 0) return null;
                return ResolveCustomer(_queue[0]);
            }
        }

        public Transform GetQueuePoint(int index)
        {
            if (Capacity == 0) return transform;
            return queuePoints[Mathf.Clamp(index, 0, Capacity - 1)];
        }

        public Transform OverflowPoint => overflowPoint != null ? overflowPoint : GetQueuePoint(Capacity - 1);

        private Customer ResolveCustomer(ulong networkObjectId)
        {
            if (NetworkManager == null || NetworkManager.SpawnManager == null) return null;
            return NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(networkObjectId, out NetworkObject obj) && obj != null
                ? obj.GetComponent<Customer>()
                : null;
        }

        // ================= Host: sıra =================

        /// <summary>Sadece host. Sıraya ekler; zaten sıradaysa true, sıra doluysa false.</summary>
        public bool ServerTryJoinQueue(Customer customer)
        {
            if (!IsServer || !IsSpawned || customer == null || !customer.IsSpawned) return false;
            if (GetQueueIndex(customer) >= 0) return true;
            if (_queue.Count >= Capacity) return false;
            _queue.Add(customer.NetworkObjectId);
            return true;
        }

        /// <summary>Sadece host. Sıradan çıkarır; arkadakiler bir öne geçer.</summary>
        public void ServerLeaveQueue(Customer customer)
        {
            if (!IsServer || !IsSpawned || customer == null) return;
            ServerRemoveId(customer.NetworkObjectId);
        }

        /// <summary>Sadece host. Despawn sırasında müşterinin kimliği okunamayabilir; kayıtlı kimlikle çıkarır.</summary>
        public void ServerRemoveId(ulong networkObjectId)
        {
            if (!IsServer || !IsSpawned) return;
            for (int i = _queue.Count - 1; i >= 0; i--)
            {
                if (_queue[i] == networkObjectId) _queue.RemoveAt(i);
            }
        }

        private void Update()
        {
            if (!IsServer || !IsSpawned) return;

            // Güvenlik ağı: bir şekilde yok olmuş müşteri sırayı kilitlemesin.
            for (int i = _queue.Count - 1; i >= 0; i--)
            {
                if (ResolveCustomer(_queue[i]) == null) _queue.RemoveAt(i);
            }
        }

        /// <summary>
        /// Sadece host. Tezgahın üstünde boş bir bırakma noktası bulur. Hepsi doluysa ilk noktanın biraz üstü
        /// (ürün fizikle üstüne düşer; kaybolmaz).
        /// </summary>
        public void ServerGetDropPose(out Vector3 position, out Quaternion rotation)
        {
            rotation = transform.rotation;
            if (dropPoints == null || dropPoints.Length == 0)
            {
                position = transform.position + Vector3.up * 1.2f;
                return;
            }

            foreach (Transform point in dropPoints)
            {
                if (point == null) continue;
                Vector3 check = point.position + Vector3.up * (dropCheckRadius + 0.02f);
                if (!Physics.CheckSphere(check, dropCheckRadius, dropBlockMask, QueryTriggerInteraction.Ignore))
                {
                    position = point.position + Vector3.up * 0.15f;
                    rotation = point.rotation;
                    return;
                }
            }

            Transform first = dropPoints[0] != null ? dropPoints[0] : transform;
            Vector2 jitter = UnityEngine.Random.insideUnitCircle * 0.05f;
            position = first.position + new Vector3(jitter.x, 0.45f, jitter.y);
            rotation = first.rotation;
        }

        // ================= Satış =================

        /// <summary>Yerel oyuncu: öndeki müşterinin satışını tamamlama isteği.</summary>
        public void RequestCompleteSale(Customer customer)
        {
            if (!IsSpawned || customer == null || !customer.IsSpawned) return;
            CompleteSaleRpc(customer.NetworkObjectId);
        }

        // RPC'ler host'ta sırayla işlenir: iki oyuncu aynı anda basarsa ilki satar, ikincisi
        // "öndeki müşteri değişti" kontrolüne takılır. Para iki kez eklenmez.
        [Rpc(SendTo.Server)]
        private void CompleteSaleRpc(ulong customerId, RpcParams rpcParams = default)
        {
            if (!PlayerCarry.TryGet(rpcParams.Receive.SenderClientId, out PlayerCarry carry) || !carry.IsSpawned) return;

            string error = ServerTryCompleteSale(carry, customerId, out int amount);
            carry.ServerNotify(error ?? $"Satış tamamlandı: +{MoneyFormat.Format(amount)}");
        }

        /// <returns>null = başarılı, aksi halde ret sebebi.</returns>
        private string ServerTryCompleteSale(PlayerCarry seller, ulong customerId, out int amount)
        {
            amount = 0;
            if (_queue.Count == 0 || _queue[0] != customerId) return "Bu satış zaten yapıldı";

            Vector3 eye = seller.EyePosition;
            Vector3 closest = registerCollider != null ? registerCollider.ClosestPoint(eye) : transform.position;
            if ((closest - eye).sqrMagnitude > maxUseDistance * maxUseDistance) return "Kasaya çok uzaksın";

            Customer customer = ResolveCustomer(customerId);
            if (customer == null) return "Müşteri bulunamadı";
            if (customer.State != CustomerState.AtCounter) return "Müşteri henüz kasaya gelmedi";

            var item = customer.Holder != null ? customer.Holder.HeldItem as LooseProduct : null;
            if (item == null || !item.IsSpawned) return "Müşterinin elinde ürün yok";

            ShopEconomy economy = ShopEconomy.Instance;
            if (economy == null || !economy.IsSpawned) return "Para sistemi kurulmamış";

            // Tutar host'taki kilitli fiyattan: raftan alındıktan sonra etiket değişse de etkilenmez.
            amount = customer.ServerLockedPrice;
            if (amount <= 0) return "Ürünün fiyatı bulunamadı";

            // Satış: ürün yok olur (toplam ürün sayısının değiştiği TEK işlem) ve para eklenir; aynı karede.
            int productId = item.ProductId;
            item.ServerDespawnFromHand();
            economy.ServerAdd(amount);
            _queue.RemoveAt(0);
            customer.ServerOnPaid();
            SaleCompleted?.Invoke(new SaleRecord(productId, amount));
            PlaySaleSoundRpc();
            return null;
        }

        [Rpc(SendTo.Everyone)]
        private void PlaySaleSoundRpc()
        {
            Vector3 soundLocation = transform.position;
            SoundManager.Instance?.PlayAt(SoundID.CashRegister,soundLocation);
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (queuePoints != null)
            {
                Gizmos.color = new Color(0.3f, 1f, 0.5f);
                for (int i = 0; i < queuePoints.Length; i++)
                {
                    if (queuePoints[i] == null) continue;
                    Vector3 p = queuePoints[i].position;
                    Gizmos.DrawWireSphere(p + Vector3.up * 0.05f, i == 0 ? 0.25f : 0.18f);
                    Gizmos.DrawLine(p + Vector3.up * 0.05f, p + Vector3.up * 0.05f + queuePoints[i].forward * 0.4f);
                }
            }
            if (dropPoints != null)
            {
                Gizmos.color = new Color(1f, 0.7f, 0.2f);
                foreach (Transform point in dropPoints)
                {
                    if (point != null) Gizmos.DrawWireCube(point.position + Vector3.up * 0.05f, Vector3.one * 0.1f);
                }
            }
        }
#endif
    }
}
