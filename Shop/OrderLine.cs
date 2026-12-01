using Unity.Netcode;

namespace GuitarShop.Shop
{
    /// <summary>Sipariş satırı: hangi üründen kaç KUTU. Ağda client'tan host'a gider; fiyat içermez.</summary>
    public struct OrderLine : INetworkSerializeByMemcpy
    {
        public int ProductNetId;
        public int BoxCount;

        public OrderLine(int productNetId, int boxCount)
        {
            ProductNetId = productNetId;
            BoxCount = boxCount;
        }
    }
}
