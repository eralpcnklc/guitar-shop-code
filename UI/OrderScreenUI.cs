using System.Collections.Generic;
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
    /// Bilgisayardaki toptan sipariş ekranı. TAMAMEN YEREL: sepet bu bilgisayarda tutulur, senkronlanmaz.
    /// Ekrandaki toplam sadece tahmindir; "Sipariş ver" sepeti host'a yollar, tutarı host hesaplar.
    /// Esc veya Kapat ile kapanır. Açıkken hareket / bakış / etkileşim durur (LocalUIState).
    /// </summary>
    public class OrderScreenUI : MonoBehaviour
    {
        public static OrderScreenUI Instance { get; private set; }

        [SerializeField] private GameObject panel;
        [SerializeField] private RectTransform rowContainer;
        [Tooltip("Kapalı duran satır şablonu; her ürün için kopyalanır.")]
        [SerializeField] private OrderRowUI rowTemplate;
        [SerializeField] private TMP_Text moneyText;
        [SerializeField] private TMP_Text totalText;
        [SerializeField] private TMP_Text messageText;
        [SerializeField] private Button orderButton;
        [SerializeField] private Button clearButton;
        [SerializeField] private Button closeButton;

        [SerializeField] private Color normalTotalColor = Color.white;
        [SerializeField] private Color unaffordableColor = new Color(1f, 0.45f, 0.4f);
        [SerializeField] private Color successColor = new Color(0.55f, 0.95f, 0.55f);
        [SerializeField] private Color errorColor = new Color(1f, 0.55f, 0.45f);

        [Tooltip("Host cevap vermezse bu süre sonra buton tekrar açılır.")]
        [SerializeField, Min(0.5f)] private float requestTimeout = 3f;

        private readonly Dictionary<int, int> _cart = new Dictionary<int, int>();
        private readonly List<OrderRowUI> _rows = new List<OrderRowUI>();

        private OrderService _service;
        private float _pendingUntil;
        private bool _wasPending;
        private int _shownMoney = int.MinValue;

        public bool IsOpen => panel != null && panel.activeSelf;
        private bool IsPending => Time.unscaledTime < _pendingUntil;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogError($"[{nameof(OrderScreenUI)}] Sahnede birden fazla sipariş ekranı var.", this);
                return;
            }
            Instance = this;

            if (rowTemplate != null) rowTemplate.gameObject.SetActive(false);
            if (panel != null) panel.SetActive(false);

            orderButton.onClick.AddListener(PlaceOrder);
            clearButton.onClick.AddListener(ClearCart);
            closeButton.onClick.AddListener(() => Close());
        }

        private void OnDestroy()
        {
            if (IsOpen) LocalUIState.PopMenu(restoreCursor: false);
            Bind(null);
            if (Instance == this) Instance = null;
        }

        // ================= Aç / kapat =================

        public void Open()
        {
            if (IsOpen) return;

            OrderService service = OrderService.Instance;
            if (service == null || !service.IsSpawned) return;

            UIEventSystemGuard.EnsureReady();
            Bind(service);
            BuildRowsIfNeeded();

            messageText.text = string.Empty;
            _shownMoney = int.MinValue;
            panel.SetActive(true);
            LocalUIState.PushMenu();
            Refresh();
        }

        public void Close(bool restoreCursor = true)
        {
            if (!IsOpen) return;
            panel.SetActive(false);
            LocalUIState.PopMenu(restoreCursor);
        }

        private void Update()
        {
            if (!IsOpen) return;

            // Bağlantı koptu / oyuncu yok: ekranı kapat ama imleci kilitleme (bağlantı menüsü kullanılsın).
            if (_service == null || !_service.IsSpawned || PlayerCarry.Local == null)
            {
                Close(restoreCursor: false);
                return;
            }

            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                Close();
                return;
            }

            int money = CurrentMoney;
            if (money != _shownMoney || IsPending != _wasPending) Refresh();
        }

        // ================= Sepet =================

        private void BuildRowsIfNeeded()
        {
            if (_rows.Count > 0 || _service.Database == null) return;

            foreach (ProductData product in _service.Database.Products)
            {
                if (product == null || !product.IsOrderable) continue;

                OrderRowUI row = Instantiate(rowTemplate, rowContainer);
                row.gameObject.SetActive(true);
                int netId = product.NetId;
                row.Setup(product, delta => ChangeCart(netId, delta));
                _rows.Add(row);
            }

            if (_rows.Count == 0)
            {
                messageText.text = "Sipariş verilebilecek ürün yok (toptan fiyatı 0 olan ürünler listelenmez).";
            }
        }

        private void ChangeCart(int productNetId, int delta)
        {
            _cart.TryGetValue(productNetId, out int current);
            int next = current + delta;

            if (delta > 0 && (next > _service.MaxBoxesPerLine || TotalBoxes() + delta > _service.MaxBoxesPerOrder)) return;
            if (next <= 0) _cart.Remove(productNetId);
            else _cart[productNetId] = next;

            messageText.text = string.Empty;
            Refresh();
        }

        private void ClearCart()
        {
            _cart.Clear();
            messageText.text = string.Empty;
            Refresh();
        }

        private int TotalBoxes()
        {
            int total = 0;
            foreach (int boxes in _cart.Values) total += boxes;
            return total;
        }

        /// <summary>Sadece gösterim için tahmin; asıl tutarı host hesaplar.</summary>
        private long EstimateTotal()
        {
            long total = 0;
            foreach (OrderRowUI row in _rows)
            {
                if (_cart.TryGetValue(row.Product.NetId, out int boxes)) total += row.Product.BoxWholesalePrice * boxes;
            }
            return total;
        }

        private int CurrentMoney => _service != null && _service.Economy != null ? _service.Economy.Money : 0;

        private void Refresh()
        {
            int totalBoxes = TotalBoxes();
            long total = EstimateTotal();
            int money = CurrentMoney;
            bool pending = IsPending;

            _shownMoney = money;
            _wasPending = pending;

            foreach (OrderRowUI row in _rows)
            {
                _cart.TryGetValue(row.Product.NetId, out int boxes);
                bool canAdd = boxes < _service.MaxBoxesPerLine && totalBoxes < _service.MaxBoxesPerOrder;
                row.SetCount(boxes, canAdd);
            }

            moneyText.text = $"Mevcut para: {MoneyFormat.Format(money)}";
            totalText.text = $"Toplam: {MoneyFormat.Format(total)}  ({totalBoxes} kutu)";
            totalText.color = total > money ? unaffordableColor : normalTotalColor;

            // Para yetmese bile basılabilir: "Yetersiz bakiye" cevabını host verir.
            orderButton.interactable = totalBoxes > 0 && !pending;
            clearButton.interactable = totalBoxes > 0 && !pending;
        }

        // ================= Sipariş =================

        private void PlaceOrder()
        {
            if (_service == null || _cart.Count == 0 || IsPending) return;

            _pendingUntil = Time.unscaledTime + requestTimeout;
            messageText.color = normalTotalColor;
            messageText.text = "Sipariş gönderiliyor...";
            _service.RequestOrder(_cart);
            Refresh();
        }

        private void HandleOrderResult(bool success, string message)
        {
            _pendingUntil = 0f;
            if (success) _cart.Clear();

            messageText.color = success ? successColor : errorColor;
            messageText.text = message;
            if (IsOpen) Refresh();
        }

        private void Bind(OrderService service)
        {
            if (_service == service) return;
            if (_service != null) _service.LocalOrderResult -= HandleOrderResult;
            _service = service;
            if (_service != null) _service.LocalOrderResult += HandleOrderResult;
        }
    }
}
