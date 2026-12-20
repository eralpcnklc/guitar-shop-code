using UnityEngine;

namespace GuitarShop.Minigames
{
    public class Screw : MonoBehaviour
    {
        [SerializeField] float turns = 2f;
        [SerializeField] float depth = 0.01f;
        private float _progress;
        private Vector3 _startPos;
        private Quaternion _startRot;
        private Vector3 _axis; 

        public bool IsDone => _progress >= 1f;
        
        private void Awake()
        {
            _startPos = transform.position;
            _startRot = transform.rotation;
            _axis = _startRot * Vector3.up;
        }

        public void AddProgress(float amount)
        {
            _progress = Mathf.Clamp01(_progress + amount);
            float angle = 360f * turns * _progress;
            Quaternion rotation = _startRot * Quaternion.AngleAxis(angle, Vector3.up); 
            Vector3 position = _startPos - _axis * (depth * _progress);     

            transform.SetPositionAndRotation(position, rotation);   
        }
    }
}
