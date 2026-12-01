using UnityEngine;

namespace GuitarShop.Items
{
    /// <summary>
    /// SADECE YEREL GÖRSEL: ürün kutularının elde duruşu (tüm kutular için tek ayar).
    /// Her karede okunur: Play modunda değiştirirsen anında görünür ve Play bitince kaybolmaz (asset'e yazılır).
    /// Ağa hiçbir şey gitmez.
    /// </summary>
    [CreateAssetMenu(menuName = "Guitar Shop/Box Hold Settings", fileName = "BoxHoldSettings")]
    public class BoxHoldSettings : ScriptableObject
    {
        [Header("Birinci şahıs (kendi ekranın) — FPHoldAnchor'a göre")]
        [Tooltip("Metre. X = sağ, Y = yukarı, Z = ileri (kameraya göre).")]
        [SerializeField] private Vector3 firstPersonOffset;
        [Tooltip("Derece (Euler).")]
        [SerializeField] private Vector3 firstPersonRotation;
        [SerializeField, Range(0.05f, 2f)] private float firstPersonScale = 1f;

        [Header("Karakter (diğer oyuncular ve müşteriler) — göğüs noktasına göre")]
        [Tooltip("Metre, göğüs kemiğine göre. Eksenler kemiğin yönüne bağlıdır; Play'de deneyerek ayarla.")]
        [SerializeField] private Vector3 characterOffset;
        [Tooltip("Derece (Euler).")]
        [SerializeField] private Vector3 characterRotation;

        public void GetFirstPersonPose(out Vector3 offset, out Quaternion rotation, out float scale)
        {
            offset = firstPersonOffset;
            rotation = Quaternion.Euler(firstPersonRotation);
            scale = firstPersonScale;
        }

        public void GetCharacterPose(out Vector3 offset, out Quaternion rotation)
        {
            offset = characterOffset;
            rotation = Quaternion.Euler(characterRotation);
        }
    }
}
