using UnityEngine;

public class GunTargeting : MonoBehaviour
{
    [SerializeField] private GunAim[] guns;
    public Transform TargetPoint = null;

    private void Start()
    {
        guns = GetComponentsInChildren<GunAim>();
    }

    private void Update()
    {
        if (guns.Length == 0)
            return;

        for (int i = 0; i < guns.Length; i++)
        {
            if (TargetPoint == null)
                guns[i].IsIdle = TargetPoint == null;
            else
                guns[i].AimPosition = TargetPoint.position;

            //if (Input.GetMouseButtonDown(0))
            //    guns[i].IsIdle = !guns[i].IsIdle;
        }
    }
}
