using UnityEngine;
using GuitarShop.Interaction;
using Unity.Netcode;
using GuitarShop.Player;
namespace GuitarShop.Shop
{
    /// <summary>
    /// Ağ üzerinden açılıp kapanabilen bir şey. (örn. dükkan kapısı, ışık)
    /// </summary>
public abstract class NetworkToggle : NetworkBehaviour,IInteractable
{
    [Header("Host kuralları")]
    [SerializeField] private float maxUseDistance = 3.5f;
    [SerializeField, Min(0f)] private float toggleCooldown = 0.4f;

    [SerializeField] private bool startOn;

    private Collider _collider;
    private float _lastToggleTime = -100f;

    protected abstract string turnOnText { get; }    
    protected abstract string turnOffText { get; } 

    private readonly NetworkVariable<bool> _isOn = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    protected bool IsOn => _isOn.Value;

    protected virtual void Awake()
    {
        _collider = GetComponentInChildren<Collider>();
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer) _isOn.Value = startOn;
    }

    protected void ServerSetOn(bool on) { if (IsServer) _isOn.Value = on; }
   public InteractionOption GetOption(PlayerInteractor playerInteractor, InteractionKind kind)
    {
        if(kind != InteractionKind.Primary || !IsSpawned) return InteractionOption.None;
        if(_isOn.Value == true) return InteractionOption.Available(turnOffText);
        else return InteractionOption.Available(turnOnText);
    }

    public void Interact(PlayerInteractor playerInteractor, InteractionKind kind)
    {
        if(kind != InteractionKind.Primary || !IsSpawned) return;
        ToggleRpc();
    }

    [Rpc(SendTo.Server)]
    private void ToggleRpc(RpcParams rpcParams = default)
    {
        if(!PlayerCarry.TryGet(rpcParams.Receive.SenderClientId, out var carry) || !carry.IsSpawned) return;

        Vector3 eye = carry.EyePosition;
        Vector3 closest = _collider != null ? _collider.ClosestPoint(eye) : transform.position;
        if ((closest - eye).sqrMagnitude > maxUseDistance * maxUseDistance)
        {
            carry.ServerNotify("Çok uzak");
            return;            
        }
        float now = Time.unscaledTime;
        if (now - _lastToggleTime < toggleCooldown) return; // aynı anda basan ikinci oyuncu: yok say
        _lastToggleTime = now;

        _isOn.Value = !_isOn.Value;
        
    }
    
        
    
}
}
