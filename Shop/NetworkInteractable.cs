using GuitarShop.Player;
using Unity.Netcode;
using UnityEngine;

namespace GuitarShop.Shop
{
    /// <summary>
    /// Agda calisan interactable nesneler icin ortak uzaklik dogrulama
    /// </summary>
    public abstract class NetworkInteractable : NetworkBehaviour
    {
        [Header("Host kuralları")]
        [SerializeField] private float maxUseDistance = 3.5f;
        private Collider _collider;
        

        protected virtual void Awake()
        {
            _collider = GetComponentInChildren<Collider>();
        }
        
        
        protected bool ServerTryGetNearbyPlayer(RpcParams rpcParams,out PlayerCarry carry)
        {
           
            if(!PlayerCarry.TryGet(rpcParams.Receive.SenderClientId, out carry) || !carry.IsSpawned) return false;
            
            Vector3 eye = carry.EyePosition;
            Vector3 closest = _collider != null ? _collider.ClosestPoint(eye) : transform.position;
            if ((closest - eye).sqrMagnitude > maxUseDistance * maxUseDistance)
            {
                carry.ServerNotify("Çok uzak");
                return false;            
            }

            return true;
        }
    }
}
