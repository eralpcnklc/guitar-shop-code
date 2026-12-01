using System.Globalization;

namespace GuitarShop.Core
{
    /// <summary>Para gösterimi tek yerde: "12.500 TL".</summary>
    public static class MoneyFormat
    {
        public const string Suffix = " TL";

        // Kültür verisine güvenme (IL2CPP build'lerde tr-TR olmayabilir): binlik ayırıcıyı elle koy.
        public static string Format(long amount) =>
            amount.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', '.') + Suffix;
    }
}
