using UnityEngine.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Decel
{
    public class SavesManager : MonoBehaviour
    {
        public static SavesManager Instance;
        [SerializeField] private Text titleText;
        [SerializeField] private SaveSlot[] saveSlots;
        [SerializeField] public SaveData saveData;
        private float timeAccumulator;

        private void Start()
        {
            Instance = this;
            saveSlots = GetComponentsInChildren<SaveSlot>(true);
            foreach (var slot in saveSlots)
            {
                slot.button = slot.GetComponent<Button>();
            }
            InitializeSlots();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void Update()
        {
            if (FadeManager.CurrentScene != 0 && FadeManager.CurrentScene != 1)
            {
                timeAccumulator += Time.unscaledDeltaTime;
                if (timeAccumulator >= 1)
                {
                    saveData.playTime++;
                    timeAccumulator = 0;
                }
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.buildIndex != 2 || PhysicsManager.Instance == null || PhysicsManager.mainBody == null)
            {
                return;
            }

            var points = FindObjectsOfType<SpawnSavePoint>(true);
            if (points == null || points.Length == 0)
            {
                Debug.LogWarning("No spawn save points found in the gameplay scene.");
                return;
            }

            SpawnSavePoint point = null;
            for (int i = 0; i < points.Length; i++)
            {
                if (points[i] != null && points[i].SpawnIndex == saveData.spawnIndex)
                {
                    point = points[i];
                    break;
                }
            }

            if (point == null)
            {
                point = points[0];
                Debug.LogWarning($"Spawn index {saveData.spawnIndex} was not found. Using spawn index {point.SpawnIndex}.");
            }

            var body = PhysicsManager.mainBody;
            var position = point.transform.position;
            var rotation = point.transform.rotation;
            body.bodyData.position = (Vector3d)position;
            body.rb.position = position;
            body.transform.SetPositionAndRotation(position, rotation);

            if (body.scaledTransform != null)
            {
                body.scaledTransform.SetPositionAndRotation(position * Constant.INVERSE_SCALE, rotation);
            }
        }

        public static string Path(int i)
        {
            return $"{Application.dataPath}/Data/SaveData{i}.json";
        }

        private void InitializeSlots()
        {
            for (int i = 0; i < saveSlots.Length; i++)
            {
                saveSlots[i].index = i;
                if (FileManager.Exists(Path(i)))
                {
                    var saveData = FileManager.Load<SaveData>(Path(i));
                    saveSlots[i].isEmpty = false;

                    var playTime = (saveData.playTime / 360).ToString("00") + "hr";

                    saveSlots[i].UpdateInfo(i, saveData.saveName, playTime);
                }
                else
                {
                    saveSlots[i].isEmpty = true;
                    saveSlots[i].UpdateInfo(i, default, default);
                }
            }
        }

        public void LoadGame()
        {
            titleText.text = "LOAD";
            MenuManager.Instance.SaveLoadScreen(true);
            InitializeSlots();
            foreach (var slot in saveSlots)
            {
                slot.button.onClick.RemoveAllListeners();
                slot.button.onClick.AddListener(slot.Load);
            }
        }

        public void SaveGame()
        {
            titleText.text = "SAVE";
            MenuManager.Instance.SaveLoadScreen(true);
            InitializeSlots();
            foreach (var slot in saveSlots)
            {
                slot.button.onClick.RemoveAllListeners();
                slot.button.onClick.AddListener(slot.Save);
            }
        }
    }
}
