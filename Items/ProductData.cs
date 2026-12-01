using UnityEngine;

namespace GuitarShop.Items
{
    /// <summary>
    /// Bir ürünün sabit tanımı. Her build'de aynıdır, ağda senkronlanmaz;
    /// ağda sadece <see cref="NetId"/> gönderilir.
    /// </summary>
    [CreateAssetMenu(menuName = "Guitar Shop/Product Data", fileName = "Product_")]
    public class ProductData : ScriptableObject
    {
        [Tooltip("KALICI KİMLİK. Bir kez belirlendikten sonra ASLA değiştirme! " +
                 "Ağda ve ileride kayıt dosyalarında bu metinden türetilen sayı (NetId) kullanılır; " +
                 "değişirse eski kayıtlar ve farklı sürümlerle eşleşme bozulur. " +
                 "Sadece küçük harf, rakam ve alt çizgi kullan. Örn: guitar_aurora_strata_s1")]
        [SerializeField] private string id;

        [SerializeField] private string displayName;
        [SerializeField] private ProductCategory category;

        [Tooltip("Önerilen satış fiyatı, adet başına (oyun para birimi, tam sayı). " +
                 "Gerçek satış fiyatı ileride fiyat etiketiyle belirlenecek.")]
        [SerializeField, Min(0)] private int basePrice;

        [Tooltip("Toptan alış fiyatı, ADET başına (kutu başına değil). Kutu fiyatı = bu × kutu başına adet. " +
                 "0 ise ürün sipariş ekranında görünmez.")]
        [SerializeField, Min(0)] private int wholesalePrice;

        [Tooltip("Dolu bir ürün kutusunda kaç adet bulunur.")]
        [SerializeField, Min(1)] private int unitsPerBox = 1;

        [Header("Teşhir")]
        [Tooltip("Yuvada gösterilecek görsel. Collider'ları yerelde kapatılır. " +
                 "Pivot: gitarlarda asılma noktası (kafanın üstü), küçük ürünlerde tabanın ortası.")]
        [SerializeField] private GameObject displayPrefab;

        [Tooltip("Bu ürünün konabileceği yuva tipleri (birden fazla seçilebilir).")]
        [SerializeField] private SlotType fitsSlots = SlotType.ShelfSlot;

        [Header("Raf bölmesi")]
        [Tooltip("Raftaki taban ölçüsü: X = genişlik, Y = derinlik (metre). Kapasite bölme ölçüsünden hesaplanır.")]
        [SerializeField] private Vector2 shelfFootprint = new Vector2(0.1f, 0.1f);

        [Tooltip("Bir raf bölmesine en fazla kaç adet konabilir. 0 = sınırsız (sadece ölçüye göre).")]
        [SerializeField, Min(0)] private int maxPerShelfSlot;

        [Header("Yer standı")]
        [Tooltip("Standda: dayanma noktasından pivot'a (asılma noktası) olan mesafe. Gitarda ~gitar boyu.")]
        [SerializeField, Min(0f)] private float standPivotHeight = 1f;

        [Header("Greybox")]
        [SerializeField] private Color boxColor = Color.white;

        [Header("Elde tutuş (serbest ürün) — Play modunda değiştirilince anında görünür")]
        [Tooltip("Birinci şahıs: tutma noktasına (kameranın çocuğu) göre pozisyon ofseti. X sağ, Y yukarı, Z ileri.")]
        [SerializeField] private Vector3 firstPersonHoldOffset;
        [Tooltip("Birinci şahıs: rotasyon (derece). Ürünün ön yüzü +Z; kameraya dönük görünmesi için Y ≈ 180.")]
        [SerializeField] private Vector3 firstPersonHoldRotation;
        [Tooltip("Birinci şahıs: ölçek (sadece yerel ekranda; ekranı kapatmasın diye küçültülebilir).")]
        [SerializeField, Range(0.05f, 2f)] private float firstPersonHoldScale = 1f;
        [Tooltip("Diğer oyuncuların gördüğü: gövdedeki tutma noktasına göre pozisyon ofseti.")]
        [SerializeField] private Vector3 thirdPersonHoldOffset;
        [Tooltip("Diğer oyuncuların gördüğü: rotasyon (derece).")]
        [SerializeField] private Vector3 thirdPersonHoldRotation;

        [Header("NPC tutuşu (müşteri) — Play modunda değiştirilince anında görünür")]
        [Tooltip("Müşteri bu ürünü nasıl tutar. OneHand / ByNeck: sağ el kemiğine bağlanır. " +
                 "TwoHanded: göğüs önündeki noktaya bağlanır ve kollarda 'Carrying' animasyonu oynar.")]
        [SerializeField] private NpcHoldType npcHoldType = NpcHoldType.OneHand;
        [Tooltip("OneHand: sağ el kemiğine göre pozisyon (metre, kemiğin kendi eksenlerinde).")]
        [SerializeField] private Vector3 npcOneHandOffset;
        [Tooltip("OneHand: sağ el kemiğine göre rotasyon (derece).")]
        [SerializeField] private Vector3 npcOneHandRotation;
        [Tooltip("ByNeck: sağ el kemiğine göre pozisyon (metre). Ürünün pivot noktası buraya gelir.")]
        [SerializeField] private Vector3 npcByNeckOffset;
        [Tooltip("ByNeck: sağ el kemiğine göre rotasyon (derece).")]
        [SerializeField] private Vector3 npcByNeckRotation;
        [Tooltip("TwoHanded: göğüs önündeki noktaya (Customer/HoldAnchor) göre pozisyon. X sağ, Y yukarı, Z ileri.")]
        [SerializeField] private Vector3 npcTwoHandedOffset;
        [Tooltip("TwoHanded: göğüs önündeki noktaya göre rotasyon (derece).")]
        [SerializeField] private Vector3 npcTwoHandedRotation;

        [SerializeField] private Vector3 boxScale = Vector3.one;
        public Vector3 BoxScale => boxScale;

        private int _netId;

        public string Id => id;
        public string DisplayName => string.IsNullOrEmpty(displayName) ? id : displayName;
        public ProductCategory Category => category;
        public int BasePrice => basePrice;
        public int UnitsPerBox => unitsPerBox;
        public int WholesalePrice => wholesalePrice;

        /// <summary>Bir dolu kutunun toptan fiyatı (adet fiyatı × kutu başına adet).</summary>
        public long BoxWholesalePrice => (long)wholesalePrice * unitsPerBox;

        /// <summary>Sipariş ekranında listelenir mi?</summary>
        public bool IsOrderable => wholesalePrice > 0 && unitsPerBox > 0;
        public GameObject DisplayPrefab => displayPrefab;
        public SlotType FitsSlots => fitsSlots;
        public Vector2 ShelfFootprint => shelfFootprint;
        public int MaxPerShelfSlot => maxPerShelfSlot;
        public float StandPivotHeight => standPivotHeight;
        public Color BoxColor => boxColor;

        /// <summary>Ağda gönderilen sabit sayı. Metin kimliğinden türetilir; 0 = "ürün yok".</summary>
        public int NetId
        {
            get
            {
                if (_netId == 0) _netId = ComputeNetId(id);
                return _netId;
            }
        }

        public bool Fits(SlotType slotType) => slotType != SlotType.None && (fitsSlots & slotType) == slotType;

        /// <summary>Elde tutuş: tutma noktasına göre yerel poz ve ölçek. Her karede okunur (Inspector değişikliği anında görünür).</summary>
        public void GetHoldPose(bool firstPerson, out Vector3 offset, out Quaternion rotation, out float scale)
        {
            if (firstPerson)
            {
                offset = firstPersonHoldOffset;
                rotation = Quaternion.Euler(firstPersonHoldRotation);
                scale = firstPersonHoldScale;
            }
            else
            {
                offset = thirdPersonHoldOffset;
                rotation = Quaternion.Euler(thirdPersonHoldRotation);
                scale = 1f;
            }
        }

        /// <summary>Tutuş ayarları hiç değiştirilmemiş mi? (Setup menüsü sadece bunlara varsayılan yazar.)</summary>
        public bool HasDefaultHoldSettings =>
            firstPersonHoldOffset == Vector3.zero && firstPersonHoldRotation == Vector3.zero &&
            Mathf.Approximately(firstPersonHoldScale, 1f) &&
            thirdPersonHoldOffset == Vector3.zero && thirdPersonHoldRotation == Vector3.zero;

        /// <summary>
        /// Gitar için makul tutuş: birinci şahısta ekranın sağ altında, sap yukarı-sola, küçük;
        /// diğer oyuncularda gövdenin önünde hafif yatık.
        /// </summary>
        public void ApplyGuitarHoldDefaults()
        {
            firstPersonHoldOffset = new Vector3(0.1f, -0.05f, 0.1f);
            firstPersonHoldRotation = new Vector3(-10f, 160f, -35f);
            firstPersonHoldScale = 0.45f;
            thirdPersonHoldOffset = new Vector3(0.2f, 0.05f, -0.15f);
            thirdPersonHoldRotation = new Vector3(0f, 0f, 25f);
        }

        public NpcHoldType NpcHold => npcHoldType;

        /// <summary>NPC tutuşu: seçili tipe göre bağlantı noktasına yerel ofset. Her karede okunur (canlı ayar).</summary>
        public void GetNpcHoldPose(out NpcHoldType type, out Vector3 offset, out Quaternion rotation)
        {
            type = npcHoldType;
            switch (npcHoldType)
            {
                case NpcHoldType.ByNeck:
                    offset = npcByNeckOffset;
                    rotation = Quaternion.Euler(npcByNeckRotation);
                    break;
                case NpcHoldType.TwoHanded:
                    offset = npcTwoHandedOffset;
                    rotation = Quaternion.Euler(npcTwoHandedRotation);
                    break;
                default:
                    offset = npcOneHandOffset;
                    rotation = Quaternion.Euler(npcOneHandRotation);
                    break;
            }
        }

        /// <summary>NPC tutuş ayarları hiç değiştirilmemiş mi? (Setup menüsü sadece bunlara varsayılan yazar.)</summary>
        public bool HasDefaultNpcHoldSettings =>
            npcHoldType == NpcHoldType.OneHand &&
            npcOneHandOffset == Vector3.zero && npcOneHandRotation == Vector3.zero &&
            npcByNeckOffset == Vector3.zero && npcByNeckRotation == Vector3.zero &&
            npcTwoHandedOffset == Vector3.zero && npcTwoHandedRotation == Vector3.zero;

        /// <summary>
        /// Kategoriye göre başlangıç: gitar sapından (ByNeck), amfi iki kolla (TwoHanded), diğerleri avuçta (OneHand).
        /// Üç tipin ofsetleri de doldurulur; tip sonradan değiştirilirse de makul görünür.
        /// Değerler tahmindir (Mixamo el kemiği: Y ekseni parmaklara doğru); Play modunda ince ayar yapılır.
        /// </summary>
        public void ApplyNpcHoldDefaults()
        {
            switch (category)
            {
                case ProductCategory.Guitar: npcHoldType = NpcHoldType.ByNeck; break;
                case ProductCategory.Amp: npcHoldType = NpcHoldType.TwoHanded; break;
                default: npcHoldType = NpcHoldType.OneHand; break;
            }

            // Avuçta: el kemiğinden parmaklara ~7 cm, avuç tarafına ~3 cm.
            npcOneHandOffset = new Vector3(0f, 0.07f, 0.03f);
            npcOneHandRotation = new Vector3(0f, 0f, 90f);

            // Sapından: pivot (kafanın üstü) elin biraz üstünde, gövde aşağı sarkar.
            npcByNeckOffset = new Vector3(0f, 0.08f, 0.03f);
            npcByNeckRotation = new Vector3(0f, 90f, 180f);

            // İki kolla: göğüs noktasının biraz altı, dik.
            npcTwoHandedOffset = new Vector3(0f, -0.1f, 0f);
            npcTwoHandedRotation = Vector3.zero;
        }

#if UNITY_EDITOR
        [ContextMenu("NPC tutuş varsayılanlarını uygula (kategoriye göre)")]
        private void ApplyNpcHoldDefaultsMenu()
        {
            UnityEditor.Undo.RecordObject(this, "NPC tutuş varsayılanları");
            ApplyNpcHoldDefaults();
            UnityEditor.EditorUtility.SetDirty(this);
        }

        [ContextMenu("Gitar tutuş varsayılanlarını uygula")]
        private void ApplyGuitarHoldDefaultsMenu()
        {
            UnityEditor.Undo.RecordObject(this, "Gitar tutuş varsayılanları");
            ApplyGuitarHoldDefaults();
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif

        /// <summary>FNV-1a 32 bit. Build'ler ve platformlar arasında aynı sonucu verir (string.GetHashCode vermez).</summary>
        public static int ComputeNetId(string textId)
        {
            if (string.IsNullOrEmpty(textId)) return 0;

            unchecked
            {
                uint hash = 2166136261u;
                foreach (char c in textId)
                {
                    hash ^= c;
                    hash *= 16777619u;
                }
                int result = (int)hash;
                return result == 0 ? 1 : result; // 0 "boş" anlamına gelir
            }
        }

        private void OnValidate()
        {
            _netId = 0;
            if (shelfFootprint.x < 0.01f) shelfFootprint.x = 0.01f;
            if (shelfFootprint.y < 0.01f) shelfFootprint.y = 0.01f;
        }
    }
}
