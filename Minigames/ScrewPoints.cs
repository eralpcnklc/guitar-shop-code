using System.Collections.Generic;
using UnityEngine;


namespace GuitarShop.Minigames
{
    public class ScrewPoints : MonoBehaviour
    {
        [SerializeField] private Transform[] points;
        public IReadOnlyList<Transform> Points => points;
    
    }

}
