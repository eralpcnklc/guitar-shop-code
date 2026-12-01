using System;
using Unity.Netcode;
using UnityEngine;

namespace GuitarShop.Items
{
    /// <summary>
    /// Tek bir ürün, elde taşınabilir / yere bırakılabilir ("serbest ürün"). Alma, taşıma, bırakma PickupItem'dan gelir;
    /// tutan oyuncu da olabilir, ileride müşteri / hırsız NPC'si de (ItemHolder).
    ///
    /// Host'ta tutulan ve senkronlanan: ürün NetId'si ve durumu (Sağlam / Hasarlı) — NetworkVariable, sadece host yazar.
    /// Senkronlanmayan: görsel ve collider boyu (LooseProductView, ürün kimliğinden yerelde kurulur).
    /// Host'ta oluşturulur (LooseProductFactory); yuvaya konunca despawn olur.
    /// </summary>
    public class LooseProduct : PickupItem
    {
        [SerializeField] private ProductDatabase database;

        private readonly NetworkVariable<int> _productId = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<ProductCondition> _condition = new NetworkVariable<ProductCondition>(
            ProductCondition.Intact, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        // Host: spawn öncesi hazırlanan değerler (OnNetworkSpawn'da yazılır, spawn verisiyle herkese gider).
        private int _pendingProductId;
        private ProductCondition _pendingCondition;

        /// <summary>Ürün kimliği geldi / değişti (yerel görsel için). Spawn anında da bir kez tetiklenir.</summary>
        public event Action ProductChanged;

        public ProductDatabase Database => database;
        public int ProductId => _productId.Value;
        public ProductCondition Condition => _condition.Value;
        public bool IsDamaged => _condition.Value == ProductCondition.Damaged;
        public ProductData Product => database != null ? database.Get(_productId.Value) : null;

        public override string DisplayName
        {
            get
            {
                ProductData product = Product;
                string name = product != null ? product.DisplayName : "Ürün";
                return IsDamaged ? $"{name} (hasarlı)" : name;
            }
        }

        /// <summary>Sadece host, Spawn'dan ÖNCE çağrılır. Değerler OnNetworkSpawn'da yazılır ve spawn verisiyle herkese gider.</summary>
        public void ServerPrepare(int productId, ProductCondition condition)
        {
            _pendingProductId = productId;
            _pendingCondition = condition;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            _productId.OnValueChanged += HandleProductChanged;

            if (database == null)
            {
                Debug.LogError($"[{nameof(LooseProduct)}] '{name}' için ProductDatabase atanmamış.", this);
            }

            if (IsServer && _pendingProductId != 0)
            {
                _productId.Value = _pendingProductId;
                _condition.Value = _pendingCondition;
                _pendingProductId = 0;
            }

            ProductChanged?.Invoke();
        }

        public override void OnNetworkDespawn()
        {
            _productId.OnValueChanged -= HandleProductChanged;
            base.OnNetworkDespawn();
        }

        private void HandleProductChanged(int previous, int current) => ProductChanged?.Invoke();

        /// <summary>Sadece host. İleride vurma / düşürme mekaniği kullanacak.</summary>
        public void ServerSetCondition(ProductCondition condition)
        {
            if (IsServer) _condition.Value = condition;
        }

        protected override void GetHoldPose(bool firstPerson, out Vector3 offset, out Quaternion rotation, out float scale)
        {
            ProductData product = Product;
            if (product != null)
            {
                // Her karede ScriptableObject'ten okunur: Play modunda Inspector'daki değişiklik anında görünür.
                product.GetHoldPose(firstPerson, out offset, out rotation, out scale);
                return;
            }
            base.GetHoldPose(firstPerson, out offset, out rotation, out scale);
        }

        public override void GetNpcHoldPose(out NpcHoldType type, out Vector3 offset, out Quaternion rotation)
        {
            ProductData product = Product;
            if (product != null) product.GetNpcHoldPose(out type, out offset, out rotation);
            else base.GetNpcHoldPose(out type, out offset, out rotation);
        }

#if UNITY_EDITOR
        [ContextMenu("Test: Hasarlı yap (host, Play modunda)")]
        private void DebugMarkDamaged() => ServerSetCondition(ProductCondition.Damaged);

        [ContextMenu("Test: Sağlam yap (host, Play modunda)")]
        private void DebugMarkIntact() => ServerSetCondition(ProductCondition.Intact);
#endif
    }
}
