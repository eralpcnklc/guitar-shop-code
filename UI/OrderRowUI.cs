using System;
using GuitarShop.Core;
using GuitarShop.Items;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GuitarShop.UI
{
    /// <summary>Sipariş ekranında tek ürün satırı: ad, kutu başına adet, kutu fiyatı, − adet +. Sadece yerel.</summary>
    public class OrderRowUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text unitsText;
        [SerializeField] private TMP_Text priceText;
        [SerializeField] private TMP_Text countText;
        [SerializeField] private Button minusButton;
        [SerializeField] private Button plusButton;

        private Action<int> _onDelta;

        public ProductData Product { get; private set; }

        /// <param name="onDelta">−1 / +1 tıklamasında çağrılır.</param>
        public void Setup(ProductData product, Action<int> onDelta)
        {
            Product = product;
            _onDelta = onDelta;

            nameText.text = product.DisplayName;
            unitsText.text = $"{product.UnitsPerBox} adet";
            priceText.text = MoneyFormat.Format(product.BoxWholesalePrice);

            minusButton.onClick.RemoveAllListeners();
            plusButton.onClick.RemoveAllListeners();
            minusButton.onClick.AddListener(() => _onDelta?.Invoke(-1));
            plusButton.onClick.AddListener(() => _onDelta?.Invoke(+1));
        }

        public void SetCount(int boxes, bool canAdd)
        {
            countText.text = boxes.ToString();
            minusButton.interactable = boxes > 0;
            plusButton.interactable = canAdd;
        }
    }
}
