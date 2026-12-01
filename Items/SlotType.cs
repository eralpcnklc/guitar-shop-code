using System;

namespace GuitarShop.Items
{
    /// <summary>
    /// Yuva tipleri. Flags: bir ürün birden fazla tipe uyabilir (ör. gitar: WallHanger | FloorStand).
    /// Bir yuvanın kendisi ise her zaman tek bir tiptir.
    /// </summary>
    [Flags]
    public enum SlotType
    {
        None = 0,
        WallHanger = 1 << 0,
        FloorStand = 1 << 1,
        ShelfSlot = 1 << 2,
    }
}
