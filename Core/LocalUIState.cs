using System;
using UnityEngine;

namespace GuitarShop.Core
{
    /// <summary>
    /// SADECE YEREL: bu bilgisayarda bir menü (ör. sipariş ekranı) açık mı?
    /// Menü açıkken imleç serbesttir; hareket, bakış ve etkileşim durur. Ağda senkronlanmaz.
    /// </summary>
    public static class LocalUIState
    {
        private static int s_openMenus;
        private static int s_lastChangeFrame = -1;

        public static bool IsMenuOpen => s_openMenus > 0;

        /// <summary>
        /// Esc bu karede bir menü tarafından kullanıldı mı (açık menü veya bu karede kapanan menü)?
        /// FirstPersonController, menüyü kapatan Esc'i ayrıca imleç açma/kapama için kullanmasın diye.
        /// </summary>
        public static bool IsEscapeConsumed => IsMenuOpen || Time.frameCount == s_lastChangeFrame;

        public static event Action Changed;

        public static void PushMenu()
        {
            s_openMenus++;
            s_lastChangeFrame = Time.frameCount;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Changed?.Invoke();
        }

        /// <param name="restoreCursor">false: imleci kilitleme (ör. bağlantı koptuğu için kapanıyorsa).</param>
        public static void PopMenu(bool restoreCursor = true)
        {
            if (s_openMenus == 0) return;
            s_openMenus--;
            s_lastChangeFrame = Time.frameCount;

            if (s_openMenus == 0 && restoreCursor)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            Changed?.Invoke();
        }

        // Domain reload kapalıyken Play Mode'lar arasında eski durum kalmasın.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_openMenus = 0;
            s_lastChangeFrame = -1;
            Changed = null;
        }
    }
}
