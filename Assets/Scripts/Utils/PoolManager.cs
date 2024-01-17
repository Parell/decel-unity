using System.Collections.Generic;
using System.Collections.Concurrent;
using UnityEngine;

namespace Decel
{
    public static class PoolManager
    {
        public static Dictionary<GameObject, Pool> poolByPrefab = new Dictionary<GameObject, Pool>();       //used to find which pool belongs to which prefab
        public static Dictionary<GameObject, Pool> poolByGameObject = new Dictionary<GameObject, Pool>();   //used to find which pool a gameobject belongs to

        //Allocate (enable and init) a gameobject, if the pool doesnt exist, it will be created, if the pool is full, it will be extended
        public static GameObject Allocate(GameObject parent, GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (!poolByPrefab.ContainsKey(prefab))
            {
                poolByPrefab.Add(prefab, new Pool(parent, prefab, 5));
            }

            return poolByPrefab[prefab].Allocate(position, rotation);
        }

        //Deallocate (disable and cleanup) a gameobject, if the object doesnt belong to a pool, destroy is used instead
        public static void Deallocate(GameObject obj)
        {
            if (!poolByGameObject.ContainsKey(obj))
            {
                Object.Destroy(obj);
                return;
            }
            poolByGameObject[obj].Deallocate(obj);
        }

        //Deallocate every object from every pool, useful on scene changes
        public static void ClearAllPools()
        {
            foreach (KeyValuePair<GameObject, Pool> tuple in poolByGameObject)
            {
                Deallocate(tuple.Key);
            }
        }
    }

    public class Pool
    {
        public GameObject pooledPrefab;
        public int initSize;
        public List<GameObject> enabled = new List<GameObject>();
        public ConcurrentQueue<GameObject> disabled = new ConcurrentQueue<GameObject>();
        public GameObject parent;

        public Pool(GameObject poolParent, GameObject pooledPrefab, int initSize)
        {
            this.pooledPrefab = pooledPrefab;
            this.initSize = initSize;
            if (!poolParent)
            {
                parent = new GameObject(this.pooledPrefab.name);
            }
            else
            {
                parent = poolParent;
            }

            for (int i = 0; i <= this.initSize; i++)
            {
                var go = Object.Instantiate(this.pooledPrefab);
                disabled.Enqueue(go);
                go.transform.SetParent(parent.transform);
                go.SetActive(false);
                PoolManager.poolByGameObject.Add(go, this);
            }
        }

        public void Deallocate(GameObject obj)
        {
            obj.SendMessage("OnDeallocate", SendMessageOptions.DontRequireReceiver);
            obj.SetActive(false);
            enabled.Remove(obj);
            disabled.Enqueue(obj);
        }

        public GameObject Allocate(Vector3 position, Quaternion rotation)
        {
            GameObject obj;

            if (!disabled.TryDequeue(out obj))
            {
                obj = ExtendPool();
            }

            obj.SetActive(true);
            enabled.Add(obj);
            obj.transform.SetPositionAndRotation(position, rotation);
            obj.SendMessage("OnAllocate", SendMessageOptions.DontRequireReceiver);
            return obj;
        }

        private GameObject ExtendPool()
        {
            GameObject obj = Object.Instantiate(pooledPrefab);
            enabled.Add(obj);
            PoolManager.poolByGameObject.Add(obj, this);
            obj.transform.SetParent(parent.transform);

            return obj;
        }
    }

    public interface IPoolable
    {
        public abstract void OnAllocate();
        public abstract void OnDeallocate();
    }
}
