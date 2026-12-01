using GuitarShop.Items;
using UnityEngine;

namespace GuitarShop.Shop
{
    /// <summary>
    /// SADECE HOST: serbest ürün (LooseProduct) oluşturur. Mobilyadan ürün alınırken kullanılır;
    /// ileride müşteri / hırsız NPC'leri de aynı yolu kullanacak.
    /// Kendi ağ durumu yok (MonoBehaviour); oluşturduğu nesneler normal NetworkObject'lerdir.
    /// Sahnedeki "ShopSystems" objesinde durur.
    /// </summary>
    public class LooseProductFactory : MonoBehaviour
    {
        public static LooseProductFactory Instance { get; private set; }

        [Tooltip("Serbest ürün prefab'ı. NetworkPrefabs listesinde olmalı.")]
        [SerializeField] private LooseProduct prefab;

        public bool IsReady => prefab != null;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogError($"[{nameof(LooseProductFactory)}] Sahnede birden fazla LooseProductFactory var.", this);
                return;
            }
            Instance = this;
            if (prefab == null) Debug.LogError($"[{nameof(LooseProductFactory)}] Serbest ürün prefab'ı atanmamış.", this);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// Sadece host. Ürünü verilen pozda oluşturur; holder verilirse hemen onun eline verir.
        /// Çağıran, holder'ın eli boş olduğunu önceden kontrol etmelidir (ürün sayısı korunsun diye).
        /// </summary>
        /// <returns>Oluşan nesne; hata olursa null (hiçbir şey oluşmaz).</returns>
        public LooseProduct ServerSpawn(ProductData product, ProductCondition condition, Vector3 position,
                                        Quaternion rotation, ItemHolder holder)
        {
            if (prefab == null || product == null) return null;

            LooseProduct item = Instantiate(prefab, position, rotation);
            item.ServerPrepare(product.NetId, condition);
            item.NetworkObject.Spawn(destroyWithScene: true);

            if (holder != null)
            {
                string error = item.ServerTryGiveTo(holder, checkDistance: false);
                if (error != null)
                {
                    // Ele verilemediyse hiç oluşmamış say: çağıran ürün sayısını değiştirmemiş olmalı.
                    Debug.LogWarning($"[{nameof(LooseProductFactory)}] Ürün ele verilemedi ({error}); geri alındı.", this);
                    item.NetworkObject.Despawn(destroy: true);
                    return null;
                }
            }
            return item;
        }
    }
}
