using UnityEngine;

namespace Decel
{
    public class TestMissileLaunch : MonoBehaviour
    {
        [SerializeField] private Body target;
        [SerializeField] private Transform spawnPosition;
        [SerializeField] private GameObject missilePrefab;
        [SerializeField] private float spawnInterval;
        [SerializeField] private float spawnTimer;

        private void Start()
        {
            spawnTimer = spawnInterval;

        }

        private void Update()
        {
            spawnTimer -= Time.deltaTime;
            if (spawnTimer < 0)
            {
                spawnTimer = spawnInterval;

                LaunchMissile(missilePrefab);
            }
        }

        public void LaunchMissile(GameObject missilePrefab)
        {
            var missileBody = Instantiate(missilePrefab).GetComponent<Body>();
            var missileScript = missileBody.GetComponent<Missile>();

            PhysicsManager.instance.AddBody(missileBody, (Vector3d)spawnPosition.position, target.bodyData.velocity);
            missileBody.LowPhysics(true);

            missileScript.launcherBody = null;

            missileScript.FindTarget();
        }
    }
}
