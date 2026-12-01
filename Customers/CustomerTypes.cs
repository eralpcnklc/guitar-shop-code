namespace GuitarShop.Customers
{
    /// <summary>Müşterinin ne yaptığı. Host yazar, herkese senkronlanır (kasa paneli ve ileride animasyon okur).</summary>
    public enum CustomerState : byte
    {
        Entering,
        GoingToSlot,
        Inspecting,
        Browsing,        // ürün bulamadı, biraz geziniyor
        GoingToCheckout, // ürünü aldı, sıraya giriyor
        WaitingForQueue, // sıra dolu, sıranın arkasında bekliyor
        InQueue,
        AtCounter,       // sıranın önünde ve tezgahta: satış yapılabilir
        Leaving,
    }

    /// <summary>Baş üstü mesajlar. Ağda sadece bu sayı gider, metin her bilgisayarda yerelde seçilir.</summary>
    public enum CustomerMessage : byte
    {
        None,
        TooExpensive,
        WaitedTooLong,
        Thanks,
        NothingFound,
    }

    public static class CustomerMessages
    {
        public static string GetText(CustomerMessage message)
        {
            switch (message)
            {
                case CustomerMessage.TooExpensive: return "Çok pahalı!";
                case CustomerMessage.WaitedTooLong: return "Çok bekledim...";
                case CustomerMessage.Thanks: return "Teşekkürler!";
                case CustomerMessage.NothingFound: return "Aradığımı bulamadım";
                default: return string.Empty;
            }
        }
    }

    /// <summary>Host: CustomerDirector'ın her yeni müşteriye verdiği ayarlar (senkronlanmaz).</summary>
    public struct CustomerConfig
    {
        public float WalkSpeed;
        public float PatienceSeconds;
        /// <summary>0.2 = önerilen fiyatın %20 fazlasına kadar alır.</summary>
        public float PriceTolerance;
        public float InspectSeconds;
        public int MaxProductLooks;
        public float BrowseSeconds;
    }
}
