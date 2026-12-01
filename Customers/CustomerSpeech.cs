using TMPro;
using UnityEngine;

namespace GuitarShop.Customers
{
    /// <summary>
    /// SADECE YEREL: müşterinin başının üstündeki kısa mesaj ("Çok pahalı!"). Dünya içinde (world-space canvas),
    /// her karede bu bilgisayarın kamerasına döner. Mesajın kendisi Customer'ın RPC'sinden gelir.
    /// </summary>
    public class CustomerSpeech : MonoBehaviour
    {
        [SerializeField] private Customer customer;
        [Tooltip("Balonun kökü (world-space Canvas). Kameraya döner.")]
        [SerializeField] private Transform bubbleRoot;
        [SerializeField] private CanvasGroup group;
        [SerializeField] private TMP_Text messageText;
        [SerializeField, Min(0.1f)] private float showSeconds = 3f;
        [SerializeField, Min(0.01f)] private float fadeSeconds = 0.35f;

        private float _hideAt = -1f;
        private Camera _camera;

        private void Awake()
        {
            if (customer == null) customer = GetComponentInParent<Customer>();
            if (bubbleRoot == null) bubbleRoot = transform;
            if (group != null) group.alpha = 0f;
        }

        private void OnEnable()
        {
            if (customer != null) customer.MessageShown += Show;
        }

        private void OnDisable()
        {
            if (customer != null) customer.MessageShown -= Show;
        }

        private void Show(CustomerMessage message)
        {
            string text = CustomerMessages.GetText(message);
            if (string.IsNullOrEmpty(text) || messageText == null) return;
            messageText.text = text;
            _hideAt = Time.time + showSeconds;
            if (group != null) group.alpha = 1f;
        }

        private void LateUpdate()
        {
            if (group == null || group.alpha <= 0f) return;

            float remaining = _hideAt - Time.time;
            group.alpha = Mathf.Clamp01(remaining / fadeSeconds);

            Camera cam = GetCamera();
            if (cam != null)
            {
                // Canvas'ın önü kameraya baksın (yazı ters görünmesin).
                Vector3 away = bubbleRoot.position - cam.transform.position;
                if (away.sqrMagnitude > 0.0001f) bubbleRoot.rotation = Quaternion.LookRotation(away, Vector3.up);
            }
        }

        private Camera GetCamera()
        {
            if (_camera != null && _camera.isActiveAndEnabled) return _camera;
            _camera = Camera.main;
            if (_camera == null || !_camera.isActiveAndEnabled)
            {
                foreach (Camera cam in Camera.allCameras)
                {
                    if (cam.isActiveAndEnabled)
                    {
                        _camera = cam;
                        break;
                    }
                }
            }
            Debug.Log("Balon kamerası: " + _camera.name);
            return _camera;
        }
    }
}
