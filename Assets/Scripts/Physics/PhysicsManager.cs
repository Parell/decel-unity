using UnityEngine;

namespace Decel
{
    public class PhysicsManager : MonoBehaviour
    {
        public static PhysicsManager Instance { get; private set; }
        [SerializeField] private Body mainBody;

        private void Awake()
        {
            Instance = this;
        }

        //         public static PhysicsManager instance;
        // [SerializeField] private Body centralBody;
        // public double time = 0d;
        // public int timeScale = 1;
        // public double loosyTimeScale = 1d;
        // private List<bool> timeSkipResponses = new List<bool>();

        // public void Start()
        // {
        //     Instance = this;
        // }

        // public void FixedUpdate()
        // {
        //     for (int i = 0; i < timeScale; i++)
        //     {
        //         time += loosyTimeScale * Time.fixedDeltaTime;
        //     }
        // }

        // private void Update()
        // {
        //     if (Input.GetKeyUp(KeyCode.Space))
        //     {
        //         RequestTimeSkip(time + 50);
        //     }
        // }

        // #region Time Skip
        // private void RequestTimeSkip(double timeToSkipTo)
        // {
        //     timeSkipResponses.Clear();
        //     CmdSendTimeSkipRequest(timeToSkipTo);
        // }

        // [Command(requiresAuthority = false)]
        // private void CmdSendTimeSkipRequest(double timeToSkipTo)
        // {
        //     RpcReceiveTimeSkipRequest(timeToSkipTo);
        // }

        // [ClientRpc]
        // private void RpcReceiveTimeSkipRequest(double timeToSkipTo)
        // {
        //     TimeSkipPrompt.instance.timeSkipPrompt.SetActive(true);
        //     TimeSkipPrompt.instance.RequestTimeSkipPrompt(timeToSkipTo);
        // }

        // [Command(requiresAuthority = false)]
        // public void CmdSendTimeSkipResponse(bool clientResponse)
        // {
        //     if (clientResponse == false)
        //     {
        //         RpcSendCancelTimeSkip();
        //     }
        //     else
        //     {
        //         timeSkipResponses.Add(clientResponse);
        //         if (timeSkipResponses.Count != NetworkServer.connections.Count) { return; }

        //         var response = true;
        //         for (int i = 0; i < timeSkipResponses.Count; i++)
        //         {
        //             if (clientResponse == true) { response = true; }
        //             else { response = false; }
        //         }

        //         if (response == true)
        //         {
        //             RpcSendExexuteTimeSkip();
        //         }
        //     }
        // }

        // [ClientRpc]
        // private void RpcSendCancelTimeSkip()
        // {
        //     TimeSkipPrompt.instance.timeSkipPrompt.SetActive(false);
        //     Debug.Log("Cancel");
        // }

        // [ClientRpc]
        // private void RpcSendExexuteTimeSkip()
        // {
        //     time = 0;
        //     Debug.Log("Execute");
        // }
        // #endregion

        // public static Body CentralBody
        // {
        //     get
        //     {
        //         if (instance.centralBody == null)
        //         {
        //             Debug.Log("Missing central body");
        //             instance.centralBody = NetworkClient.localPlayer.GetComponent<Body>();
        //             return null;
        //         }
        //         return instance.centralBody;
        //     }
        //     set { instance.centralBody = value; }
        // }

        private void FixedUpdate()
        {
            float fixedDeltaTime = Time.fixedDeltaTime;
            Physics.Simulate(fixedDeltaTime);
            Simulate(fixedDeltaTime);
        }

        public void Simulate(float fixedDeltaTime)
        {

        }

        //sync physics simulation time to host / server and messure error and resync if over threshold

        //handle time skip prompt and time skip request

        //handle time syncing

        //handle true position syncing between clients and interpelation and telaportation based on ping

        private void ManagePhysicsRange()
        {
            //if planet, high physics
            //if body not in range high physics
            //else low physics and if on ground and stopped then lock position

            //physics level diecides network position quality, if gun rotations are updated basically network lod.
        }

        // public static Bounds FindBounds(GameObject parentObject)
        // {
        //     List<MeshFilter> meshs = new List<MeshFilter>();
        //     meshs.AddRange(parentObject.GetComponentsInChildren<MeshFilter>());

        //     Debug.Log(meshs.Count);

        //     Bounds finalBounds = new Bounds();
        //     for (int i = 0; i < meshs.Count; i++)
        //     {
        //         var meshTransform = meshs[i].transform;
        //         var bounds = meshs[i].mesh.bounds;
        //         var size = bounds.size;
        //         size.x *= meshTransform.localScale.x;
        //         size.y *= meshTransform.localScale.y;
        //         size.z *= meshTransform.localScale.z;
        //         bounds.size = size + 2 * meshTransform.localPosition;
        //         finalBounds.Encapsulate(bounds);
        //     }
        //     Debug.Log(finalBounds.size);
        //     Debug.Log(finalBounds.extents);
        //     Debug.Log(finalBounds.center);
        //     return finalBounds;
        // }

        // match types: 1v1 duel

        // test connection

        // get spawn locations

        // get player ids

        // put objects in and out of low physics range

        // end game

        // manage time scale, check if player is manuvering (mouse triger, turning or in map screen) if so then stop time else if someone time warps and your not manuvering and not near a vessel time speeds up slowly to 2 times then 4...
        // lossy time scale is used to catch up players that are slightly behind "time scale initiator."

        // time scale initiator is the games true time.

        // public static GameStateManager instance;
        // [SerializeField] private double minPhysicsRange = 1000;
        // [SerializeField] private double distanceToNearestBody;
        // [SerializeField] private float lastResponseTime;
        // [SerializeField] private float responseMinTime = 10f;
        // [SerializeField] private bool missileInScene;

        // private void Start()
        // {
        //     instance = this;
        // }

        // public void InputHappened()
        // {
        //     lastResponseTime = 0f;

        //     if (missileInScene == false && PhysicsManager.MainBody.physicsMode == Body.PhysicsModes.High)
        //     {
        //         StartCoroutine(ToLowPhysics(true));
        //     }
        // }

        // private void FixedUpdate()
        // {
        //     Body closestBody = Body.ClosestBody(PhysicsManager.MainBody);
        //     distanceToNearestBody = Body.RaycastDistance(PhysicsManager.MainBody, closestBody);

        //     lastResponseTime += Time.deltaTime;

        //     missileInScene = FindObjectOfType<Missile>() != null ? true : false;

        //     if (missileInScene == true && PhysicsManager.MainBody.physicsMode == Body.PhysicsModes.High)
        //     {
        //         StartCoroutine(ToLowPhysics(true));
        //     }

        //     if (lastResponseTime > responseMinTime && PhysicsManager.MainBody.physicsMode == Body.PhysicsModes.Low
        //         && distanceToNearestBody > minPhysicsRange && missileInScene == false)
        //     {
        //         StartCoroutine(ToLowPhysics(false));
        //     }

        //     if (distanceToNearestBody < minPhysicsRange && PhysicsManager.MainBody.physicsMode == Body.PhysicsModes.High && missileInScene == false)
        //     {
        //         StartCoroutine(ToLowPhysics(true));
        //     }
        // }

        // public IEnumerator ToLowPhysics(bool state)
        // {
        //     yield return new WaitForFixedUpdate();

        //     if (state == true)
        //     {
        //         PhysicsManager.TimeScale = 1;

        //         foreach (Body body in PhysicsManager.Bodies)
        //         {
        //             body.PhysicsMode(Body.PhysicsModes.Low);
        //         }
        //     }
        //     else
        //     {
        //         foreach (Body body in PhysicsManager.Bodies)
        //         {
        //             body.PhysicsMode(Body.PhysicsModes.High);
        //         }
        //     }
        // }

        public static Body MainBody
        {
            get
            {
                return Instance.mainBody;
            }
            set
            {
                Instance.mainBody = value;
            }
        }
    }
}