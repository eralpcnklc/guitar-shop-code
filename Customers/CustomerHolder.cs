using GuitarShop.Items;
using UnityEngine;

namespace GuitarShop.Customers
{
    /// <summary>
    /// Müşterinin eli. Ortak tutma mantığı (eldeki nesne, kayıt, despawn olunca yere bırakma) ItemHolder'da.
    /// Burada sadece NPC'ye özel bağlantı noktaları var.
    ///
    /// Host'ta tutulan ve senkronlanan: eldeki nesne (ItemHolder'ın NetworkVariable'ı).
    /// Senkronlanmayan (her bilgisayarda yerel): eldeki nesnenin nereye bağlanacağı. Ürünün NPC tutuş tipine göre
    /// OneHand / ByNeck = sağ el kemiği, TwoHanded (ve ürün olmayan nesneler) = göğüs önündeki nokta.
    /// Ofsetler her karede ProductData'dan okunur (Play modunda canlı ayar).
    /// </summary>
    public class CustomerHolder : ItemHolder
    {
        [Tooltip("Göğüs önündeki tutma noktası. SİLME: kod bu objeyi kullanır.")]
        [SerializeField] private Transform holdAnchor;

        [Tooltip("Baş / göz hizası. Host'ta raftan alma mesafesi buradan ölçülür. SİLME.")]
        [SerializeField] private Transform reachPoint;

        [Tooltip("Karakter modelinin tutma noktaları (el kemiği, göğüs). Boşsa her şey HoldAnchor'da görünür.")]
        [SerializeField] private CustomerRig rig;

        [Header("Despawn olurken eldekini bırakma (host)")]
        [SerializeField] private float dropForward = 0.45f;
        [SerializeField] private float dropHeight = 0.9f;

        public override Vector3 ReachOrigin =>
            reachPoint != null ? reachPoint.position : transform.position + Vector3.up * 1.6f;

        public override Transform HoldAnchor => holdAnchor != null ? holdAnchor : transform;

        public override bool TryGetHoldPose(PickupItem item, out Transform anchor, out Vector3 offset,
                                            out Quaternion rotation)
        {
            // Her karede SO'dan okunur: Play modunda Inspector değişikliği anında görünür.
            if (rig != null) return rig.TryGetHoldPose(item, out anchor, out offset, out rotation);

            item.GetNpcHoldPose(out _, out offset, out rotation);
            anchor = HoldAnchor;
            return true;
        }

        protected override void GetDropPose(PickupItem item, out Vector3 position, out Quaternion rotation)
        {
            Vector3 forward = transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
            forward.Normalize();

            position = transform.position + forward * dropForward + Vector3.up * dropHeight;
            rotation = Quaternion.LookRotation(forward);
        }
    }
}
