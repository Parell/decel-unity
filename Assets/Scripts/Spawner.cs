using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    public class Spawner : MonoBehaviour
    {
        [TextArea]
        public string todo = "Specify zones and spawn stuff to meet contraints of the zones";
        // public Body mainBody;
        // public List<GameObject> vessels;
        // public float spawnTimeReset = 1;
        // public List<GameObject> spawnedVessels;
        // private float spawnTime;

        // private void Start()
        // {
        //     spawnTime = spawnTimeReset;
        // }

        // private void Update()
        // {
        //     if (mainBody == null)
        //     {
        //         mainBody = PhysicsManager.mainBody;
        //         return;
        //     }

        //     if (spawnTime <= 0)
        //     {
        //         SpawnRandomVessel();

        //         spawnTime = spawnTimeReset;
        //     }

        //     spawnTime -= Time.deltaTime;
        // }

        // private void SpawnRandomVessel()
        // {
        //     var randomVessel = Random.Range(0, vessels.Count);
        // }
    }
}
