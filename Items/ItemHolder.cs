using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace GuitarShop.Items
{
    /// <summary>
    /// Bir PickupItem'ı tutabilen her şeyin ortak tabanı: oyuncu (PlayerCarry) ve ileride
    /// müşteri / hırsız NPC'leri. PickupItem tutanı bu sınıf üzerinden tanır, oyuncuya bağlı değildir.
    ///
    /// Host'ta tutulan ve senkronlanan: eldeki nesne (NetworkObjectReference, sadece host yazar).
    /// Kimlik: tutanın NetworkObjectId'si (oyuncu da NPC de bir NetworkObject'tir).
    /// Senkronlanmayan: eldeki nesnenin pozisyonu. Her peer görseli HoldAnchor'a bağlı çizer.
    /// </summary>
    public abstract class ItemHolder : NetworkBehaviour
    {
        public const ulong NoHolder = ulong.MaxValue;

        // NetworkObjectId -> tutucu. Host'ta ve client'larda spawn olmuş tüm tutucular.
        private static readonly Dictionary<ulong, ItemHolder> s_ById = new Dictionary<ulong, ItemHolder>();

        public static bool TryGet(ulong holderId, out ItemHolder holder)
        {
            holder = null;
            return holderId != NoHolder && s_ById.TryGetValue(holderId, out holder) && holder != null;
        }

        private readonly NetworkVariable<NetworkObjectReference> _heldItem = new NetworkVariable<NetworkObjectReference>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        // Spawn sırasında kaydolan kimlik (despawn'da NetworkObjectId okunamayabilir).
        private ulong _registeredId = NoHolder;

        /// <summary>PickupItem'ın "kimin elinde" alanına yazılan kimlik.</summary>
        public ulong HolderId => NetworkObjectId;

        public PickupItem HeldItem =>
            _heldItem.Value.TryGet(out NetworkObject obj, NetworkManager) ? obj.GetComponent<PickupItem>() : null;

        public bool IsHolding => HeldItem != null;

        /// <summary>Eldeki nesnenin NPC tutuş tipi (yerel). Ürün olmayan nesneler (kutu) TwoHanded sayılır.</summary>
        public bool TryGetHeldHoldType(out NpcHoldType type)
        {
            PickupItem item = HeldItem;
            type = NpcHoldType.OneHand;
            if (item == null) return false;
            type = HumanoidHoldRig.HoldTypeOf(item);
            return true;
        }

        /// <summary>Host: alma / yerleştirme mesafe kontrolünün başlangıç noktası (oyuncuda göz).</summary>
        public abstract Vector3 ReachOrigin { get; }

        /// <summary>Bu bilgisayarda eldeki nesnenin görüneceği nokta.</summary>
        public abstract Transform HoldAnchor { get; }

        /// <summary>Bu bilgisayarda birinci şahıs görünüm mü? (Yerel oyuncu = evet, diğer oyuncular ve NPC = hayır.)</summary>
        public virtual bool IsFirstPersonView => false;

        /// <summary>
        /// SADECE YEREL GÖRSEL: tutucu eldeki nesnenin pozunu kendisi belirlemek isterse true döner
        /// (ör. müşteri: ürün tipine göre el kemiği ya da göğüs önü). false = varsayılan yol
        /// (HoldAnchor + nesnenin kendi tutuş pozu). Her karede çağrılır; ağa hiçbir şey gitmez.
        /// </summary>
        public virtual bool TryGetHoldPose(PickupItem item, out Transform anchor, out Vector3 offset,
                                           out Quaternion rotation)
        {
            anchor = null;
            offset = Vector3.zero;
            rotation = Quaternion.identity;
            return false;
        }

        public override void OnNetworkSpawn()
        {
            _registeredId = NetworkObjectId;
            s_ById[_registeredId] = this;
            _heldItem.OnValueChanged += HandleHeldItemChanged;
        }

        public override void OnNetworkDespawn()
        {
            _heldItem.OnValueChanged -= HandleHeldItemChanged;

            // Host: tutan ayrılıyorsa elindekini önüne bırak (nesne kilitli kalmasın).
            if (IsServer && NetworkManager != null && !NetworkManager.ShutdownInProgress)
            {
                PickupItem item = HeldItem;
                if (item != null && item.IsSpawned)
                {
                    GetDropPose(item, out Vector3 position, out Quaternion rotation);
                    item.ServerDrop(position, rotation);
                }
            }

            if (s_ById.TryGetValue(_registeredId, out var registered) && registered == this)
            {
                s_ById.Remove(_registeredId);
            }
            _registeredId = NoHolder;
        }

        private void HandleHeldItemChanged(NetworkObjectReference previous, NetworkObjectReference current) =>
            OnHeldItemChanged();

        /// <summary>Eldeki nesne değişti (herkeste).</summary>
        protected virtual void OnHeldItemChanged() { }

        /// <summary>Host: tutan ayrılırken / despawn olurken eldeki nesnenin bırakılacağı yer.</summary>
        protected abstract void GetDropPose(PickupItem item, out Vector3 position, out Quaternion rotation);

        /// <summary>Host: isteği reddedilen tutucuya geri bildirim. Oyuncuda ekrana yazılır, NPC'de yok sayılır.</summary>
        public virtual void ServerNotify(string reason) { }

        /// <summary>Sadece PickupItem çağırır (host'ta).</summary>
        internal void ServerSetHeldItem(PickupItem item)
        {
            // Despawn sırasında (tutan ayrılıyor) yazmaya gerek yok.
            if (!IsServer || !IsSpawned) return;
            _heldItem.Value = item != null ? new NetworkObjectReference(item.NetworkObject) : default;
        }

        // Domain reload kapalıyken Play Mode'lar arasında eski kayıt kalmasın.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => s_ById.Clear();
    }
}
