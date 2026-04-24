using UnityEngine;

namespace Decel
{
    [RequireComponent(typeof(Collider))]
    public class SpawnSavePoint : MonoBehaviour
    {
        [SerializeField] private int spawnIndex;
        private Collider trigger;
        private bool ignoreNextEnter;

        public int SpawnIndex
        {
            get { return spawnIndex; }
        }

        private void Awake()
        {
            trigger = GetComponent<Collider>();
            trigger.isTrigger = true;
        }

        private void Start()
        {
            var body = PhysicsManager.mainBody;
            ignoreNextEnter = body != null && trigger.ClosestPoint(body.transform.position) == body.transform.position;
        }

        private void OnTriggerEnter(Collider other)
        {
            var body = other.GetComponentInParent<Body>();
            if (PhysicsManager.Instance == null || body == null || body != PhysicsManager.mainBody || SavesManager.Instance == null || MenuManager.Instance == null)
            {
                return;
            }

            SavesManager.Instance.saveData.spawnIndex = spawnIndex;
            if (ignoreNextEnter)
            {
                ignoreNextEnter = false;
                return;
            }

            SavesManager.Instance.SaveGame();
        }

        private void OnTriggerExit(Collider other)
        {
            var body = other.GetComponentInParent<Body>();
            if (PhysicsManager.Instance == null || body == null || body != PhysicsManager.mainBody || MenuManager.Instance == null)
            {
                return;
            }

            MenuManager.Instance.SaveLoadScreen(false);
        }
    }
}
