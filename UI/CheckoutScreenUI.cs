using GuitarShop.Core;
using GuitarShop.Customers;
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
    /// Kasaya E ile açılan satış paneli. TAMAMEN YEREL: sadece gösterir ve istek atar.
    /// Öndeki müşterinin ürünü ve kilitli fiyatı görünür; "Satışı tamamla" CheckoutCounter üzerinden host'a gider,
    /// tutarı host hesaplar. Panel açık kalır ve sıradaki müşteri gelince kendiliğinden güncellenir.
    /// Esc / Kapat ile kapanır, Enter satışı tamamlar. Açıkken hareket / bakış / etkileşim durur (LocalUIState).
    /// </summary>
    public class CheckoutScreenUI : MonoBehaviour
    {
        public static CheckoutScreenUI Instance { get; private set; }

        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text queueText;
        [SerializeField] private TMP_Text productText;
        [SerializeField] private TMP_Text priceText;
        [SerializeField] private TMP_Text messageText;
        [SerializeField] private Button completeButton;
        [SerializeField] private Button closeButton;

        [SerializeField] private Color infoColor = new Color(0.75f, 0.72f, 0.68f);
        [SerializeField] private Color successColor = new Color(0.55f, 0.95f, 0.55f);

        private CheckoutCounter _counter;
        private PlayerCarry _carry;
        private ulong _pendingCustomerId = ulong.MaxValue; // çift tıklama koruması
        private Customer _shownCustomer;

        public bool IsOpen => panel != null && panel.activeSelf;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogError($"[{nameof(CheckoutScreenUI)}] Sahnede birden fazla kasa paneli var.", this);
                return;
            }
            Instance = this;

            if (panel != null) panel.SetActive(false);
            completeButton.onClick.AddListener(CompleteSale);
            closeButton.onClick.AddListener(() => Close());
        }

        private void OnDestroy()
        {
            if (IsOpen)
            {
                Unsubscribe();
                LocalUIState.PopMenu(restoreCursor: false);
            }
            if (Instance == this) Instance = null;
        }

        // ================= Aç / kapat =================

        public void Open(CheckoutCounter counter)
        {
            if (IsOpen || counter == null || !counter.IsSpawned || PlayerCarry.Local == null) return;

            UIEventSystemGuard.EnsureReady();
            _counter = counter;
            _carry = PlayerCarry.Local;
            _carry.Feedback += HandleFeedback;
            _pendingCustomerId = ulong.MaxValue;
            _shownCustomer = null;
            messageText.text = string.Empty;

            panel.SetActive(true);
            LocalUIState.PushMenu();
            Refresh();
        }

        public void Close(bool restoreCursor = true)
        {
            if (!IsOpen) return;
            Unsubscribe();
            panel.SetActive(false);
            _counter = null;
            LocalUIState.PopMenu(restoreCursor);
        }

        private void Unsubscribe()
        {
            if (_carry != null) _carry.Feedback -= HandleFeedback;
            _carry = null;
        }

        private void HandleFeedback(string message)
        {
            messageText.color = message.StartsWith("Satış tamamlandı") ? successColor : infoColor;
            messageText.text = message;
            _pendingCustomerId = ulong.MaxValue;
        }

        private void Update()
        {
            if (!IsOpen) return;

            // Bağlantı koptu: kapat ama imleci kilitleme.
            if (_counter == null || !_counter.IsSpawned || PlayerCarry.Local == null)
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
                    CompleteSale();
                }
            }

            Refresh();
        }

        // ================= Gösterim =================

        /// <summary>Satış yapılabilecek müşteri (önde, tezgahta, elinde ürün); yoksa null.</summary>
        private Customer ReadyCustomer
        {
            get
            {
                Customer front = _counter != null ? _counter.FrontCustomer : null;
                if (front == null || front.State != CustomerState.AtCounter || front.HeldProduct == null) return null;
                return front;
            }
        }

        private void Refresh()
        {
            Customer customer = ReadyCustomer;
            int waiting = _counter != null ? _counter.QueueCount : 0;
            queueText.text = waiting > 0 ? $"Sırada {waiting} müşteri" : "Sırada müşteri yok";

            if (customer != _shownCustomer)
            {
                _shownCustomer = customer;
                _pendingCustomerId = ulong.MaxValue;
            }

            if (customer == null)
            {
                productText.text = waiting > 0 ? "Müşteri kasaya geliyor..." : "—";
                priceText.text = string.Empty;
                completeButton.interactable = false;
                return;
            }

            LooseProduct item = customer.HeldProduct;
            productText.text = item.DisplayName;
            priceText.text = MoneyFormat.Format(customer.LockedPriceDisplay);
            completeButton.interactable = _pendingCustomerId != customer.NetworkObjectId;
        }

        private void CompleteSale()
        {
            Customer customer = ReadyCustomer;
            if (customer == null || _pendingCustomerId == customer.NetworkObjectId) return;

            _pendingCustomerId = customer.NetworkObjectId;
            messageText.text = string.Empty;
            _counter.RequestCompleteSale(customer);
        }
    }
}
