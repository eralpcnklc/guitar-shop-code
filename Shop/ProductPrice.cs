using System;
using Unity.Netcode;

namespace GuitarShop.Shop
{
    /// <summary>Bir ürünün satış fiyatı (adet başına). Ağda olduğu gibi (memcpy) gönderilir: 8 byte.</summary>
    public struct ProductPrice : INetworkSerializeByMemcpy, IEquatable<ProductPrice>
    {
        public int ProductId;
        public int Price;

        public ProductPrice(int productId, int price)
        {
            ProductId = productId;
            Price = price;
        }

        public bool Equals(ProductPrice other) => ProductId == other.ProductId && Price == other.Price;
        public override bool Equals(object obj) => obj is ProductPrice other && Equals(other);
        public override int GetHashCode() => (ProductId * 397) ^ Price;
    }
}
