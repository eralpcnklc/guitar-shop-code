using GuitarShop.Interaction;
using GuitarShop.Items;
using GuitarShop.Player;
using UnityEngine;

namespace GuitarShop.Shop
{
    /// <summary>
    /// Mobilyadaki tek bir yuva (askı, stand ya da raf bölmesi). Ağ bileşeni değildir:
    /// içeriği üst nesnedeki DisplayFurniture tutar, istekleri de o gönderir.
    /// Seçilebilmesi için bu objede (veya çocuğunda) bir trigger collider olmalıdır.
    /// </summary>
    public class DisplaySlot : MonoBehaviour, IInteractable
    {
        [SerializeField] private SlotType slotType = SlotType.ShelfSlot;

        [Tooltip("Ürünlerin yerleşim noktası. Boşsa bu obje. Eksenler: +Y yukarı, +Z dışarı (müşteriye doğru).")]
        [SerializeField] private Transform anchor;

        [Tooltip("Sadece raf bölmesi: X = genişlik, Y = derinlik (metre).")]
        [SerializeField] private Vector2 shelfSize = new Vector2(0.6f, 0.35f);

        [Tooltip("Seçim alanı ve mesafe kontrolü için. Boşsa bu objedeki collider kullanılır.")]
        [SerializeField] private Collider selectionCollider;

        private DisplayFurniture _furniture;

        public SlotType SlotType => slotType;
        public Transform Anchor => anchor != null ? anchor : transform;
        public Vector2 ShelfSize => shelfSize;

        public DisplayFurniture Furniture
        {
            get
            {
                if (_furniture == null) _furniture = GetComponentInParent<DisplayFurniture>();
                return _furniture;
            }
        }

        public int Index => Furniture != null ? Furniture.GetSlotIndex(this) : -1;

        public SlotContent Content => Furniture != null ? Furniture.GetContent(Index) : default;

        private void Awake()
        {
            if (selectionCollider == null) selectionCollider = GetComponent<Collider>();
            if (Furniture == null)
            {
                Debug.LogError($"[{nameof(DisplaySlot)}] '{name}' bir DisplayFurniture'ın altında değil.", this);
            }
        }

        public int GetCapacity(ProductData product) => SlotLayout.GetCapacity(slotType, shelfSize, product);

        public Vector3 GetClosestPoint(Vector3 point) =>
            selectionCollider != null ? selectionCollider.ClosestPoint(point) : Anchor.position;

        // ---------- IInteractable (yerel oyuncu) ----------
        // Elde ürün kutusu  : E = kutudan yerleştir, R = kutuya geri al (eski davranış).
        // Elde serbest ürün : E = yuvaya koy.
        // Eller boş         : E = yuvadan tek ürün al.
        // Elde başka nesne  : seçenek yok (E nesneyi bırakır).

        public InteractionOption GetOption(PlayerInteractor interactor, InteractionKind kind)
        {
            DisplayFurniture furniture = Furniture;
            if (furniture == null || !furniture.IsSpawned) return InteractionOption.None;

            // Bu yuva mobilyanın listesinde yoksa (kurulum hatası) seçenek sunma; hata da fırlatma.
            if (Index < 0) return InteractionOption.None;

            PickupItem held = interactor.Carry.HeldItem;

            if (held is ProductBox box)
            {
                return kind == InteractionKind.Primary ? GetPlaceOption(furniture, box) : GetTakeOption(furniture, box);
            }

            if (kind != InteractionKind.Primary) return InteractionOption.None;

            if (held is LooseProduct loose) return GetPlaceLooseOption(furniture, loose);
            if (held == null) return GetTakeLooseOption(furniture);
            return InteractionOption.None;
        }

        private InteractionOption GetPlaceOption(DisplayFurniture furniture, ProductBox box)
        {
            PlaceResult result = furniture.EvaluatePlace(Index, box);
            if (result == PlaceResult.Ok)
            {
                return InteractionOption.Available($"E ile yerleştir: {box.Product.DisplayName} ({box.Count} kaldı)");
            }

            // Yapılamıyorsa sebebi göster. Blocked olduğu için E bu durumda kutuyu rafın içine bırakmaz.
            return InteractionOption.Blocked(PlacementRules.GetMessage(result, slotType));
        }
        private InteractionOption GetTakeOption(DisplayFurniture furniture, ProductBox box)
        {
            SlotContent content = Content;
            if (content.IsEmpty) return InteractionOption.None;

            TakeResult result = furniture.EvaluateTake(Index, box);
            if (result == TakeResult.Ok)
            {
                ProductData product = furniture.GetProduct(content.ProductId);
                return InteractionOption.Available($"R ile geri al: {product.DisplayName} ({content.Count})");
            }
            return InteractionOption.Blocked(PlacementRules.GetMessage(result));
        }

        private InteractionOption GetPlaceLooseOption(DisplayFurniture furniture, LooseProduct loose)
        {
            PlaceResult result = furniture.EvaluatePlaceLoose(Index, loose);
            if (result == PlaceResult.Ok) return InteractionOption.Available($"E ile yerleştir: {loose.DisplayName}");
            return InteractionOption.Blocked(PlacementRules.GetMessage(result, slotType));
        }

        private InteractionOption GetTakeLooseOption(DisplayFurniture furniture)
        {
            SlotContent content = Content;
            if (content.IsEmpty) return InteractionOption.None;

            TakeResult result = furniture.EvaluateTakeLoose(Index, handsFull: false);
            if (result != TakeResult.Ok) return InteractionOption.Blocked(PlacementRules.GetMessage(result));

            ProductData product = furniture.GetProduct(content.ProductId);
            return InteractionOption.Available($"E ile al: {product.DisplayName} ({content.Count})");
        }

        public void Interact(PlayerInteractor interactor, InteractionKind kind)
        {
            DisplayFurniture furniture = Furniture;
            PlayerCarry carry = interactor.Carry;
            if (furniture == null || !furniture.IsSpawned || carry.IsRequestPending) return;

            int index = Index;
            if (index < 0) return;

            PickupItem held = carry.HeldItem;

            if (held is ProductBox)
            {
                carry.MarkRequestPending();
                if (kind == InteractionKind.Primary) furniture.RequestPlace(index);
                else furniture.RequestTake(index);
                return;
            }

            if (kind != InteractionKind.Primary) return;

            if (held is LooseProduct)
            {
                carry.MarkRequestPending();
                furniture.RequestPlaceLoose(index);
            }
            else if (held == null)
            {
                carry.MarkRequestPending();
                furniture.RequestTakeLoose(index);
            }
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            Transform a = Anchor;
            Gizmos.matrix = a.localToWorldMatrix;
            Gizmos.color = slotType == SlotType.ShelfSlot ? new Color(0.3f, 0.8f, 1f) : new Color(1f, 0.7f, 0.2f);

            if (slotType == SlotType.ShelfSlot)
            {
                Gizmos.DrawWireCube(new Vector3(0f, 0.005f, 0f), new Vector3(shelfSize.x, 0.01f, shelfSize.y));
            }
            else
            {
                Gizmos.DrawWireSphere(Vector3.zero, 0.03f);
            }
            Gizmos.DrawLine(Vector3.zero, Vector3.forward * 0.15f); // dışarı yönü
        }
#endif
    }
}
