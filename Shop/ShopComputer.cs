using GuitarShop.Interaction;
using GuitarShop.UI;
using UnityEngine;

namespace GuitarShop.Shop
{
    /// <summary>
    /// Dükkandaki bilgisayar (monitöre takılır). E ile yerel sipariş ekranını açar.
    /// Ağ bileşeni yok: ekran ve sepet her oyuncunun kendi bilgisayarında yereldir,
    /// birden fazla oyuncu aynı anda kullanabilir. Siparişin kendisi OrderService üzerinden host'a gider.
    /// Raycast'in vurması için bu objede veya çocuklarında bir Collider olmalı.
    /// </summary>
    public class ShopComputer : MonoBehaviour, IInteractable
    {
        [SerializeField] private string promptText = "E ile bilgisayarı kullan";

        public InteractionOption GetOption(PlayerInteractor interactor, InteractionKind kind)
        {
            if (kind != InteractionKind.Primary) return InteractionOption.None;

            if (OrderScreenUI.Instance == null || OrderService.Instance == null || !OrderService.Instance.IsSpawned)
            {
                return InteractionOption.Blocked("Bilgisayar çalışmıyor");
            }
            return InteractionOption.Available(promptText);
        }

        public void Interact(PlayerInteractor interactor, InteractionKind kind)
        {
            if (kind != InteractionKind.Primary || OrderScreenUI.Instance == null) return;
            OrderScreenUI.Instance.Open();
        }
    }
}
