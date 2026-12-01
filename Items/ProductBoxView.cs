using UnityEngine;

namespace GuitarShop.Items
{
    /// <summary>
    /// Sadece yerel görünüm (greybox): kutuyu içindeki ürünün rengine boyar, boş kutuyu gri gösterir.
    /// Ağ ile ilgisi yok; ProductBox'ın senkronlanmış içeriğine bakar.
    /// </summary>
    public class ProductBoxView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"); // URP Lit
        private static readonly int ColorId = Shader.PropertyToID("_Color");   // Built-in
        
        private BoxCollider _boxCollider;
        private Vector3 _baseScale;
        private Vector3 _baseColliderSize;
        private Vector3 _baseColliderCenter;   

        [SerializeField] private Transform visual;

        [SerializeField] private ProductBox box;
        [SerializeField] private Renderer[] renderers;
        [SerializeField] private Color emptyColor = new Color(0.45f, 0.45f, 0.45f);

        private MaterialPropertyBlock _block;

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            if (box == null) box = GetComponentInParent<ProductBox>();
            if (renderers == null || renderers.Length == 0) renderers = GetComponentsInChildren<Renderer>();
            if (_boxCollider != null)
            {
                _baseColliderSize = _boxCollider.size;
                _baseColliderCenter = _boxCollider.center;
            }
            else
            {
                Debug.LogWarning("ProductBoxView: BoxCollider not found on " + name);
            }
            _baseScale = visual.localScale;
            
            
        }

        private void OnEnable()
        {
            if (box != null) box.ContentsChanged += Apply;
            Apply();
        }

        private void OnDisable()
        {
            if (box != null) box.ContentsChanged -= Apply;
        }

        private void Apply()
        {
            if (box == null || _block == null) return;

            ProductData product = box.Product;
            Color color;
            if (product != null)
            {
               visual.localScale = Vector3.Scale(_baseScale, product.BoxScale);
               color = product.BoxColor;
               if(_boxCollider != null)
               {
                   _boxCollider.size = Vector3.Scale(_baseColliderSize, product.BoxScale);
                   _boxCollider.center = Vector3.Scale(_baseColliderCenter, product.BoxScale);
               }
            }
            else
            {
                color = emptyColor;
            }
            foreach (var r in renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, color);
                _block.SetColor(ColorId, color);
                r.SetPropertyBlock(_block);
            }
        }
    }
}
