using System;
using GuitarShop.Player;
using Unity.Netcode;
using UnityEngine;

namespace GuitarShop.Items
{
    /// <summary>
    /// İçinde ürün olan taşınabilir kutu. Alma / taşıma / bırakma PickupItem'dan gelir.
    ///
    /// Host'ta tutulan ve senkronlanan: ürün NetId'si (boşsa 0) ve adet (NetworkVariable, sadece host yazar).
    /// /// Kutu ilk dolduğu ürünün şeklini alır (ShapeProductId); boşalsa da sadece o ürünü kabul eder
    /// </summary>
    public class ProductBox : PickupItem
    {
        [SerializeField] private ProductDatabase database;

        [Header("Başlangıç içeriği (host, spawn anında bir kez)")] [SerializeField]
        private ProductData initialProduct;

        [Tooltip("İşaretliyse kutu ürünün 'kutu başına adet' değeri kadar dolu başlar.")] [SerializeField]
        private bool startFull = true;

        [SerializeField, Min(0)] private int initialCount;

        [Header("Elde duruş (yerel görsel)")]
        [Tooltip(
            "Tüm kutuların ortak tutuş ayarı (Data/BoxHoldSettings). Play'de canlı değiştirilebilir. Boşsa ofset yok.")]
        [SerializeField]
        private BoxHoldSettings holdSettings;

        private readonly NetworkVariable<int> _productId = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<ushort> _count = new NetworkVariable<ushort>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<int> _shapeProductId = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private bool _serverInitialized;

        /// <summary>İçerik değişti (yerel görünüm ve ipuçları için). Spawn anında da bir kez tetiklenir.</summary>
        public event Action ContentsChanged;

        public ProductDatabase Database => database;
        public int ProductId => _count.Value > 0 ? _productId.Value : 0;
        public int Count => _productId.Value != 0 ? _count.Value : 0;
        public bool IsEmpty => Count == 0;

        public int ShapeProductId => _shapeProductId.Value;

        /// <summary>Kutudaki ürün; boşsa veya database'de yoksa null.</summary>
        public ProductData Product => database != null ? database.Get(ProductId) : null;

        // Her karede asset'ten okunur: Play modunda değişiklik anında görünür ve kalıcıdır.
        protected override void GetHoldPose(bool firstPerson, out Vector3 offset, out Quaternion rotation,
            out float scale)
        {
            if (holdSettings != null && firstPerson)
            {
                holdSettings.GetFirstPersonPose(out offset, out rotation, out scale);
                return;
            }

            base.GetHoldPose(firstPerson, out offset, out rotation, out scale);
        }

        public override void GetNpcHoldPose(out NpcHoldType type, out Vector3 offset, out Quaternion rotation)
        {
            type = NpcHoldType.TwoHanded;
            if (holdSettings != null) holdSettings.GetCharacterPose(out offset, out rotation);
            else base.GetNpcHoldPose(out type, out offset, out rotation);
        }

        public override string DisplayName
        {
            get
            {
                ProductData product = Product;
                return product != null ? $"{product.DisplayName} kutusu ({Count})" : "Boş kutu";
            }
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            _productId.OnValueChanged += HandleProductIdChanged;
            _count.OnValueChanged += HandleCountChanged;
            _shapeProductId.OnValueChanged += HandleProductShapeChanged;
            if (database == null)
            {
                Debug.LogError($"[{nameof(ProductBox)}] '{name}' için ProductDatabase atanmamış.", this);
            }

            if (IsServer && !_serverInitialized)
            {
                _serverInitialized = true;
                if (initialProduct != null)
                {
                    int count = startFull
                        ? initialProduct.UnitsPerBox
                        : Mathf.Min(initialCount, initialProduct.UnitsPerBox);
                    ServerSetContents(initialProduct.NetId, count);
                }
            }

            ContentsChanged?.Invoke();
        }

        public override void OnNetworkDespawn()
        {
            _productId.OnValueChanged -= HandleProductIdChanged;
            _count.OnValueChanged -= HandleCountChanged;
            _shapeProductId.OnValueChanged -= HandleProductShapeChanged;
            base.OnNetworkDespawn();
        }

        /// <summary>Sadece host. Adet 0 ise kutu tamamen boşalır (ürün kimliği de 0).</summary>
        public void ServerSetContents(int productId, int count)
        {
            if (!IsServer) return;

            if (count <= 0 || productId == 0)
            {
                productId = 0;
                count = 0;
            }
            if(_shapeProductId.Value == 0 && productId != 0) _shapeProductId.Value = productId;
            _productId.Value = productId;
            _count.Value = (ushort)Mathf.Clamp(count, 0, ushort.MaxValue);
            
        }

        private void HandleProductIdChanged(int previous, int current) => OnContentsChanged();
        private void HandleCountChanged(ushort previous, ushort current) => OnContentsChanged();
        
        private void HandleProductShapeChanged(int previous, int current) => OnContentsChanged();

        private void OnContentsChanged()
        {
            // Bu kutuyu yerel oyuncu tutuyorsa: host isteğimize cevap verdi, yeni istek atılabilir.
            var local = PlayerCarry.Local;
            if (local != null && IsHeld && Holder == local)
            {
                local.ClearPending();
            }

            ContentsChanged?.Invoke();
        }
    }
}