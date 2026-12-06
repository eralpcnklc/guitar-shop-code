using UnityEngine;

namespace GuitarShop.Items
{
    /// <summary>
    /// Sadece yerel: serbest ürünün senkronlanmış ürün kimliğinden görseli ve fizik şeklini kurar.
    /// - ProductData.DisplayPrefab, "Visual" alt objesinin altına oluşturulur (prefab'ın collider'ları kapatılır).
    /// - Görsel, sınırlarının merkezi kök noktaya gelecek şekilde ortalanır.
    /// - Kökteki BoxCollider görselin sınırlarına göre boyutlanır.
    /// Her bilgisayar aynı prefab'dan aynı sonucu üretir; bu yüzden senkronlanmaz.
    /// Fizik sadece host'ta çalışır, client'larda collider sadece raycast (alma) içindir.
    /// </summary>
    [RequireComponent(typeof(LooseProduct))]
    public class LooseProductView : MonoBehaviour
    {
        [Tooltip("Kökteki fizik collider'ı. Boyutu ürüne göre ayarlanır.")]
        [SerializeField] private BoxCollider physicsCollider;

        [Tooltip("Görsel ile collider arasında bırakılacak en küçük kalınlık (çok ince ürünler için).")]
        [SerializeField] private float minColliderSize = 0.03f;

        private LooseProduct _product;
        private GameObject _instance;
        private int _shownProductId;

        private void Awake()
        {
            _product = GetComponent<LooseProduct>();
            if (physicsCollider == null) physicsCollider = GetComponent<BoxCollider>();
            _product.ProductChanged += Refresh;
        }

        private void OnDestroy()
        {
            if (_product != null) _product.ProductChanged -= Refresh;
        }

        private void Refresh()
        {
            ProductData product = _product.Product;
            int productId = product != null ? product.NetId : 0;
            if (productId == _shownProductId) return;
            _shownProductId = productId;

            if (_instance != null)
            {
                _instance.SetActive(false);
                Destroy(_instance);
                _instance = null;
            }

            Transform visualRoot = GetVisualRoot();
            if (product == null || product.DisplayPrefab == null || visualRoot == null)
            {
                _product.RefreshHandGripPoints();
                return;
            } 

            _instance = Instantiate(product.DisplayPrefab, visualRoot);
            _instance.name = product.Id;
            _instance.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            _instance.transform.localScale = Vector3.one;

            // Görsel sadece görüntü: raycast'i ve fiziği etkilemesin (asıl collider kökte).
            foreach (var col in _instance.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            foreach (var rb in _instance.GetComponentsInChildren<Rigidbody>(true)) rb.isKinematic = true;

            if (!TryGetLocalBounds(_instance.transform, out Bounds bounds))
            {
                bounds = new Bounds(Vector3.zero, Vector3.one * 0.1f);
            }

            // Sınırların merkezi kök noktaya gelsin; collider da tam görselin üstüne otursun.
            _instance.transform.localPosition = -bounds.center;

            if (physicsCollider != null)
            {
                Vector3 size = bounds.size;
                size.x = Mathf.Max(size.x, minColliderSize);
                size.y = Mathf.Max(size.y, minColliderSize);
                size.z = Mathf.Max(size.z, minColliderSize);
                physicsCollider.center = Vector3.zero;
                physicsCollider.size = size;
            }
            _product.RefreshHandGripPoints();
            _product.RecomputeDropRadius();
        }

        private Transform GetVisualRoot()
        {
            // PickupItem'ın "Visual" alt objesi; collider içermez, eldeyken anchor'ı takip eder.
            Transform visual = transform.Find("Visual");
            return visual != null ? visual : transform;
        }

        /// <summary>
        /// Görselin sınırları, görsel kökünün kendi uzayında. Dünya pozisyonundan / eldeki ölçekten etkilenmez,
        /// bu yüzden her bilgisayarda ve her durumda aynı sonucu verir.
        /// </summary>
        private static bool TryGetLocalBounds(Transform root, out Bounds result)
        {
            result = default;
            bool any = false;
            Matrix4x4 toRoot = root.worldToLocalMatrix;

            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is ParticleSystemRenderer) continue;

                Bounds local = renderer.localBounds;
                Matrix4x4 m = toRoot * renderer.localToWorldMatrix;
                Vector3 c = local.center;
                Vector3 e = local.extents;

                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3(
                        c.x + ((i & 1) == 0 ? -e.x : e.x),
                        c.y + ((i & 2) == 0 ? -e.y : e.y),
                        c.z + ((i & 4) == 0 ? -e.z : e.z));
                    Vector3 p = m.MultiplyPoint3x4(corner);

                    if (!any)
                    {
                        result = new Bounds(p, Vector3.zero);
                        any = true;
                    }
                    else result.Encapsulate(p);
                }
            }
            return any;
        }
    }
}
