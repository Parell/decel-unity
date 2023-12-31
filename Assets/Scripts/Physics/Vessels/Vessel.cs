using UnityEngine;

namespace Decel
{
    public class Vessel : MonoBehaviour
    {
        // public bool controlable;
        // [SerializeField] private bool retrograde;
        // [SerializeField] private float tapSpeed = 0.3f;
        // //[SerializeField] private Transform spawnPoint;
        // //[SerializeField] private GameObject interceptMissilePrefab;
        // //[SerializeField] private GameObject missilePrefab;
        // //private int launchMode;
        // private float lastTapTime;
        // private Transform cameraTransform;
        // private Mover mover;
        // [HideInInspector] public Body body;

        // private void Start()
        // {
        //     cameraTransform = Camera.main.transform;
        //     mover = GetComponent<Mover>();
        //     body = GetComponent<Body>();
        // }

        // private void Update()
        // {
        //     if (controlable == true)
        //     {
        //         MovementInputs();

        //         // if (Input.GetKeyUp(KeyCode.Space))
        //         // {
        //         //     if (launchMode == 0)
        //         //     {
        //         //         //LaunchMissile(interceptMissilePrefab);
        //         //     }
        //         //     else if (launchMode == 1)
        //         //     {
        //         //         //LaunchMissile(missilePrefab);
        //         //     }
        //         // }

        //         // if (Input.GetKeyUp(KeyCode.Alpha1))
        //         // {
        //         //     launchMode = 0;
        //         // }

        //         // if (Input.GetKeyUp(KeyCode.Alpha2))
        //         // {
        //         //     launchMode = 1;
        //         // }
        //     }
        // }

        // private void MovementInputs()
        // {
        //     if (!controlable) { return; }

        //     if (Input.GetMouseButton(1))
        //     {
        //         //GameStateManager.instance.InputHappened();

        //         if (retrograde)
        //         {
        //             mover.targetRotation = Quaternion.LookRotation(cameraTransform.TransformDirection(Vector3.back), cameraTransform.up);
        //         }
        //         else
        //         {
        //             mover.targetRotation = cameraTransform.rotation;
        //         }
        //     }

        //     if (Input.GetKey(KeyCode.W))
        //     {
        //         if (Input.GetKeyDown(KeyCode.W))
        //         {
        //             mover.translation.z = 1;
        //             retrograde = false;
        //             if ((Time.time - lastTapTime) < tapSpeed)
        //             {
        //                 //GameStateManager.instance.InputHappened();
        //                 mover.mainEngine = true;
        //             }
        //             lastTapTime = Time.time;
        //         }
        //     }
        //     else if (Input.GetKey(KeyCode.S))
        //     {
        //         mover.mainEngine = false;
        //         if (Input.GetKeyDown(KeyCode.S))
        //         {
        //             mover.translation.z = -1;
        //             if ((Time.time - lastTapTime) < tapSpeed)
        //             {
        //                 //GameStateManager.instance.InputHappened();
        //                 retrograde = true;
        //                 mover.targetRotation = Quaternion.LookRotation(-(Vector3)body.RelitiveVelocity(body.bodyData.referenceBody), cameraTransform.up);
        //             }
        //             lastTapTime = Time.time;
        //         }
        //     }
        //     else
        //     {
        //         mover.translation.z = 0;
        //     }

        //     if (Input.GetKey(KeyCode.D))
        //     {
        //         mover.translation.x = 1;
        //     }
        //     else if (Input.GetKey(KeyCode.A))
        //     {
        //         mover.translation.x = -1;
        //     }
        //     else
        //     {
        //         mover.translation.x = 0;
        //     }

        //     if (Input.GetKey(KeyCode.R))
        //     {
        //         mover.translation.y = 1;
        //     }
        //     else if (Input.GetKey(KeyCode.F))
        //     {
        //         mover.translation.y = -1;
        //     }
        //     else
        //     {
        //         mover.translation.y = 0;
        //     }
        // }

        // public void LaunchMissile(GameObject missilePrefab)
        // {
        //     var missileBody = Instantiate(missilePrefab).GetComponent<Body>();
        //     var missileScript = missileBody.GetComponent<Missile>();

        //     PhysicsManager.Instance.AddBody(missileBody, (Vector3d)transform.TransformPoint(spawnPoint.localPosition), body.bodyData.velocity);
        //     missileBody.PhysicsMode(Body.PhysicsModes.Low);

        //     missileScript.launcherBody = body;

        //     missileScript.FindTarget();
        // }
    }
}
