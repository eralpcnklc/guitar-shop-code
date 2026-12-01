using System;
using System.Collections.Generic;
using GuitarShop.Items;
using GuitarShop.Player;
using Unity.Netcode;
using UnityEngine;

namespace GuitarShop.Shop
{
    /// <summary>
    /// Ürün teşhir mobilyası (raf, askı duvarı, stand). Bir NetworkObject'tir ve altındaki
    /// tüm DisplaySlot'ların içeriğini TEK bir NetworkList'te tutar.
    ///
    /// Host'ta tutulan ve senkronlanan: yuva içerikleri {ProductId, Count} (sadece host yazar).
    /// Senkronlanmayan: raftaki ürün görselleri. Her bilgisayar içerikten yerelde üretir.
    ///
    /// Hem sahneye önceden konmuş halde hem de runtime'da Instantiate + Spawn ile çalışır:
    /// yuva listesi prefab hiyerarşisinden çıkarılır (herkeste aynı sıra), içerik host'ta spawn anında kurulur.
    /// Mobilya hareket etmeyeceği için NetworkTransform gerekmez; spawn pozisyonu NGO ile gelir.
    /// </summary>
    public class DisplayFurniture : NetworkBehaviour
    {
        [Serializable]
        private struct InitialFill
        {
            [Tooltip("Yuva sırası (hiyerarşideki DisplaySlot sırası, 0'dan başlar).")]
            public int slotIndex;
            public ProductData product;
            [Min(1)] public int count;
        }

        [SerializeField] private ProductDatabase database;

        [Tooltip("Host'ta: oyuncunun gözü ile yuvanın en yakın noktası arasındaki en fazla mesafe.")]
        [SerializeField] private float maxUseDistance = 3f;

        [Tooltip("İsteğe bağlı: host spawn anında bu yuvaları doldurur (test / hazır dükkan için).")]
        [SerializeField] private List<InitialFill> initialContents = new List<InitialFill>();

        private readonly NetworkList<SlotContent> _contents = new NetworkList<SlotContent>(
            null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        // Spawn olmuş tüm mobilyalar (herkeste). Müşteriler ürün ararken kullanır.
        private static readonly List<DisplayFurniture> s_active = new List<DisplayFurniture>();

        /// <summary>Spawn olmuş tüm mobilyalar (sahneye konmuş ve runtime'da spawn edilmiş).</summary>
        public static IReadOnlyList<DisplayFurniture> Active => s_active;

        private DisplaySlot[] _slots;
        private bool _active; // spawn olmuş ve içerik okunabilir

        /// <summary>Bir yuvanın içeriği değişti. -1 = hepsi (spawn, ilk senkron).</summary>
        public event Action<int> SlotChanged;

        public ProductDatabase Database => database;

        public IReadOnlyList<DisplaySlot> Slots
        {
            get
            {
                EnsureSlots();
                return _slots;
            }
        }

        private void Awake() => EnsureSlots();

        private void EnsureSlots()
        {
            if (_slots != null) return;
            // GetComponentsInChildren hiyerarşi sırasıyla döner; aynı prefab herkeste aynı sırayı verir.
            _slots = GetComponentsInChildren<DisplaySlot>(true);
        }

        /// <returns>Yuvanın sırası; bu mobilyaya ait değilse -1.</returns>
        public int GetSlotIndex(DisplaySlot slot)
        {
            if (slot == null) return -1;
            EnsureSlots();
            int index = Array.IndexOf(_slots, slot);

            // Önbellek eskimiş olabilir (ör. "Reload Scene" kapalıyken hiyerarşi değiştiyse): bir kez yeniden kur.
            if (index < 0 && slot.transform.IsChildOf(transform))
            {
                _slots = null;
                EnsureSlots();
                index = Array.IndexOf(_slots, slot);
            }
            return index;
        }

        private bool IsValidSlotIndex(int slotIndex) => slotIndex >= 0 && slotIndex < Slots.Count;

        public SlotContent GetContent(int slotIndex) =>
            _active && slotIndex >= 0 && slotIndex < _contents.Count ? _contents[slotIndex] : default;

        public ProductData GetProduct(int netId) => database != null ? database.Get(netId) : null;

        public override void OnNetworkSpawn()
        {
            // "Reload Scene" kapalıyken sahne objesi önceki Play oturumundan kalır; yuva listesini taze kur.
            _slots = null;
            EnsureSlots();
            _contents.OnListChanged += HandleListChanged;

            if (database == null)
            {
                Debug.LogError($"[{nameof(DisplayFurniture)}] '{name}' için ProductDatabase atanmamış.", this);
            }

            if (IsServer && _contents.Count != _slots.Length)
            {
                ServerInitializeContents();
            }

            // Client'ta liste spawn verisiyle dolu gelir; geç katılan oyuncu dahil görselleri bir kez kur.
            _active = true;
            if (!s_active.Contains(this)) s_active.Add(this);
            SlotChanged?.Invoke(-1);
        }

        public override void OnNetworkDespawn()
        {
            _contents.OnListChanged -= HandleListChanged;
            // Sahne nesnesi bağlantı kesilince yok olmaz; görseller temizlensin.
            _active = false;
            s_active.Remove(this);
            SlotChanged?.Invoke(-1);
        }

        private void HandleListChanged(NetworkListEvent<SlotContent> change)
        {
            bool singleSlot = change.Type == NetworkListEvent<SlotContent>.EventType.Value;
            SlotChanged?.Invoke(singleSlot ? change.Index : -1);
        }

        private void ServerInitializeContents()
        {
            _contents.Clear();
            for (int i = 0; i < _slots.Length; i++) _contents.Add(default);

            foreach (var fill in initialContents)
            {
                if (fill.product == null || fill.slotIndex < 0 || fill.slotIndex >= _slots.Length) continue;

                DisplaySlot slot = _slots[fill.slotIndex];
                int capacity = slot.GetCapacity(fill.product);
                if (capacity <= 0)
                {
                    Debug.LogWarning($"[{nameof(DisplayFurniture)}] '{fill.product.Id}' {fill.slotIndex}. yuvaya uymuyor.", this);
                    continue;
                }
                _contents[fill.slotIndex] = new SlotContent(fill.product.NetId, Mathf.Min(fill.count, capacity));
            }
        }

        // ---------- Kurallar (host ve client aynı kodu kullanır) ----------

        public PlaceResult EvaluatePlace(int slotIndex, ProductBox box)
        {
            if (box == null) return PlaceResult.BoxEmpty;
            if (!IsValidSlotIndex(slotIndex)) return PlaceResult.WrongSlotType;
            DisplaySlot slot = Slots[slotIndex];
            ProductData boxProduct = box.Product;
            return PlacementRules.EvaluatePlace(slot.SlotType, slot.GetCapacity(boxProduct), GetContent(slotIndex),
                                                box.ProductId, box.Count, boxProduct);
        }

        public TakeResult EvaluateTake(int slotIndex, ProductBox box)
        {
            SlotContent content = GetContent(slotIndex);
            int boxProductId = box != null ? box.ProductId : 0;
            int boxCount = box != null ? box.Count : 0;
            return PlacementRules.EvaluateTake(content, GetProduct(content.ProductId), boxProductId, boxCount);
        }

        /// <summary>Elde tek ürünü bu yuvaya koyma (ipucu ve host kararı aynı kod).</summary>
        public PlaceResult EvaluatePlaceLoose(int slotIndex, LooseProduct item)
        {
            if (item == null) return PlaceResult.BoxEmpty;
            if (!IsValidSlotIndex(slotIndex)) return PlaceResult.WrongSlotType;
            DisplaySlot slot = Slots[slotIndex];
            ProductData product = item.Product;
            return PlacementRules.EvaluatePlaceLoose(slot.SlotType, slot.GetCapacity(product), GetContent(slotIndex),
                                                     item.ProductId, product, item.IsDamaged);
        }

        /// <summary>Bu yuvadan tek ürünü ele alma.</summary>
        public TakeResult EvaluateTakeLoose(int slotIndex, bool handsFull)
        {
            SlotContent content = GetContent(slotIndex);
            return PlacementRules.EvaluateTakeLoose(content, GetProduct(content.ProductId), handsFull);
        }

        // ---------- İstekler (yerel oyuncu çağırır) ----------

        public void RequestPlace(int slotIndex) => RequestPlaceRpc(slotIndex);
        public void RequestTake(int slotIndex) => RequestTakeRpc(slotIndex);
        public void RequestTakeLoose(int slotIndex) => RequestTakeLooseRpc(slotIndex);
        public void RequestPlaceLoose(int slotIndex) => RequestPlaceLooseRpc(slotIndex);

        // RPC'ler host'ta geliş sırasıyla tek tek işlenir: aynı yuvaya iki istek gelirse ilki kazanır,
        // ikincisi güncel içerikle tekrar kontrol edilip reddedilir.

        [Rpc(SendTo.Server)]
        private void RequestPlaceRpc(int slotIndex, RpcParams rpcParams = default)
        {
            if (!TryGetSenderWithBox(rpcParams.Receive.SenderClientId, slotIndex, out PlayerCarry carry, out ProductBox box)) return;

            PlaceResult result = EvaluatePlace(slotIndex, box);
            if (result != PlaceResult.Ok)
            {
                carry.ServerNotify(PlacementRules.GetMessage(result, _slots[slotIndex].SlotType));
                return;
            }

            int productId = box.ProductId;
            SlotContent content = _contents[slotIndex];

            box.ServerSetContents(productId, box.Count - 1);
            _contents[slotIndex] = new SlotContent(productId, content.Count + 1);
        }

        [Rpc(SendTo.Server)]
        private void RequestTakeRpc(int slotIndex, RpcParams rpcParams = default)
        {
            if (!TryGetSenderWithBox(rpcParams.Receive.SenderClientId, slotIndex, out PlayerCarry carry, out ProductBox box)) return;

            TakeResult result = EvaluateTake(slotIndex, box);
            if (result != TakeResult.Ok)
            {
                carry.ServerNotify(PlacementRules.GetMessage(result));
                return;
            }

            SlotContent content = _contents[slotIndex];

            _contents[slotIndex] = new SlotContent(content.ProductId, content.Count - 1);
            box.ServerSetContents(content.ProductId, box.Count + 1);
        }

        [Rpc(SendTo.Server)]
        private void RequestTakeLooseRpc(int slotIndex, RpcParams rpcParams = default)
        {
            if (!TryGetSender(rpcParams.Receive.SenderClientId, slotIndex, out PlayerCarry carry)) return;
            string error = ServerTakeLoose(slotIndex, carry);
            if (error != null) carry.ServerNotify(error);
        }

        [Rpc(SendTo.Server)]
        private void RequestPlaceLooseRpc(int slotIndex, RpcParams rpcParams = default)
        {
            if (!TryGetSender(rpcParams.Receive.SenderClientId, slotIndex, out PlayerCarry carry)) return;
            string error = ServerPlaceLoose(slotIndex, carry);
            if (error != null) carry.ServerNotify(error);
        }

        // ---------- Host API: tek ürün al / koy (oyuncu ve ileride NPC aynı yolu kullanır) ----------

        /// <summary>
        /// Sadece host. Yuvadan tek ürünü alır ve tutanın eline serbest ürün olarak verir.
        /// Önce her şey kontrol edilir; yuva −1 ve ürünün oluşması aynı karede olur → toplam ürün sayısı değişmez.
        /// </summary>
        /// <returns>null = başarılı, aksi halde ret sebebi.</returns>
        public string ServerTakeLoose(int slotIndex, ItemHolder holder)
        {
            if (!IsServer || !_active) return "Mobilya hazır değil";
            if (holder == null || !holder.IsSpawned) return "Tutan bulunamadı";
            if (!IsValidSlotIndex(slotIndex) || slotIndex >= _contents.Count) return "Geçersiz yuva";
            if (!IsWithinReach(slotIndex, holder)) return "Çok uzak";

            TakeResult result = EvaluateTakeLoose(slotIndex, holder.IsHolding);
            if (result != TakeResult.Ok) return PlacementRules.GetMessage(result);

            LooseProductFactory factory = LooseProductFactory.Instance;
            if (factory == null || !factory.IsReady) return "Serbest ürün sistemi kurulmamış";

            SlotContent content = _contents[slotIndex];
            ProductData product = GetProduct(content.ProductId);

            // Ürün, yuvadaki son görselin yerinde doğar (hemen ele geçer; yere bırakılınca fizik başlar).
            DisplaySlot slot = _slots[slotIndex];
            int lastIndex = Mathf.Max(0, content.Count - 1);
            Pose local = SlotLayout.GetLocalPose(slot.SlotType, slot.ShelfSize, product, lastIndex);
            Vector3 position = slot.Anchor.TransformPoint(local.position);
            Quaternion rotation = slot.Anchor.rotation * local.rotation;

            LooseProduct item = factory.ServerSpawn(product, ProductCondition.Intact, position, rotation, holder);
            if (item == null) return "Ürün alınamadı";

            _contents[slotIndex] = new SlotContent(content.ProductId, content.Count - 1);
            return null;
        }

        /// <summary>
        /// Sadece host. Tutanın elindeki serbest ürünü yuvaya koyar: yuva +1 ve nesne aynı karede yok olur.
        /// </summary>
        /// <returns>null = başarılı, aksi halde ret sebebi.</returns>
        public string ServerPlaceLoose(int slotIndex, ItemHolder holder)
        {
            if (!IsServer || !_active) return "Mobilya hazır değil";
            if (holder == null || !holder.IsSpawned) return "Tutan bulunamadı";
            if (!IsValidSlotIndex(slotIndex) || slotIndex >= _contents.Count) return "Geçersiz yuva";

            var item = holder.HeldItem as LooseProduct;
            if (item == null || !item.IsSpawned || item.Holder != holder) return "Elinde ürün yok";
            if (!IsWithinReach(slotIndex, holder)) return "Çok uzak";

            PlaceResult result = EvaluatePlaceLoose(slotIndex, item);
            if (result != PlaceResult.Ok) return PlacementRules.GetMessage(result, _slots[slotIndex].SlotType);

            int productId = item.ProductId;
            SlotContent content = _contents[slotIndex];

            item.ServerDespawnFromHand();
            _contents[slotIndex] = new SlotContent(productId, content.Count + 1);
            return null;
        }

        // ---------- Host yardımcıları ----------

        private bool IsWithinReach(int slotIndex, ItemHolder holder)
        {
            Vector3 origin = holder.ReachOrigin;
            Vector3 closest = _slots[slotIndex].GetClosestPoint(origin);
            return (closest - origin).sqrMagnitude <= maxUseDistance * maxUseDistance;
        }

        // Domain reload kapalıyken Play Mode'lar arasında eski kayıt kalmasın.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => s_active.Clear();

        /// <summary>Host: isteği atan oyuncu ve yuva geçerli mi? (Ret sebebini oyuncuya yollar.)</summary>
        private bool TryGetSender(ulong senderId, int slotIndex, out PlayerCarry carry)
        {
            if (!PlayerCarry.TryGet(senderId, out carry) || !carry.IsSpawned) return false;

            if (slotIndex < 0 || slotIndex >= _slots.Length || slotIndex >= _contents.Count)
            {
                carry.ServerNotify("Geçersiz yuva");
                return false;
            }
            return true;
        }

        /// <summary>Host: oyuncu geçerli, elinde ürün kutusu var ve yeterince yakın mı?</summary>
        private bool TryGetSenderWithBox(ulong senderId, int slotIndex, out PlayerCarry carry, out ProductBox box)
        {
            box = null;
            if (!TryGetSender(senderId, slotIndex, out carry)) return false;

            box = carry.HeldItem as ProductBox;
            if (box == null || !box.IsHeld || box.Holder != carry)
            {
                carry.ServerNotify("Elinde ürün kutusu yok");
                return false;
            }

            if (!IsWithinReach(slotIndex, carry))
            {
                carry.ServerNotify("Çok uzak");
                return false;
            }

            return true;
        }
    }
}
