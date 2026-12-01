using System.Collections.Generic;
using UnityEngine;

namespace GuitarShop.Items
{
    /// <summary>
    /// Tüm ürünlerin tek kayıt noktası. Ağdan gelen NetId'yi ya da metin kimliğini ProductData'ya çevirir.
    /// </summary>
    [CreateAssetMenu(menuName = "Guitar Shop/Product Database", fileName = "ProductDatabase")]
    public class ProductDatabase : ScriptableObject
    {
        [SerializeField] private List<ProductData> products = new List<ProductData>();

        private Dictionary<int, ProductData> _byNetId;
        private Dictionary<string, ProductData> _byId;

        public IReadOnlyList<ProductData> Products => products;

        public bool TryGet(int netId, out ProductData product)
        {
            EnsureBuilt();
            return _byNetId.TryGetValue(netId, out product);
        }

        public bool TryGet(string textId, out ProductData product)
        {
            EnsureBuilt();
            product = null;
            return textId != null && _byId.TryGetValue(textId, out product);
        }

        /// <summary>Bulunamazsa (veya 0 ise) null.</summary>
        public ProductData Get(int netId) => netId != 0 && TryGet(netId, out var p) ? p : null;

        private void OnEnable() => _byNetId = null;

        private void OnValidate()
        {
            _byNetId = null;
            EnsureBuilt();
        }

        private void EnsureBuilt()
        {
            if (_byNetId != null) return;

            _byNetId = new Dictionary<int, ProductData>();
            _byId = new Dictionary<string, ProductData>();

            foreach (var product in products)
            {
                if (product == null) continue;

                if (string.IsNullOrWhiteSpace(product.Id))
                {
                    Debug.LogError($"[ProductDatabase] '{product.name}' için kimlik (id) boş.", product);
                    continue;
                }
                if (_byId.TryGetValue(product.Id, out var sameId))
                {
                    Debug.LogError($"[ProductDatabase] Tekrar eden kimlik '{product.Id}': '{sameId.name}' ve '{product.name}'.", product);
                    continue;
                }
                if (_byNetId.TryGetValue(product.NetId, out var sameHash))
                {
                    Debug.LogError($"[ProductDatabase] NetId çakışması: '{sameHash.Id}' ve '{product.Id}'. Yeni ürünün kimliğini değiştir (eskisine dokunma).", product);
                    continue;
                }

                _byId.Add(product.Id, product);
                _byNetId.Add(product.NetId, product);
            }
        }

#if UNITY_EDITOR
        [ContextMenu("Projedeki tüm ProductData'ları topla")]
        private void CollectAllInProject()
        {
            products.Clear();
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:" + nameof(ProductData)))
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                var product = UnityEditor.AssetDatabase.LoadAssetAtPath<ProductData>(path);
                if (product != null) products.Add(product);
            }
            products.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));

            _byNetId = null;
            EnsureBuilt();
            UnityEditor.EditorUtility.SetDirty(this);
            Debug.Log($"[ProductDatabase] {products.Count} ürün toplandı.", this);
        }
#endif
    }
}
