using UnityEngine;



namespace GuitarShop.Shop
{
public class LightSwitch : NetworkToggle
{


    [Header("Işık")]
    [SerializeField] private Light lightSource;

    [Header("Açma Kapama Açıları")]
    [SerializeField] private float onAngle = -45f;
    [SerializeField] private float offAngle = 0f;

    [Header("Lever")]
    [SerializeField] private Transform lever;
    [SerializeField] private float rotateSpeed = 180f;

    protected override string turnOnText => "Işığı Aç";
    protected override string turnOffText => "Işığı Kapat";



    void Update()
    {
        float leverTarget = IsOn ? onAngle : offAngle;
        Quaternion leverTargetRocation = Quaternion.Euler(0f, 0f, leverTarget);
        lever.localRotation = Quaternion.RotateTowards(lever.localRotation, leverTargetRocation, Time.deltaTime * rotateSpeed);

        lightSource.enabled = IsOn;
    }
}
}
