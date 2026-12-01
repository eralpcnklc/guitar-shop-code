using GuitarShop.Customers;
using GuitarShop.Interaction;
using GuitarShop.UI;
using UnityEngine;

namespace GuitarShop.Shop
{
    /// <summary>
    /// Tezgahın üstündeki kasa. E ile yerel satış panelini açar. Ağ bileşeni yok:
    /// sıra ve satış CheckoutCounter üzerinden host'ta. Tezgahın (CheckoutCounter) çocuğu olmalı;
    /// raycast'in vurması için bu objede bir collider (trigger olabilir) olmalı.
    /// </summary>
    public class CashRegister : MonoBehaviour, IInteractable
    {
        private CheckoutCounter _counter;

        private void Awake()
        {
            _counter = GetComponentInParent<CheckoutCounter>();
            if (_counter == null) Debug.LogError($"[{nameof(CashRegister)}] '{name}' bir CheckoutCounter'ın altında değil.", this);
        }

        public InteractionOption GetOption(PlayerInteractor interactor, InteractionKind kind)
        {
            if (kind != InteractionKind.Primary) return InteractionOption.None;

            if (_counter == null || !_counter.IsSpawned || CheckoutScreenUI.Instance == null)
            {
                return InteractionOption.Blocked("Kasa çalışmıyor");
            }

            Customer front = _counter.FrontCustomer;
            if (front == null || front.State != CustomerState.AtCounter)
            {
                return InteractionOption.Blocked(_counter.QueueCount > 0 ? "Müşteri kasaya geliyor..." : "Sırada müşteri yok");
            }
            return InteractionOption.Available("E ile kasayı kullan");
        }

        public void Interact(PlayerInteractor interactor, InteractionKind kind)
        {
            if (kind != InteractionKind.Primary || _counter == null || CheckoutScreenUI.Instance == null) return;
            CheckoutScreenUI.Instance.Open(_counter);
        }
    }
}
