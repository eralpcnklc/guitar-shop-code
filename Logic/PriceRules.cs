using System;

namespace GuitarShop.Logic
{
    public static class PriceRules
    {
        public static bool WillBuy(int price,int basePrice, float tolerance)
        {
            return price <= basePrice * (1f + tolerance);
        }
    }
}
