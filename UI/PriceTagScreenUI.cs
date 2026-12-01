using System.Globalization;
using GuitarShop.Core;
using GuitarShop.Items;
using GuitarShop.Player;
using GuitarShop.Shop;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GuitarShop.UI
{
    /// <summary>
    /// Fiyat etiketine E ile açılan küçük panel. TAMAMEN YEREL: yazılan değer bu bilgisayarda tutulur.
    /// "Onayla" fiyatı PriceBook üzerinden host'a yollar; kesin kontrolü (1 ile üst sınır arası) host yapar.
    /// Esc / İptal ile kapanır, Enter onaylar. Açıkken hareket / bakış / etkileşim durur (LocalUIState).
    /// </summary>
    public class PriceTagScreenUI : MonoBehaviour
    {
        public static PriceTagScreenUI Instance { get; private set; }

        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text productNameText;
        [SerializeField] private TMP_Text wholesaleText;
        [SerializeField] private TMP_Text suggestedText;
        [SerializeField] private TMP_Text currentText;
        [SerializeField] private TMP_Text profitText;
        [SerializeField] private TMP_Text messageText;
        [SerializeField] private TMP_InputField priceInput;
        [SerializeField] private Button minusButton;
        [SerializeField] private Button plusButton;
        [SerializeField] private Button suggestedButton;
        [SerializeField] private Button confirmButton;
        [SerializeField] private Button cancelButton;

        [SerializeField] private Color profitColor = new Color(0.55f, 0.95f, 0.55f);
        [SerializeField] private Color lossColor = new Color(1f, 0.5f, 0.45f);
        [SerializeField] private Color warningColor = new Color(1f, 0.8f, 0.35f);

        private ProductData _product;
        private PriceBook _book;
        private int _editPrice;
        private int _shownCurrent = -1;

        public bool IsOpen => panel != null && panel.activeSelf;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogError($"[{nameof(PriceTagScreenUI)}] Sahnede birden fazla fiyat paneli var.", this);
                return;
            }
            Instance = this;

            if (panel != null) panel.SetActive(false);

            minusButton.onClick.AddListener(() => Step(-1));
            plusButton.onClick.AddListener(() => Step(+1));
            suggestedButton.onClick.AddListener(UseSuggested);
            confirmButton.onClick.AddListener(Confirm);
            cancelButton.onClick.AddListener(() => Close());

            priceInput.contentType = TMP_InputField.ContentType.IntegerNumber;
            priceInput.characterLimit = 7;
            priceInput.onValueChanged.AddListener(HandleInputChanged);
            priceInput.onEndEdit.AddListener(_ => WriteInput());
        }

        private void OnDestroy()
        {
            if (IsOpen) LocalUIState.PopMenu(restoreCursor: false);
            if (Instance == this) Instance = null;
        }

        // ================= Aç / kapat =================

        public void Open(ProductData product)
        {
            if (IsOpen || product == null) return;

            PriceBook book = PriceBook.Instance;
            if (book == null || !book.IsSpawned) return;

            UIEventSystemGuard.EnsureReady();
            _book = book;
            _product = product;
            _editPrice = book.GetPrice(product);
            _shownCurrent = -1;

            productNameText.text = product.DisplayName;
            wholesaleText.text = $"Toptan alış (adet): {MoneyFormat.Format(product.WholesalePrice)}";
            suggestedText.text = $"Önerilen fiyat: {MoneyFormat.Format(PriceBook.DefaultPrice(product))}";
            messageText.text = string.Empty;

            panel.SetActive(true);
            LocalUIState.PushMenu();
            WriteInput();
            Refresh();
        }

        public void Close(bool restoreCursor = true)
        {
            if (!IsOpen) return;
            panel.SetActive(false);
            _product = null;
            LocalUIState.PopMenu(restoreCursor);
        }

        private void Update()
        {
            if (!IsOpen) return;

            // Bağlantı koptu / oyuncu yok: paneli kapat ama imleci kilitleme (bağlantı menüsü kullanılsın).
            if (_book == null || !_book.IsSpawned || PlayerCarry.Local == null)
            {
                Close(restoreCursor: false);
                return;
            }

            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame)
                {
                    Close();
                    return;
                }
                if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
                {
                    Confirm();
                    return;
                }
            }

            // Başka bir oyuncu fiyatı değiştirdiyse "Mevcut" satırı güncellensin (yazılan değer korunur).
            if (_book.GetPrice(_product) != _shownCurrent) Refresh();
        }

        // ================= Düzenleme =================

        private int MaxPrice => _book != null ? _book.GetMaxPrice(_product) : PriceBook.MinPrice;

        private void HandleInputChanged(string text)
        {
            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)) value = 0;
            _editPrice = value;
            messageText.text = string.Empty;
            Refresh();
        }

        private void Step(int direction)
        {
            int price = Mathf.Clamp(_editPrice, PriceBook.MinPrice, MaxPrice);
            int step = StepFor(direction > 0 ? price : price - 1);
            _editPrice = Mathf.Clamp(price + direction * step, PriceBook.MinPrice, MaxPrice);
            messageText.text = string.Empty;
            WriteInput();
            Refresh();
        }

        /// <summary>Fiyata göre artış adımı: ucuz üründe 1, pahalı gitarda 100.</summary>
        private static int StepFor(int price)
        {
            if (price < 100) return 1;
            if (price < 1000) return 10;
            if (price < 10000) return 50;
            return 100;
        }

        private void UseSuggested()
        {
            if (_product == null) return;
            _editPrice = PriceBook.DefaultPrice(_product);
            messageText.text = string.Empty;
            WriteInput();
            Refresh();
        }

        private void WriteInput()
        {
            // onValueChanged tetiklenmesin (döngü olmasın).
            priceInput.SetTextWithoutNotify(_editPrice.ToString(CultureInfo.InvariantCulture));
        }

        private void Confirm()
        {
            if (_product == null || _book == null) return;

            int max = MaxPrice;
            if (_editPrice < PriceBook.MinPrice || _editPrice > max)
            {
                // Tahmini kontrol; host da aynı kontrolü yapar.
                messageText.color = warningColor;
                messageText.text = $"Fiyat {MoneyFormat.Format(PriceBook.MinPrice)} ile {MoneyFormat.Format(max)} arasında olmalı";
                return;
            }

            if (_editPrice != _book.GetPrice(_product)) _book.RequestSetPrice(_product, _editPrice);
            Close();
        }

        private void Refresh()
        {
            if (_product == null || _book == null) return;

            int current = _book.GetPrice(_product);
            _shownCurrent = current;
            currentText.text = $"Mevcut satış fiyatı: {MoneyFormat.Format(current)}";

            int max = MaxPrice;
            bool valid = _editPrice >= PriceBook.MinPrice && _editPrice <= max;
            confirmButton.interactable = valid;
            minusButton.interactable = _editPrice > PriceBook.MinPrice;
            plusButton.interactable = _editPrice < max;

            if (!valid)
            {
                profitText.color = warningColor;
                profitText.text = $"Geçerli aralık: {MoneyFormat.Format(PriceBook.MinPrice)} – {MoneyFormat.Format(max)}";
                return;
            }

            long profit = (long)_editPrice - _product.WholesalePrice;
            float margin = _editPrice > 0 ? profit * 100f / _editPrice : 0f;
            string sign = profit > 0 ? "+" : profit < 0 ? "−" : "";
            profitText.color = profit >= 0 ? profitColor : lossColor;
            profitText.text = $"Kâr (adet): {sign}{MoneyFormat.Format(System.Math.Abs(profit))}  (%{margin.ToString("0", CultureInfo.InvariantCulture)})";
        }
    }
}
