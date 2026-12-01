using UnityEngine;
using Unity.Netcode;
using GuitarShop.Customers;
using GuitarShop.Audio;

namespace GuitarShop.Shop
{
    /// <summary>
    /// Dükkanın kapısı. E ile açılıp kapanabilir.
    /// Ağ bileşeni: açık mı (NetworkVariable, sadece host yazar). Geç katılan spawn verisiyle alır.
    /// Client E'ye basınca RPC ile istek atar; host mesafeyi ve bekleme süresini kontrol edip değiştirir.
    /// </summary>
public class ShopDoor : NetworkToggle
{
   

    [Header("Kapı Açıları")]
    [SerializeField] private float closedAngle = 0f;
    [SerializeField] private float leftOpenAngle = 90f;
    [SerializeField] private float rightOpenAngle = -90f;

    protected override string turnOnText => "Kapıyı aç";
    protected override string turnOffText => "Kapıyı kapat";
    

    [Header("Menteseler")]
    [SerializeField] private Transform leftHinge;
    [SerializeField] private Transform rightHinge;
    [SerializeField] private float rotateSpeed = 180f;

    [Header("Müşteri algılama (host)")]
    [SerializeField] private float customerDetectRadius = 2.5f;
    [SerializeField] private float detectInterval = 0.25f;
    private float _nextDetectTime;
   
    void Update()
    {
        DetectCustomers();
        float leftTarget = IsOn ? leftOpenAngle : closedAngle;
        float rightTarget = IsOn ? rightOpenAngle : closedAngle;

        Quaternion leftTargetRocation = Quaternion.Euler(0f, leftTarget, 0f);
        Quaternion rightTargetRocation = Quaternion.Euler(0f, rightTarget, 0f);

        leftHinge.localRotation = Quaternion.RotateTowards(leftHinge.localRotation, leftTargetRocation, Time.deltaTime * rotateSpeed);

        rightHinge.localRotation = Quaternion.RotateTowards(rightHinge.localRotation, rightTargetRocation, Time.deltaTime * rotateSpeed);
    }
    



        private void DetectCustomers()
    {
        if(!IsServer || !IsSpawned) return;
        if(IsOn) return;
        if(Time.unscaledTime < _nextDetectTime) return;
            _nextDetectTime = Time.unscaledTime + detectInterval;
            Collider[] hits = Physics.OverlapSphere(transform.position, customerDetectRadius);
            
            foreach(Collider hit in hits)
            {
                if(hit.GetComponentInParent<Customer>() != null)
                {
                    ServerSetOn(true);
                    PlayBellRpc();
                    return;
                }
            }
            
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, customerDetectRadius);
    }

    [Rpc(SendTo.Everyone)]
    private void PlayBellRpc()
    {
        Vector3 soundLocation = transform.position;
        SoundManager.Instance?.PlayAt(SoundID.DoorBell,soundLocation);
    }
}
}
