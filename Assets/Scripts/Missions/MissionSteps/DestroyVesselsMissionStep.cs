using UnityEngine;

namespace Decel
{
    public class DestroyVesselsMissionStep : MissionStep
    {
        [SerializeField] private GameObject[] vesselsToSpawn;
        [SerializeField] private Vessel[] vessels;

        private void Start()
        {
            vessels = new Vessel[vesselsToSpawn.Length];
            for (int i = 0; i < vesselsToSpawn.Length; i++)
            {
                vessels[i] = PoolManager.Allocate(null, vesselsToSpawn[i], transform.position, Random.rotation, false).GetComponent<Vessel>();
                if (vessels[i] != null)
                {
                    vessels[i].control = false;
                }
                //vessels[i].body.bodyData.position = default;
                //vessels[i].body.bodyData.velocity = default;
                //PhysicsManager.Instance.AddBody(vessels[i].body);
            }
        }

        private void Update()
        {
            int count = 0;
            for (int j = 0; j < vessels.Length; j++)
            {
                // if (vessels[j].Health <= 0)
                // {
                //     count++;
                // }
            }

            if (vessels.Length == count)
            {
                Finish();
            }
        }
    }
}
