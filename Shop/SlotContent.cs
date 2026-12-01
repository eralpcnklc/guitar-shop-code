using System;
using Unity.Netcode;

namespace GuitarShop.Shop
{
    /// <summary>Bir yuvanın içeriği. Ağda olduğu gibi (memcpy) gönderilir: 6 byte.</summary>
    public struct SlotContent : INetworkSerializeByMemcpy, IEquatable<SlotContent>
    {
        public int ProductId;
        public ushort Count;

        public SlotContent(int productId, int count)
        {
            if (count <= 0)
            {
                productId = 0;
                count = 0;
            }
            ProductId = productId;
            Count = (ushort)count;
        }

        public bool IsEmpty => Count == 0 || ProductId == 0;

        public bool Equals(SlotContent other) => ProductId == other.ProductId && Count == other.Count;
        public override bool Equals(object obj) => obj is SlotContent other && Equals(other);
        public override int GetHashCode() => (ProductId * 397) ^ Count;
    }
}
