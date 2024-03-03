using UnityEngine;

namespace Decel
{
    public class TestLauncher : MonoBehaviour
    {
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private GameObject missilePrefab;
        private Body body;
        public float timer;
        public float interval;

        private void Start()
        {
            body = GetComponent<Body>();
        }

        private void Update()
        {
            if (timer > interval)
            {
                LaunchMissile(missilePrefab);
                timer = 0;
            }

            timer += Time.deltaTime;
        }

        public void LaunchMissile(GameObject missilePrefab)
        {
            var missileBody = Instantiate(missilePrefab).GetComponent<Body>();

            PhysicsManager.Instance.AddBody(missileBody);
            missileBody.bodyData.position = (Vector3d)transform.TransformPoint(spawnPoint.localPosition);
            missileBody.bodyData.velocity = body.bodyData.velocity;
            missileBody.Collision(true);

            var missileScript = missileBody.GetComponent<Missile>();
            missileScript.launcherBody = body;
            missileScript.FindTarget();
        }
    }
}
