using UnityEngine;
using GuitarShop.Player;
using GuitarShop.Items;
using UnityEngine.Animations.Rigging;

namespace GuitarShop.Animation
{
    public class HandIK : MonoBehaviour
    {
        [SerializeField] private Rig rig;

        [Header("Ellerin hedefi")]
        [SerializeField] private Transform leftHandTarget;
        [SerializeField] private Transform rightHandTarget;


        [SerializeField] private float weightTransitionSpeed = 5f;

        private PlayerCarry _carry;

        void Awake()
        {
            _carry = GetComponentInParent<PlayerCarry>();
        }

        void Update()
        {
            if(_carry == null || rig == null) return;
            PickupItem heldItem = _carry.HeldItem;
            float targetWeight = 0f;
            if(heldItem != null && heldItem.HasHandGrips)
            {
                leftHandTarget.SetPositionAndRotation(heldItem.LeftHandGrip.position, heldItem.LeftHandGrip.rotation);
                rightHandTarget.SetPositionAndRotation(heldItem.RightHandGrip.position, heldItem.RightHandGrip.rotation);
                targetWeight = 1f;
            }

            rig.weight = Mathf.MoveTowards(rig.weight, targetWeight, weightTransitionSpeed * Time.deltaTime);

        }

    }

    
}
