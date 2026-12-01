using UnityEngine;
using Unity.Netcode;
using System;


namespace GuitarShop.Shop
{
    /// <summary>
    /// Mağaza kaydı. Ağda olduğu gibi (memcpy) gönderilir: 8 byte.
    /// </summary>
    public struct SaleRecord : INetworkSerializeByMemcpy, IEquatable<SaleRecord>
    {
        public int productId;
        public int price;

        public SaleRecord(int productId, int price)
        {
            this.productId = productId;
            this.price = price;
        }

        public bool Equals(SaleRecord other) => productId == other.productId && price == other.price;
        public override bool Equals(object obj) => obj is SaleRecord other && Equals(other);

        public override int GetHashCode() => (productId * 397) ^ price;
 

    }
}
