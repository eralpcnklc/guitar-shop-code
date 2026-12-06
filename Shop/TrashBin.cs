using UnityEngine;
using GuitarShop.Interaction;
using Unity.Netcode;
using GuitarShop.Items;
using GuitarShop.Player;

namespace GuitarShop.Shop
{
    [RequireComponent(typeof(NetworkObject))]
    public class TrashBin : NetworkInteractable, IInteractable
    {
        public void Interact(PlayerInteractor player, InteractionKind kind)
        {
            if (kind != InteractionKind.Primary || !IsSpawned) return;
            RequestDiscardRpc();
        }

        public InteractionOption GetOption(PlayerInteractor player, InteractionKind kind)
        {
            if (kind != InteractionKind.Primary || !player.Carry.IsHolding) return InteractionOption.None;
            if (player.Carry.HeldItem is ProductBox box)
            {
                if (box.IsEmpty) return InteractionOption.Available("E ile at");
                else return InteractionOption.Blocked("Kutu dolu");
            }
            else
            {
                return InteractionOption.Blocked("Bu ürün çöpe atılamaz");
            }
        }

        [Rpc(SendTo.Server)]
        private void RequestDiscardRpc(RpcParams rpcParams = default)
        {
            if (!ServerTryGetNearbyPlayer(rpcParams, out var carry)) return;
            if (carry.HeldItem is ProductBox box)
            {
                if (box.IsEmpty)
                {
                    box.ServerDespawnFromHand();
                }
                else
                {
                    carry.ServerNotify("Kutu dolu");
                }
            }
        }
    }
}