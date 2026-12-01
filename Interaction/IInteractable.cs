namespace GuitarShop.Interaction
{
    /// <summary>Hangi tuşla etkileşim: Primary = E, Secondary = R.</summary>
    public enum InteractionKind
    {
        Primary,
        Secondary,
    }

    /// <summary>
    /// Bakılan nesnenin bir tuş için sunduğu seçenek.
    /// None: bu tuş için bir şey yok (E boşta kalırsa elde nesne varsa bırakır).
    /// Blocked: metin gösterilir ama yapılamaz (ör. "Raf dolu"); E bu durumda bırakma yapmaz.
    /// </summary>
    public readonly struct InteractionOption
    {
        public readonly string Text;
        public readonly bool Enabled;

        private InteractionOption(string text, bool enabled)
        {
            Text = text;
            Enabled = enabled;
        }

        public bool IsNone => string.IsNullOrEmpty(Text);

        public static InteractionOption None => default;
        public static InteractionOption Available(string text) => new InteractionOption(text, true);
        public static InteractionOption Blocked(string text) => new InteractionOption(text, false);
    }

    /// <summary>
    /// Ekran ortasından raycast ile etkileşilebilen her nesnenin uyguladığı ortak arayüz.
    /// Bu metotlar SADECE yerel oyuncuda çağrılır; oyun durumunu değiştirmek gerekiyorsa
    /// uygulayan sınıf host'a RPC ile istek göndermelidir. Kesin karar her zaman host'tadır.
    /// </summary>
    public interface IInteractable
    {
        /// <summary>Bu tuş için ekranda gösterilecek seçenek (yerel tahmin).</summary>
        InteractionOption GetOption(PlayerInteractor interactor, InteractionKind kind);

        /// <summary>Tuşa basıldığında, seçenek Enabled ise çağrılır.</summary>
        void Interact(PlayerInteractor interactor, InteractionKind kind);
    }
}
