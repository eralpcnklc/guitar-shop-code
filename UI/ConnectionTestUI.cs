using GuitarShop.Networking;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GuitarShop.UI
{
    /// <summary>
    /// Test aşaması için basit bağlantı arayüzü (IMGUI, sahne kurulumu gerektirmez).
    /// Sadece ConnectionManager'ı çağırır; transport'a dokunmaz.
    /// </summary>
    public class ConnectionTestUI : MonoBehaviour
    {
        [SerializeField] private string ipAddress = "127.0.0.1";

        private bool _showUI = true;

        private string _portText;

        private void Start()
        {
            var cm = ConnectionManager.Instance;
            _portText = cm != null ? cm.DefaultPort.ToString() : "7777";
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame)
            {
                _showUI = !_showUI;
            }
        }

        private void OnGUI()
        {
            if(!_showUI) return;
            var cm = ConnectionManager.Instance;
            if (cm == null) return;

            GUILayout.BeginArea(new Rect(10, 10, 260, 200), GUI.skin.box);
            GUILayout.Label(cm.LastStatus);

            if (!cm.IsRunning)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("IP", GUILayout.Width(40));
                ipAddress = GUILayout.TextField(ipAddress);
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label("Port", GUILayout.Width(40));
                _portText = GUILayout.TextField(_portText);
                GUILayout.EndHorizontal();

                ushort port = ushort.TryParse(_portText, out var p) ? p : cm.DefaultPort;

                if (GUILayout.Button("Host")) cm.StartHost(port);
                if (GUILayout.Button("Join")) cm.StartClient(ipAddress, port);
            }
            else
            {
                
                    if (Cursor.lockState == CursorLockMode.Locked)
                    {
                        GUILayout.Label("Esc: imleci serbest bırak");
                    }
                    else if (GUILayout.Button("Disconnect"))
                    {
                        cm.Disconnect();
                    }
                
                
            }

            GUILayout.EndArea();
        }
    }
}
