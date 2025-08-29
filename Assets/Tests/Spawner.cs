using UnityEngine;

namespace Decel
{
    public class Spawner : MonoBehaviour
    {
        [SerializeField] private SpawnData[] spawnData;
        [SerializeField] private int spawnedBodies;
        [SerializeField] private int maxSpawnedBodies;

        private void Update()
        {
            if (spawnedBodies < maxSpawnedBodies)
            {
                float value = Random.value;

                int i = 0;

                while (true)
                {
                    var sum = 0f;
                    for (int j = 0; j < spawnData.Length; j++)
                    {
                        sum += spawnData[j].probability;
                    }

                    var probability = spawnData[i].probability / sum;

                    if (value < probability) break;
                    value -= probability;
                    i++;
                }

                var spawnPosition = transform.position + Random.insideUnitSphere * 500;

                var body = Instantiate(spawnData[i].bodyToSpawn.gameObject, spawnPosition, Quaternion.identity).GetComponent<Body>();
                body.bodyData.velocity = PhysicsManager.mainBody.bodyData.velocity;
                body.bodyData.position = (Vector3d)spawnPosition;
                PhysicsManager.Instance.AddBody(body);

                spawnedBodies++;
            }
        }

        [System.Serializable]
        private class SpawnData
        {
            public Body bodyToSpawn;
            [Range(0, 1)]
            public float probability;
        }
    }
}
