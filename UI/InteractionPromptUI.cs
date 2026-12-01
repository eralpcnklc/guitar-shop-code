using GuitarShop.Interaction;
using GuitarShop.Player;
using UnityEngine;

namespace GuitarShop.UI
{
    /// <summary>
    /// Ekran ortasında nişangah ve etkileşim ipuçları (test aşaması için IMGUI).
    /// Yerel oyuncunun prefab'ında durur; sadece yerel oyuncuda açıktır.
    /// </summary>
    public class InteractionPromptUI : MonoBehaviour
    {
        [SerializeField] private PlayerInteractor interactor;
        [SerializeField] private PlayerCarry carry;
        [SerializeField] private float feedbackDuration = 1.5f;
        [SerializeField] private Color enabledColor = Color.white;
        [SerializeField] private Color blockedColor = new Color(1f, 0.55f, 0.45f);
        [SerializeField] private Color feedbackColor = new Color(1f, 0.85f, 0.3f);

        private string _feedback;
        private float _feedbackUntil;
        private GUIStyle _style;

        private void OnEnable()
        {
            if (carry != null) carry.Feedback += ShowFeedback;
        }

        private void OnDisable()
        {
            if (carry != null) carry.Feedback -= ShowFeedback;
        }

        private void ShowFeedback(string message)
        {
            _feedback = message;
            _feedbackUntil = Time.time + feedbackDuration;
        }

        private void OnGUI()
        {
            if (Cursor.lockState != CursorLockMode.Locked) return;

            _style ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.UpperCenter,
                fontSize = 18,
            };

            float cx = Screen.width * 0.5f;
            float y = Screen.height * 0.5f;

            DrawLine("+", enabledColor, cx, y - 12);
            y += 20;

            if (Time.time < _feedbackUntil)
            {
                DrawLine(_feedback, feedbackColor, cx, y);
                y += 26;
            }

            if (interactor == null) return;

            if (DrawOption(interactor.PrimaryOption, cx, y)) y += 26;
            DrawOption(interactor.SecondaryOption, cx, y);
        }

        private bool DrawOption(InteractionOption option, float cx, float y)
        {
            if (option.IsNone) return false;
            DrawLine(option.Text, option.Enabled ? enabledColor : blockedColor, cx, y);
            return true;
        }

        private void DrawLine(string text, Color color, float cx, float y)
        {
            _style.normal.textColor = color;
            GUI.Label(new Rect(cx - 250, y, 500, 26), text, _style);
        }
    }
}
