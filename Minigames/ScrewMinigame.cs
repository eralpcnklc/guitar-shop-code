using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;


namespace GuitarShop.Minigames
{
    /// <summary>
    /// vida sıkma minigamei modeldeki screwpointse vidalari koyar oyuncu her birine bakip
    /// basili tutatrak sıkar
    /// </summary>
    public class ScrewMinigame : Minigame
    {
        [SerializeField] private Screw screwPrefab;
        [SerializeField] private LayerMask screwLayer;
        [SerializeField] private float maxDistance = 3f;
        private List<Screw> _screws = new List<Screw>();
        private List<Screw> _allScrews = new List<Screw>();
        [SerializeField] private float holdTime = 1f;
        private bool _active;

        public override void Begin(GameObject model)
        {
            if (model == null)
            {
                Finish(false);
                return;
            }

            ScrewPoints screwPoints = model.GetComponentInChildren<ScrewPoints>();
            if (screwPoints == null || screwPoints.Points.Count == 0)
            {
                Finish(false);
                return;
            }

            foreach (Transform point in screwPoints.Points)
            {
                Screw screw = Instantiate(screwPrefab, point.position,Quaternion.identity);
                _screws.Add(screw);
                _allScrews.Add(screw);
            }
            
            _active = true;
        }

        private void Update()
        {
            if (!_active) return;
            if (!IsHoldingButton()) return;
            if (!TryGetLookedScrew(out Screw screw)) return;
            TightenScrew(screw);
           
        }

        public override void Stop()
        {
            _active = false;
            foreach (var screw in _allScrews)
            {
                screw.gameObject.SetActive(false);
                Destroy(screw.gameObject);
            }

            _allScrews.Clear();
            _screws.Clear();
        }

        private bool IsHoldingButton()
        {
            return Mouse.current != null && Mouse.current.leftButton.isPressed;
        }

        private bool TryGetLookedScrew(out Screw screw)
        {
            var ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
            if (Physics.Raycast(ray, out var hit, maxDistance,screwLayer) )
            {
                screw = hit.collider.GetComponent<Screw>();
                if (screw != null && !screw.IsDone) return true;
            }
            screw = null;
            return false;
        }

        private void TightenScrew(Screw screw)
        {
            screw.AddProgress(Time.deltaTime / holdTime);
            if (screw.IsDone)
            {
                screw.GetComponent<Collider>().enabled = false;
                _screws.Remove(screw);
                if (_screws.Count == 0)
                {
                    Finish(true);
                }
            }
        }
    }
}