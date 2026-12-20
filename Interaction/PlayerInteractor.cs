using GuitarShop.Core;
using GuitarShop.Player;
using GuitarShop.Shop;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

namespace GuitarShop.Interaction
{
    /// <summary>
    /// Yerel oyuncuda ekran ortasından raycast atar, bakılan IInteractable'ı bulur.
    /// E = ana etkileşim, R = ikincil etkileşim. Bakılan nesne E için bir şey sunmuyorsa
    /// ve elde nesne varsa E bırakma isteği gönderir.
    /// Sadece yerel oyuncuda açıktır (PlayerLocalSetup açar). Oyun durumunu kendisi değiştirmez.
    /// </summary>
    [RequireComponent(typeof(PlayerCarry))]
    public class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] private Camera viewCamera;
        [SerializeField] private float interactRange = 2.5f;

        [Tooltip("Engeller dahil her şey. Duvarın arkasındaki nesne seçilemesin diye 'Everything' bırak.")]
        [SerializeField] private LayerMask raycastMask = ~0;

        [Header("Input (boş bırakılırsa E / R eklenir)")]
        [SerializeField, FormerlySerializedAs("interactAction")] private InputAction primaryAction = new InputAction("Interact", InputActionType.Button);
        [SerializeField] private InputAction secondaryAction = new InputAction("InteractSecondary", InputActionType.Button);

        
        
        private PlayerCarry _carry;

        public PlayerCarry Carry => _carry;

        private string _lastDropName;
        private InteractionOption _dropOption;

        /// <summary>E satırı (yoksa None).</summary>
        public InteractionOption PrimaryOption { get; private set; }

        /// <summary>R satırı (yoksa None).</summary>
        public InteractionOption SecondaryOption { get; private set; }
        
        

        private void Awake()
        {
            _carry = GetComponent<PlayerCarry>();

            if (primaryAction.bindings.Count == 0) primaryAction.AddBinding("<Keyboard>/e");
            if (secondaryAction.bindings.Count == 0) secondaryAction.AddBinding("<Keyboard>/r");
        }

        private void OnEnable()
        {
            primaryAction.Enable();
            secondaryAction.Enable();
        }

        private void OnDisable()
        {
            primaryAction.Disable();
            secondaryAction.Disable();
            PrimaryOption = InteractionOption.None;
            SecondaryOption = InteractionOption.None;
        }

        private void Update()
        {
            PrimaryOption = InteractionOption.None;
            SecondaryOption = InteractionOption.None;
            if (viewCamera == null || Cursor.lockState != CursorLockMode.Locked || LocalUIState.IsMenuOpen) return;

            IInteractable target = FindTarget();
            if (target != null)
            {
                PrimaryOption = target.GetOption(this, InteractionKind.Primary);
                SecondaryOption = target.GetOption(this, InteractionKind.Secondary);
            }

            // Hedef E için bir şey sunmuyorsa, elde nesne varken E = bırak.
            bool dropOnPrimary = PrimaryOption.IsNone && _carry.IsHolding;
            if (dropOnPrimary)
            {
                string itemName = _carry.HeldItem.DisplayName;
                if (itemName != _lastDropName)
                {
                    _lastDropName = itemName;
                    _dropOption = InteractionOption.Available($"E ile bırak: {itemName}");
                }

                PrimaryOption = _dropOption;

            }

            if (primaryAction.WasPressedThisFrame() && PrimaryOption.Enabled)
            {
                if (dropOnPrimary) _carry.RequestDrop(viewCamera.transform);
                else target.Interact(this, InteractionKind.Primary);
            }

            if (secondaryAction.WasPressedThisFrame() && SecondaryOption.Enabled && target != null)
            {
                target.Interact(this, InteractionKind.Secondary);
            }
        }

        private IInteractable FindTarget()
        {
            Ray ray = viewCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            // Yuvaların seçim alanları trigger collider olduğu için trigger'lar da dahil.
            if (!Physics.Raycast(ray, out RaycastHit hit, interactRange, raycastMask, QueryTriggerInteraction.Collide))
            {
                return null;
            }
            var target = hit.collider.GetComponentInParent<IInteractable>();
            if (target is NetworkInteractable networkInteractable)
            {
                if (hit.distance > networkInteractable.MaxUseDistance) return null;
            }
            return target;
            
        }



        
    }
}
