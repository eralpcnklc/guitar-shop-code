using UnityEngine;

namespace GuitarShop.Items
{
    /// <summary>
    /// SADECE YEREL: Humanoid bir karakterin (müşteri, diğer oyuncular) elindeki nesneyi nereye bağlayacağı.
    /// Kural ProductData'daki "NPC tutuşu"dur:
    /// - OneHand / ByNeck: sağ el kemiği (ofset ProductData'dan).
    /// - TwoHanded ve ürün olmayan nesneler (kutu): göğüs önündeki nokta. Oyun başında, dünya pozu korunarak
    ///   göğüs kemiğine bağlanır; böylece yürürken gövdeyle birlikte hareket eder.
    /// Ağa hiçbir şey gitmez; model değişirse sadece Animator referansını güncellemek yeter.
    /// </summary>
    public class HumanoidHoldRig : MonoBehaviour
    {
        [Tooltip("Visual altındaki karakter modelinin Animator'ı (Humanoid). SİLME: el ve göğüs kemikleri buradan bulunur.")]
        [SerializeField] private Animator animator;

        [Tooltip("Göğüs önündeki tutma noktası (müşteride HoldAnchor, oyuncuda TPHoldAnchor). SİLME.")]
        [SerializeField] private Transform chestAnchor;

        [Tooltip("Göğüs noktası oyun başında göğüs kemiğine bağlansın mı?")]
        [SerializeField] private bool chestAnchorFollowsBone = true;

        private Transform _rightHand;
        private bool _resolved;

        public Animator Animator => animator;

        // Start: Animator'ın Avatar'ı kesin bağlanmış olur.
        private void Start() => Resolve();

        private void Resolve()
        {
            if (_resolved) return;
            _resolved = true;

            if (animator == null || !animator.isHuman)
            {
                Debug.LogWarning($"[{nameof(HumanoidHoldRig)}] '{name}': Humanoid Animator yok; ürünler göğüs noktasında görünecek.", this);
                return;
            }

            _rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);

            if (chestAnchorFollowsBone && chestAnchor != null)
            {
                Transform chest = animator.GetBoneTransform(HumanBodyBones.UpperChest);
                if (chest == null) chest = animator.GetBoneTransform(HumanBodyBones.Chest);
                if (chest != null) chestAnchor.SetParent(chest, worldPositionStays: true);
            }
        }

        /// <summary>Tutuş tipine göre bağlantı noktası. El kemiği bulunamazsa göğüs noktası.</summary>
        public Transform GetAnchor(NpcHoldType type)
        {
            Resolve();
            if (type != NpcHoldType.TwoHanded && _rightHand != null) return _rightHand;
            return chestAnchor != null ? chestAnchor : transform;
        }

        /// <summary>
        /// NPC tutuş kuralıyla eldeki nesnenin pozu. Ofsetler her karede SO'dan okunur (Play modunda canlı ayar).
        /// </summary>
        public bool TryGetHoldPose(PickupItem item, out Transform anchor, out Vector3 offset, out Quaternion rotation)
        {
            // Serbest ürün: ProductData "NPC tutuşu"; kutu: BoxHoldSettings; diğerleri: göğüs önü, ofsetsiz.
            item.GetNpcHoldPose(out NpcHoldType type, out offset, out rotation);
            anchor = GetAnchor(type);
            return anchor != null;
        }

        /// <summary>Nesnenin NPC tutuş tipi. Ürün olmayan nesneler (kutu) TwoHanded sayılır.</summary>
        public static NpcHoldType HoldTypeOf(PickupItem item)
        {
            item.GetNpcHoldPose(out NpcHoldType type, out _, out _);
            return type;
        }
    }
}
