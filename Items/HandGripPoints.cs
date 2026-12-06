using UnityEngine;

namespace GuitarShop.Items
{

    /// <summary>Bir modelin el tutma noktaları (IK). Modelin köküne eklenir; PickupItem bulup kullanır.</summary>
    public class HandGripPoints : MonoBehaviour
    {
        [SerializeField] private Transform leftGripPoint;
        [SerializeField] private Transform rightGripPoint;

        public Transform LeftGripPoint => leftGripPoint;
        public Transform RightGripPoint => rightGripPoint;
    }
}
