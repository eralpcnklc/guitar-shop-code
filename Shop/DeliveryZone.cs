using GuitarShop.Items;
using UnityEngine;

namespace GuitarShop.Shop
{
    /// <summary>
    /// Kapının önündeki teslimat alanı. Çocuk Transform'lar teslimat noktalarıdır
    /// (zemine oturur, mavi ok = kutunun önü).
    ///
    /// SADECE HOST kullanır; ağ bileşeni yoktur. Spawn edilen kutular zaten NetworkObject.
    /// Yer arama sırası: önce tüm noktaların zemini, sonra tüm noktaların 2. katı, ...
    /// Böylece alan dolmadan üst üste konmaz. Üst kata sadece altında kutu varsa konur.
    /// Doluluk Physics.CheckBox ile ölçülür; kutular asla birbirinin (veya bir oyuncunun) içinde doğmaz.
    /// </summary>
    public class DeliveryZone : MonoBehaviour
    {
        [Tooltip("Boş bırakılırsa tüm doğrudan çocuklar nokta kabul edilir.")]
        [SerializeField] private Transform[] points;

        [SerializeField, Min(1)] private int maxStackHeight = 3;

        [Tooltip("Kutu prefab'ından ölçü hesaplanamazsa kullanılır (metre).")]
        [SerializeField] private Vector3 fallbackBoxSize = new Vector3(0.5f, 0.4f, 0.5f);

        [SerializeField, Min(0f)] private float groundClearance = 0.02f;
        [SerializeField, Min(0f)] private float stackGap = 0.01f;

        [Tooltip("Yeri dolu sayan katmanlar. 'Everything' bırak (zemin de dahil; zemin boşluğu groundClearance ile bırakılır).")]
        [SerializeField] private LayerMask blockingMask = ~0;

        // Kutu kökünden collider merkezine olan fark ve yarı boyut (kök dönüşüne göre, dünya ölçeğinde).
        private Vector3 _boxCenterOffset;
        private Vector3 _boxHalfExtents;
        private bool _shapeSet;

        private readonly Collider[] _overlapBuffer = new Collider[16];

        private Vector3 HalfExtents => _shapeSet ? _boxHalfExtents : fallbackBoxSize * 0.5f;
        private Vector3 CenterOffset => _shapeSet ? _boxCenterOffset : new Vector3(0f, fallbackBoxSize.y * 0.5f, 0f);

        /// <summary>Host: spawn edilecek kutunun ölçüsünü prefab'dan öğren.</summary>
        public void SetBoxShape(GameObject boxPrefab)
        {
            if (TryComputeColliderBounds(boxPrefab, out Bounds bounds))
            {
                _boxCenterOffset = bounds.center;
                _boxHalfExtents = bounds.extents;
                _shapeSet = true;
            }
            else
            {
                Debug.LogWarning($"[{nameof(DeliveryZone)}] Kutu prefab'ında BoxCollider bulunamadı; fallbackBoxSize kullanılıyor.", this);
            }
        }

        /// <summary>Host: bir kutu için boş yer bul. Bulamazsa false (alan dolu).</summary>
        public bool TryFindSpot(out Vector3 rootPosition, out Quaternion rotation)
        {
            Vector3 half = HalfExtents;
            float levelHeight = half.y * 2f + stackGap;

            for (int level = 0; level < maxStackHeight; level++)
            {
                int count = PointCount;
                for (int i = 0; i < count; i++)
                {
                    Transform point = GetPoint(i);
                    if (point == null) continue;

                    rotation = point.rotation;
                    Vector3 center = point.position + rotation * new Vector3(0f, groundClearance + half.y + level * levelHeight, 0f);

                    // Biraz küçük kontrol: komşu kutuya milimetrik değmek "dolu" sayılmasın.
                    if (Physics.CheckBox(center, half * 0.95f, rotation, blockingMask, QueryTriggerInteraction.Ignore)) continue;

                    // Üst kat: altında gerçekten bir kutu olmalı (oyuncunun kafasına kutu konmasın).
                    if (level > 0 && !HasBoxAt(center - rotation * new Vector3(0f, levelHeight, 0f), half, rotation)) continue;

                    rootPosition = center - rotation * CenterOffset;
                    return true;
                }
            }

            rootPosition = default;
            rotation = Quaternion.identity;
            return false;
        }

        private bool HasBoxAt(Vector3 center, Vector3 half, Quaternion rotation)
        {
            int hits = Physics.OverlapBoxNonAlloc(center, half * 0.5f, _overlapBuffer, rotation, blockingMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                if (_overlapBuffer[i] != null && _overlapBuffer[i].GetComponentInParent<PickupItem>() != null) return true;
            }
            return false;
        }

        private int PointCount => points != null && points.Length > 0 ? points.Length : transform.childCount;

        private Transform GetPoint(int index) =>
            points != null && points.Length > 0 ? points[index] : transform.GetChild(index);

        /// <summary>
        /// Prefab'daki BoxCollider'ların birleşik sınırı; kökün dönüşüne göre, ölçek dahil.
        /// Prefab asset'inde collider.bounds boş olduğu için köşeler elle dönüştürülür.
        /// </summary>
        private static bool TryComputeColliderBounds(GameObject prefab, out Bounds bounds)
        {
            bounds = default;
            if (prefab == null) return false;

            Transform root = prefab.transform;
            Matrix4x4 worldToRootAligned = Matrix4x4.TRS(root.position, root.rotation, Vector3.one).inverse;
            bool any = false;

            foreach (var box in prefab.GetComponentsInChildren<BoxCollider>(true))
            {
                if (box.isTrigger) continue;
                Matrix4x4 m = worldToRootAligned * box.transform.localToWorldMatrix;
                Vector3 e = box.size * 0.5f;

                for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    Vector3 corner = m.MultiplyPoint3x4(box.center + Vector3.Scale(e, new Vector3(x, y, z)));
                    if (!any)
                    {
                        bounds = new Bounds(corner, Vector3.zero);
                        any = true;
                    }
                    else
                    {
                        bounds.Encapsulate(corner);
                    }
                }
            }
            return any;
        }

        private void OnDrawGizmos()
        {
            Vector3 half = HalfExtents;
            int count = PointCount;
            for (int i = 0; i < count; i++)
            {
                Transform point = GetPoint(i);
                if (point == null) continue;

                Gizmos.matrix = Matrix4x4.TRS(point.position, point.rotation, Vector3.one);
                Gizmos.color = new Color(1f, 0.8f, 0.1f, 0.9f);
                Gizmos.DrawWireCube(new Vector3(0f, groundClearance + half.y, 0f), half * 2f);
                Gizmos.color = new Color(0.2f, 0.5f, 1f, 0.9f);
                Gizmos.DrawLine(Vector3.up * 0.02f, new Vector3(0f, 0.02f, half.z + 0.15f));
            }
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
