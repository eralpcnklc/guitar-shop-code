using GuitarShop.Items;
using UnityEngine;

namespace GuitarShop.Shop
{
    /// <summary>
    /// Yuva kapasitesi ve ürünlerin yuvadaki yerel pozisyonları. Yan etkisi yok;
    /// aynı veriden her bilgisayarda aynı sonucu verir, bu yüzden senkronlanmaz.
    ///
    /// Yerleşim noktası (anchor) eksenleri: +Y yukarı, +Z dışarı (müşteriye bakan yön), +X sağ.
    /// - WallHanger: anchor = askının ucu. Ürün pivot'u (asılma noktası) doğrudan buraya oturur.
    /// - FloorStand: anchor = ürünün alt ucunun dayandığı nokta. Pivot, anchor'un +Y ekseninde
    ///   StandPivotHeight kadar yukarıdadır (anchor eğikse ürün de eğik durur).
    /// - ShelfSlot: anchor = bölme tabanının ortası. Ürünler önden arkaya, soldan sağa ızgara halinde dizilir.
    /// </summary>
    public static class SlotLayout
    {
        public static int GetCapacity(SlotType slotType, Vector2 shelfSize, ProductData product)
        {
            if (product == null || !product.Fits(slotType)) return 0;

            switch (slotType)
            {
                case SlotType.WallHanger:
                case SlotType.FloorStand:
                    return 1;

                case SlotType.ShelfSlot:
                    GetGrid(shelfSize, product, out int columns, out int rows);
                    int capacity = columns * rows;
                    if (product.MaxPerShelfSlot > 0) capacity = Mathf.Min(capacity, product.MaxPerShelfSlot);
                    return capacity;

                default:
                    return 0;
            }
        }

        /// <summary>index'inci ürünün anchor'a göre yerel pozisyonu ve rotasyonu.</summary>
        public static Pose GetLocalPose(SlotType slotType, Vector2 shelfSize, ProductData product, int index)
        {
            switch (slotType)
            {
                case SlotType.FloorStand:
                    return new Pose(Vector3.up * product.StandPivotHeight, Quaternion.identity);

                case SlotType.ShelfSlot:
                {
                    GetGrid(shelfSize, product, out int columns, out _);
                    columns = Mathf.Max(1, columns);
                    Vector2 footprint = product.ShelfFootprint;

                    int column = index % columns;
                    int row = index / columns;

                    float usedWidth = columns * footprint.x;
                    float x = -usedWidth * 0.5f + footprint.x * (column + 0.5f);
                    float z = shelfSize.y * 0.5f - footprint.y * (row + 0.5f);
                    return new Pose(new Vector3(x, 0f, z), Quaternion.identity);
                }

                default: // WallHanger
                    return new Pose(Vector3.zero, Quaternion.identity);
            }
        }

        private static void GetGrid(Vector2 shelfSize, ProductData product, out int columns, out int rows)
        {
            Vector2 footprint = product.ShelfFootprint;
            // Küçük kayan nokta hatası 0.6 / 0.15 = 3.9999 gibi sonuç vermesin.
            columns = Mathf.Max(0, Mathf.FloorToInt(shelfSize.x / footprint.x + 0.0001f));
            rows = Mathf.Max(0, Mathf.FloorToInt(shelfSize.y / footprint.y + 0.0001f));
        }
    }
}
