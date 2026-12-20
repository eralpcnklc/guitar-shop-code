using System;
using Unity.VisualScripting;
using UnityEngine;

namespace GuitarShop.Player
{
    /// <summary>
    /// Kamerayı oyuncunun gözünden bir odak noktasına (ör. tamir tezgahı) yumuşakça taşır ve geri getirir. Sadece yerel.
    /// </summary>
    public class CameraFocus : MonoBehaviour
    {
        [SerializeField] Transform focusPoint;
        [SerializeField] float blendSpeed = 3f;
        private Transform _cam;
        private Vector3 _originalLocalPosition;
        private Quaternion _originalLocalRotation;
        private float _blend;
        private float _target;


        public void Enter()
        {
            if (_cam == null)
            {
                _cam = Camera.main.transform;
                _originalLocalPosition = Camera.main.transform.localPosition;
                _originalLocalRotation = Camera.main.transform.localRotation;
                _target = 1;
            }
        }

        public void Exit()
        {
            _target = 0;
        }

        public void LateUpdate()
        {
            if (_cam == null) return;
            _blend = Mathf.MoveTowards(_blend, _target, blendSpeed * Time.deltaTime);
            
            Vector3 normalPos = _cam.parent.TransformPoint(_originalLocalPosition);
            Quaternion normalRot = _cam.parent.rotation * _originalLocalRotation;
            
            float t = Mathf.SmoothStep(0f, 1f, _blend);
            _cam.SetPositionAndRotation(
                Vector3.Lerp(normalPos,focusPoint.position , t), 
                Quaternion.Slerp(normalRot, focusPoint.rotation, t));
            if (_target == 0 && _blend == 0f)
            {
                _cam.localPosition = _originalLocalPosition;
                _cam.localRotation = _originalLocalRotation;
                _cam = null;
            }
        }
    }
}

