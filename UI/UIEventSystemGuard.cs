using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace GuitarShop.UI
{
    /// <summary>
    /// SADECE YEREL. Bir menü açılmadan önce uGUI'nin fare / klavye girdisi alabildiğinden emin olur:
    /// sahnede EventSystem yoksa oluşturur; InputSystemUIInputModule'ün eylemleri boşsa varsayılanları atar.
    /// (Proje sadece yeni Input System kullanıyor; eski StandaloneInputModule çalışmaz.)
    /// </summary>
    public static class UIEventSystemGuard
    {
        public static void EnsureReady()
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null) eventSystem = Object.FindFirstObjectByType<EventSystem>();

            if (eventSystem == null)
            {
                Debug.LogWarning("[UI] Sahnede EventSystem yok; geçici olarak oluşturuluyor. 'Guitar Shop/Setup/3 - Sahneye Ekle' ile kalıcı ekle.");
                eventSystem = new GameObject("EventSystem (runtime)").AddComponent<EventSystem>();
            }

            var module = eventSystem.GetComponent<InputSystemUIInputModule>();
            if (module == null)
            {
                // Eski modül varsa kaldır: ikisi birden çalışmaz.
                var old = eventSystem.GetComponent<StandaloneInputModule>();
                if (old != null) Object.Destroy(old);

                Debug.LogWarning("[UI] EventSystem'de InputSystemUIInputModule yok; ekleniyor.", eventSystem);
                module = eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
            }

            if (!HasPointerActions(module))
            {
                Debug.LogWarning("[UI] UI input eylemleri atanmamış (tıklama çalışmazdı); varsayılanlar atanıyor. " +
                                 "Kalıcı düzeltme için 'Guitar Shop/Setup/3 - Sahneye Ekle' menüsünü tekrar çalıştırıp sahneyi kaydet.", module);
                module.AssignDefaultActions();
            }
        }

        private static bool HasPointerActions(InputSystemUIInputModule module) =>
            module.actionsAsset != null &&
            module.point != null && module.point.action != null &&
            module.leftClick != null && module.leftClick.action != null;
    }
}
