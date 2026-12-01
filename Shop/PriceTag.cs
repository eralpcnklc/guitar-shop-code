using GuitarShop.Core;
using GuitarShop.Interaction;
using GuitarShop.Items;
using GuitarShop.UI;
using TMPro;
using UnityEngine;

namespace GuitarShop.Shop
{
    /// <summary>
    /// Yuvanın önündeki küçük fiyat etiketi. Ağ bileşeni değildir: yuva içeriği (DisplayFurniture) ve
    /// fiyatlar (PriceBook) senkronlanır, etiket bunlardan yerelde türetilir.
    /// Yuva boşken görsel ve collider kapanır. E → fiyat paneli (yerel); fiyat değişikliği PriceBook üzerinden host'a gider.
    ///
    /// Yuvanın ÇOCUĞU olmalı. Kendi küçük trigger collider'ı yuvanın seçim alanının DIŞINDA durmalı
    /// (raycast en yakın collider'ı vurur; içeride kalırsa yuva seçilir).
    /// </summary>
    public class PriceTag : MonoBehaviour, IInteractable
    {
        [Tooltip("Etiketin görünen kısmı (arka plan + yazı). Yuva boşken gizlenir.")]
        [SerializeField] private GameObject visualRoot;
        [SerializeField] private TMP_Text priceText;
        [Tooltip("Etiketin kendi küçük (trigger) collider'ı. Yuva boşken kapanır.")]
        [SerializeField] private Collider tagCollider;

        private DisplaySlot _slot;
        private DisplayFurniture _furniture;
        private int _shownProductId = -1;
        private int _shownPrice = -1;

        private void Awake()
        {
            _slot = GetComponentInParent<DisplaySlot>();
            _furniture = _slot != null ? _slot.Furniture : null;
            if (tagCollider == null) tagCollider = GetComponent<Collider>();

            if (_slot == null) Debug.LogError($"[{nameof(PriceTag)}] '{name}' bir DisplaySlot'un altında değil.", this);
        }

        private void OnEnable()
        {
            if (_furniture != null) _furniture.SlotChanged += HandleSlotChanged;
            PriceBook.PricesChanged += HandlePricesChanged;
            Refresh();
        }

        private void OnDisable()
        {
            if (_furniture != null) _furniture.SlotChanged -= HandleSlotChanged;
            PriceBook.PricesChanged -= HandlePricesChanged;
        }

        private void HandleSlotChanged(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex == _slot.Index) Refresh();
        }

        private void HandlePricesChanged(int productId)
        {
            if (productId == 0 || productId == _shownProductId) Refresh();
        }

        /// <summary>Yuvadaki ürün; boşsa / spawn olmadıysa null.</summary>
        private ProductData CurrentProduct
        {
            get
            {
                if (_slot == null || _furniture == null) return null;
                SlotContent content = _slot.Content; // spawn olmadıysa boş döner
                return content.IsEmpty ? null : _furniture.GetProduct(content.ProductId);
            }
        }

        private void Refresh()
        {
            ProductData product = CurrentProduct;
            PriceBook book = PriceBook.Instance;
            bool visible = product != null && book != null && book.IsSpawned;

            if (visualRoot != null && visualRoot.activeSelf != visible) visualRoot.SetActive(visible);
            if (tagCollider != null) tagCollider.enabled = visible;

            if (!visible)
            {
                _shownProductId = product != null ? product.NetId : 0;
                _shownPrice = -1;
                return;
            }

            int price = book.GetPrice(product);
            if (product.NetId == _shownProductId && price == _shownPrice) return;

            _shownProductId = product.NetId;
            _shownPrice = price;
            if (priceText != null) priceText.text = MoneyFormat.Format(price);
        }

        // ---------- IInteractable (yerel oyuncu) ----------

        public InteractionOption GetOption(PlayerInteractor interactor, InteractionKind kind)
        {
            if (kind != InteractionKind.Primary) return InteractionOption.None;

            ProductData product = CurrentProduct;
            if (product == null) return InteractionOption.None;

            if (PriceTagScreenUI.Instance == null || PriceBook.Instance == null || !PriceBook.Instance.IsSpawned)
            {
                return InteractionOption.Blocked("Fiyat sistemi kurulmamış");
            }
            return InteractionOption.Available($"E ile fiyatı değiştir: {product.DisplayName}");
        }

        public void Interact(PlayerInteractor interactor, InteractionKind kind)
        {
            if (kind != InteractionKind.Primary || PriceTagScreenUI.Instance == null) return;

            ProductData product = CurrentProduct;
            if (product != null) PriceTagScreenUI.Instance.Open(product);
        }
    }
}
