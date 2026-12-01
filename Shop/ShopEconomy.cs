using System;
using Unity.Netcode;
using UnityEngine;

namespace GuitarShop.Shop
{
    /// <summary>
    /// Dükkanın parası.
    /// Host'ta tutulan: para (sadece host yazar). Senkronlanan: aynı değer, NetworkVariable ile
    /// (geç katılan oyuncu da spawn anında güncel değeri alır).
    /// Para hiçbir zaman eksiye düşmez: harcama yalnızca para yetiyorsa yapılır.
    /// Sahnedeki "ShopSystems" NetworkObject'inde durur.
    /// </summary>
    public class ShopEconomy : NetworkBehaviour
    {
        public static ShopEconomy Instance { get; private set; }

        [Tooltip("Host oyunu açtığında dükkanın parası.")]
        [SerializeField, Min(0)] private int startingMoney = 5000;

        private readonly NetworkVariable<int> _money = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public int Money => _money.Value;

        /// <summary>Para değişti (herkeste). Spawn anında da bir kez tetiklenir.</summary>
        public event Action<int> MoneyChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogError($"[{nameof(ShopEconomy)}] Sahnede birden fazla ShopEconomy var.", this);
                return;
            }
            Instance = this;
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            // İleride kayıt sistemi gelince başlangıç parası yerine kayıttaki değer yazılacak.
            if (IsServer) _money.Value = startingMoney;

            _money.OnValueChanged += HandleMoneyChanged;
            MoneyChanged?.Invoke(_money.Value);
        }

        public override void OnNetworkDespawn()
        {
            _money.OnValueChanged -= HandleMoneyChanged;
        }

        private void HandleMoneyChanged(int previous, int current) => MoneyChanged?.Invoke(current);

        /// <summary>Sadece host. Para yetiyorsa düşer ve true döner; yetmiyorsa hiçbir şey değişmez.</summary>
        public bool ServerTrySpend(long amount)
        {
            if (!IsServer || amount < 0 || amount > _money.Value) return false;
            _money.Value -= (int)amount;
            return true;
        }

        /// <summary>Sadece host. (Müşteri satışları için.) Taşmaz, en fazla int.MaxValue.</summary>
        public void ServerAdd(long amount)
        {
            if (!IsServer || amount <= 0) return;
            _money.Value = (int)Math.Min((long)_money.Value + amount, int.MaxValue);
        }
    }
}
