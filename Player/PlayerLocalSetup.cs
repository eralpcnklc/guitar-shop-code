using Unity.Netcode;
using UnityEngine;

namespace GuitarShop.Player
{
    /// <summary>
    /// Oyuncu spawn olduğunda yerel / uzak ayrımını yapar:
    /// yerel oyuncuda kamera, ses dinleyici ve kontrol bileşenleri açılır,
    /// diğer oyuncularda kapalı kalır.
    /// </summary>
    public class PlayerLocalSetup : NetworkBehaviour
    {
        [SerializeField] private Camera playerCamera;
        [SerializeField] private AudioListener audioListener;

        [Tooltip("Sadece yerel oyuncuda çalışacak bileşenler (FirstPersonController, PlayerInteractor, InteractionPromptUI). Prefab'da kapalı bırak.")]
        [SerializeField] private Behaviour[] ownerOnlyBehaviours;

        [Tooltip("Yerel oyuncunun kendi kamerasında görmemesi gereken gövde parçaları.")]
        [SerializeField] private Renderer[] hideForOwner;

        private void Awake()
        {
            // Spawn olmadan önce hiçbir oyuncu kamerası / dinleyicisi aktif olmasın.
            SetLocalState(false);
        }

        public override void OnNetworkSpawn()
        {
            SetLocalState(IsOwner);

            if (IsOwner)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsOwner)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            SetLocalState(false);
        }

        private void SetLocalState(bool isLocal)
        {
            if (playerCamera != null) playerCamera.enabled = isLocal;
            if (audioListener != null) audioListener.enabled = isLocal;

            foreach (var behaviour in ownerOnlyBehaviours)
            {
                if (behaviour != null) behaviour.enabled = isLocal;
            }

            foreach (var r in hideForOwner)
            {
                if (r != null) r.shadowCastingMode = isLocal
                    ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly
                    : UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }
    }
}
