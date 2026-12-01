using System.Collections.Generic;
using GuitarShop.Items;
using UnityEngine;

namespace GuitarShop.Shop
{
    /// <summary>
    /// Sadece yerel: yuvanın senkronlanmış içeriğine bakarak ürün görsellerini oluşturur.
    /// Görseller ağ nesnesi değildir; her bilgisayar aynı içerikten aynı görüntüyü üretir.
    /// DisplaySlot ile aynı objeye eklenir.
    /// </summary>
    [RequireComponent(typeof(DisplaySlot))]
    public class DisplaySlotView : MonoBehaviour
    {
        private DisplaySlot _slot;
        private DisplayFurniture _furniture;

        private readonly List<GameObject> _instances = new List<GameObject>();
        private int _shownProductId;

        private void Awake()
        {
            _slot = GetComponent<DisplaySlot>();
            _furniture = _slot.Furniture;
        }

        private void OnEnable()
        {
            if (_furniture != null) _furniture.SlotChanged += HandleSlotChanged;
            Refresh();
        }

        private void OnDisable()
        {
            if (_furniture != null) _furniture.SlotChanged -= HandleSlotChanged;
        }

        private void HandleSlotChanged(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex == _slot.Index) Refresh();
        }

        private void Refresh()
        {
            if (_furniture == null) return;

            SlotContent content = _slot.Content; // spawn olmadıysa boş döner
            ProductData product = content.IsEmpty ? null : _furniture.GetProduct(content.ProductId);

            // Ürün değiştiyse eski görselleri tamamen at.
            int productId = product != null ? product.NetId : 0;
            if (productId != _shownProductId)
            {
                ClearInstances();
                _shownProductId = productId;
            }

            if (product == null || product.DisplayPrefab == null) return;

            int count = Mathf.Min(content.Count, Mathf.Max(1, _slot.GetCapacity(product)));

            // Eksikleri oluştur, fazlaları gizle (havuz: tekrar eklenince yeniden kullanılır).
            while (_instances.Count < count)
            {
                _instances.Add(CreateInstance(product, _instances.Count));
            }
            for (int i = 0; i < _instances.Count; i++)
            {
                if (_instances[i] != null) _instances[i].SetActive(i < count);
            }
        }

        private GameObject CreateInstance(ProductData product, int index)
        {
            Transform anchor = _slot.Anchor;
            Pose pose = SlotLayout.GetLocalPose(_slot.SlotType, _slot.ShelfSize, product, index);

            GameObject instance = Instantiate(product.DisplayPrefab, anchor);
            instance.name = $"{product.Id}_{index}";
            instance.transform.SetLocalPositionAndRotation(pose.position, pose.rotation);

            // Görsel sadece görüntü: raycast'i ve fiziği etkilemesin.
            foreach (var col in instance.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            foreach (var rb in instance.GetComponentsInChildren<Rigidbody>(true)) rb.isKinematic = true;

            return instance;
        }

        private void ClearInstances()
        {
            foreach (var instance in _instances)
            {
                if (instance != null) Destroy(instance);
            }
            _instances.Clear();
        }
    }
}
