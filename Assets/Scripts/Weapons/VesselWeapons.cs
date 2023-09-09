using UnityEngine;

namespace Decel
{
    public class VesselWeapons : MonoBehaviour
    {
        [SerializeField] private Body target;
        [SerializeField] private Transform spawnPosition;
        [SerializeField] private GameObject interceptMissilePrefab;
        private Body body;

        private void Start()
        {
            body = GetComponent<Body>();
        }

        private void Update()
        {
            if (Input.GetKeyUp(KeyCode.Space))
            {
                LaunchMissile(interceptMissilePrefab);
            }
        }

        public void LaunchMissile(GameObject missilePrefab)
        {
            var missileBody = Instantiate(missilePrefab).GetComponent<Body>();
            var missileScript = missileBody.GetComponent<Missile>();

            PhysicsManager.instance.AddBody(missileBody, (Vector3d)transform.TransformPoint(spawnPosition.localPosition), body.bodyData.velocity);
            missileBody.LowPhysics(true);

            missileScript.launcherBody = body;

            missileScript.FindTarget();
        }
    }
}
