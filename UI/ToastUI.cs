using System.Collections.Generic;
using GuitarShop.Shop;
using TMPro;
using UnityEngine;

namespace GuitarShop.UI
{
    /// <summary>
    /// Ekranın üstünde kısa bildirimler ("Siparişin kapıda!"). Yerel görüntü; mesajlar
    /// OrderService'in herkese giden duyurularından gelir. Sırayla, birer birer gösterilir.
    /// </summary>
    public class ToastUI : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;
        [SerializeField] private TMP_Text messageText;
        [SerializeField, Min(0.1f)] private float showDuration = 2.5f;
        [SerializeField, Min(0.01f)] private float fadeDuration = 0.3f;
        [SerializeField, Min(1)] private int maxQueued = 4;

        private readonly Queue<string> _queue = new Queue<string>();
        private OrderService _service;
        private float _shownAt = -1f;
        private bool _showing;

        private void Awake()
        {
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
        }

        private void OnDestroy() => Bind(null);

        public void Show(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            if (_queue.Count >= maxQueued) _queue.Dequeue();
            _queue.Enqueue(message);
        }

        private void Update()
        {
            // OrderService sahne objesi; yoksa / değiştiyse yeniden bağlan.
            if (_service != OrderService.Instance) Bind(OrderService.Instance);

            if (!_showing)
            {
                if (_queue.Count == 0) return;
                messageText.text = _queue.Dequeue();
                _shownAt = Time.unscaledTime;
                _showing = true;
            }

            float t = Time.unscaledTime - _shownAt;
            float total = showDuration + fadeDuration * 2f;
            if (t >= total)
            {
                group.alpha = 0f;
                _showing = false;
                return;
            }

            float fadeIn = Mathf.Clamp01(t / fadeDuration);
            float fadeOut = Mathf.Clamp01((total - t) / fadeDuration);
            group.alpha = Mathf.Min(fadeIn, fadeOut);
        }

        private void Bind(OrderService service)
        {
            if (_service != null) _service.Announcement -= Show;
            _service = service;
            if (_service != null) _service.Announcement += Show;
        }
    }
}
