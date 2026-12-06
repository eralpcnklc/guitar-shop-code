using GuitarShop.Items;

namespace GuitarShop.Shop
{
    public enum PlaceResult
    {
        Ok,
        BoxEmpty,
        UnknownProduct,
        WrongSlotType,
        SlotHasOtherProduct,
        SlotFull,
        ProductDamaged,
    }

    public enum TakeResult
    {
        Ok,
        SlotEmpty,
        UnknownProduct,
        BoxHasOtherProduct,
        BoxFull,
        HandsFull,
        NotSameType
    }

    /// <summary>
    /// Yerleştirme / geri alma kuralları. Host'taki kesin kararda ve client'taki ipucu metninde
    /// AYNI kod kullanılır; böylece ipucu ile host'un kararı birbirini tutar.
    /// </summary>
    public static class PlacementRules
    {
        /// <param name="boxProduct">Kutudaki ürün (database'den çözülmüş). Kutu boşsa null.</param>
        /// <param name="slotProduct">Yuvadaki ürün (database'den çözülmüş). Yuva boşsa null.</param>
        public static PlaceResult EvaluatePlace(SlotType slotType, int capacityForBoxProduct, SlotContent slot,
                                                int boxProductId, int boxCount, ProductData boxProduct)
        {
            if (boxCount <= 0 || boxProductId == 0) return PlaceResult.BoxEmpty;
            if (boxProduct == null) return PlaceResult.UnknownProduct;
            if (!boxProduct.Fits(slotType) || capacityForBoxProduct <= 0) return PlaceResult.WrongSlotType;
            if (!slot.IsEmpty && slot.ProductId != boxProductId) return PlaceResult.SlotHasOtherProduct;
            if (slot.Count >= capacityForBoxProduct) return PlaceResult.SlotFull;
            return PlaceResult.Ok;
        }

        /// <summary>
        /// Elde tek (serbest) ürünü yuvaya koyma. Hasarlıysa konamaz; aksi halde kutu ile AYNI kural (adet = 1).
        /// </summary>
        public static PlaceResult EvaluatePlaceLoose(SlotType slotType, int capacityForProduct, SlotContent slot,
                                                     int productId, ProductData product, bool damaged)
        {
            if (damaged) return PlaceResult.ProductDamaged;
            return EvaluatePlace(slotType, capacityForProduct, slot, productId, 1, product);
        }

        /// <summary>Yuvadan tek ürünü ele alma (eller boş olmalı).</summary>
        public static TakeResult EvaluateTakeLoose(SlotContent slot, ProductData slotProduct, bool handsFull)
        {
            if (slot.IsEmpty) return TakeResult.SlotEmpty;
            if (slotProduct == null) return TakeResult.UnknownProduct;
            if (handsFull) return TakeResult.HandsFull;
            return TakeResult.Ok;
        }

        public static TakeResult EvaluateTake(SlotContent slot, ProductData slotProduct, int boxProductId, int boxCount,int shapeProductId)
        {
            if (slot.IsEmpty) return TakeResult.SlotEmpty;
            if (slotProduct == null) return TakeResult.UnknownProduct;
            if(shapeProductId != 0 && slot.ProductId != shapeProductId ) return TakeResult.NotSameType;
            if (boxCount > 0 && boxProductId != slot.ProductId) return TakeResult.BoxHasOtherProduct;
            if (boxCount >= slotProduct.UnitsPerBox) return TakeResult.BoxFull;
            
            
            return TakeResult.Ok;
        }

        public static string GetMessage(PlaceResult result, SlotType slotType)
        {
            switch (result)
            {
                case PlaceResult.BoxEmpty: return "Kutu boş";
                case PlaceResult.UnknownProduct: return "Bilinmeyen ürün";
                case PlaceResult.WrongSlotType: return "Bu ürün buraya uymaz";
                case PlaceResult.SlotHasOtherProduct: return "Burada başka bir ürün var";
                case PlaceResult.SlotFull: return GetFullMessage(slotType);
                case PlaceResult.ProductDamaged: return "Bu ürün hasarlı";
                default: return null;
            }
        }

        public static string GetMessage(TakeResult result)
        {
            switch (result)
            {
                case TakeResult.SlotEmpty: return "Burada ürün yok";
                case TakeResult.UnknownProduct: return "Bilinmeyen ürün";
                case TakeResult.BoxHasOtherProduct: return "Kutuda başka bir ürün var";
                case TakeResult.BoxFull: return "Kutu dolu";
                case TakeResult.HandsFull: return "Elin dolu";
                case TakeResult.NotSameType: return "Bu kutu bu ürüne uygun değil";
                default: return null;
            }
        }

        private static string GetFullMessage(SlotType slotType)
        {
            switch (slotType)
            {
                case SlotType.WallHanger: return "Askı dolu";
                case SlotType.FloorStand: return "Stand dolu";
                default: return "Raf dolu";
            }
        }
    }
}
