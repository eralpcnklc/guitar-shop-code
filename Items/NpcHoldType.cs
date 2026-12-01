namespace GuitarShop.Items
{
    /// <summary>
    /// Bir NPC'nin (müşteri, ileride hırsız) ürünü elinde nasıl tuttuğu. Sadece yerel görsel;
    /// ağda yine sadece "kim neyi tutuyor" gider.
    /// </summary>
    public enum NpcHoldType
    {
        /// <summary>Küçük ürün, sağ avuçta (tel, pena).</summary>
        OneHand = 0,

        /// <summary>Gitar gibi, sapından sağ elle; kol aşağıda.</summary>
        ByNeck = 1,

        /// <summary>İki kolla göğüs önünde; kollarda "Carrying" animasyonu oynar.</summary>
        TwoHanded = 2,
    }
}
