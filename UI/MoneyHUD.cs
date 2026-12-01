using GuitarShop.Core;
using GuitarShop.Shop;
using TMPro;
using UnityEngine;

namespace GuitarShop.UI
{
    /// <summary>Ekran köşesinde dükkanın parası. Herkes görür; değer ShopEconomy'nin NetworkVariable'ından okunur.</summary>
    public class MoneyHUD : MonoBehaviour
    {
        [SerializeField] private TMP_Text moneyText;
        [Tooltip("Bağlı değilken gizlenecek kök (boşsa sadece yazı temizlenir).")]
        [SerializeField] private GameObject visualRoot;

        private int _shown = int.MinValue;
        private bool _visible = true;

        private void Update()
        {
            ShopEconomy economy = ShopEconomy.Instance;
            bool active = economy != null && economy.IsSpawned;

            if (active != _visible)
            {
                _visible = active;
                if (visualRoot != null) visualRoot.SetActive(active);
                if (!active) moneyText.text = string.Empty;
                _shown = int.MinValue;
            }
            if (!active) return;

            // Basit ve geç katılmaya dayanıklı: değeri her karede kontrol et, sadece değişince yaz.
            int money = economy.Money;
            if (money == _shown) return;
            _shown = money;
            moneyText.text = MoneyFormat.Format(money);
        }
    }
}
