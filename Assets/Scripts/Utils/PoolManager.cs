using System.Collections.Generic;
using System.Collections.Concurrent;
using UnityEngine;

namespace Decel
{
    public static class PoolManager
    {
        public static Dictionary<GameObject, Pool> poolByPrefab = new Dictionary<GameObject, Pool>();
        public static Dictionary<GameObject, Pool> poolByGameObject = new Dictionary<GameObject, Pool>();

        public static GameObject Allocate(GameObject parent, GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (!poolByPrefab.ContainsKey(prefab))
            {
                poolByPrefab.Add(prefab, new Pool(parent, prefab, 5));
            }

            return poolByPrefab[prefab].Allocate(position, rotation);
        }

        public static GameObject Allocate(GameObject parent, GameObject prefab)
        {
            return Allocate(parent, prefab, Vector3.zero, Quaternion.identity);
        }

        public static void Deallocate(GameObject obj)
        {
            if (!poolByGameObject.ContainsKey(obj))
            {
                Object.Destroy(obj);
                return;
            }
            poolByGameObject[obj].Deallocate(obj);
        }

        public static void ClearAllPools()
        {
            List<GameObject> array = new List<GameObject>();
            foreach (var pool in poolByGameObject)
            {
                if (pool.Value.parent == null)
                {
                    array.Add(pool.Value.parent);
                    //poolByGameObject.Remove(pool.Key);
                }
                else
                {
                    Debug.Log(pool.Value.parent);
                }
            }

            for (int i = 0; i < array.Count; i++)
            {
                poolByGameObject.Remove(array[i]);
            }

            //poolByGameObject = new Dictionary<GameObject, Pool>();
            poolByPrefab = new Dictionary<GameObject, Pool>();
        }
    }

    public class Pool
    {
        public int initalSize;
        public GameObject parent;
        public GameObject pooledPrefab;
        public List<GameObject> enabledGameObjects = new List<GameObject>();
        public ConcurrentQueue<GameObject> disabledGameObjects = new ConcurrentQueue<GameObject>();

        public Pool(GameObject poolParent, GameObject pooledPrefab, int initalSize)
        {
            this.pooledPrefab = pooledPrefab;
            this.initalSize = initalSize;

            if (!poolParent) { parent = new GameObject(this.pooledPrefab.name); }
            else { parent = poolParent; }

            for (int i = 0; i <= this.initalSize; i++)
            {
                var gameObject = Object.Instantiate(this.pooledPrefab);
                disabledGameObjects.Enqueue(gameObject);
                gameObject.transform.SetParent(parent.transform);
                gameObject.SetActive(false);
                PoolManager.poolByGameObject.Add(gameObject, this);
            }
        }

        public void Deallocate(GameObject gameObject)
        {
            gameObject.SendMessage("OnDeallocate", SendMessageOptions.DontRequireReceiver);
            gameObject.SetActive(false);
            enabledGameObjects.Remove(gameObject);
            disabledGameObjects.Enqueue(gameObject);
        }

        public GameObject Allocate(Vector3 position, Quaternion rotation)
        {
            GameObject gameObject;

            if (!disabledGameObjects.TryDequeue(out gameObject)) { gameObject = ExtendPool(); }

            gameObject.SetActive(true);
            enabledGameObjects.Add(gameObject);
            gameObject.transform.SetPositionAndRotation(position, rotation);
            gameObject.SendMessage("OnAllocate", SendMessageOptions.DontRequireReceiver);
            return gameObject;
        }

        private GameObject ExtendPool()
        {
            GameObject gameObject = Object.Instantiate(pooledPrefab);
            enabledGameObjects.Add(gameObject);
            PoolManager.poolByGameObject.Add(gameObject, this);
            gameObject.transform.SetParent(parent.transform);
            return gameObject;
        }
    }

    public interface IPoolable
    {
        public abstract void OnAllocate();
        public abstract void OnDeallocate();
    }
}
