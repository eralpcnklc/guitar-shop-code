namespace GuitarShop.Items
{
    /// <summary>Serbest ürünün durumu. Ağda byte olarak gönderilir; sıra değiştirilmemeli.</summary>
    public enum ProductCondition : byte
    {
        Intact = 0,
        Damaged = 1,
    }
}
