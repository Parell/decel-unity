using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Decel
{
    public class SavesManager : MonoBehaviour
    {
        public static SavesManager Instance;
        [SerializeField] private Text titleText;
        [SerializeField] private SaveSlot[] saveSlots;
        [SerializeField] public SaveData saveData;

        private void Start()
        {
            Instance = this;
            saveSlots = GetComponentsInChildren<SaveSlot>(true);
            foreach (var slot in saveSlots)
            {
                slot.button = slot.GetComponent<Button>();
            }
            InitalizeSlots();
        }

        public static string Path(int i)
        {
            return $"{Application.dataPath}/Data/save{i}.json";
        }

        private void InitalizeSlots()
        {
            for (int i = 0; i < saveSlots.Length; i++)
            {
                saveSlots[i].index = i;
                if (FileManager.Exists(Path(i)))
                {
                    var saveData = FileManager.Load<SaveData>(Path(i));
                    saveSlots[i].isEmpty = false;

                    var date = saveData.date.ToString();
                    var playTime = saveData.time.ToString();

                    saveSlots[i].UpdateInfo(i, date, saveData.characterName, playTime);
                }
                else
                {
                    saveSlots[i].isEmpty = true;
                    saveSlots[i].UpdateInfo(i, default, default, default);
                }
            }
        }

        public void LoadGame()
        {
            titleText.text = "LOAD";
            MenuManager.Instance.SavesMenu(true);
            InitalizeSlots();
            foreach (var slot in saveSlots)
            {
                slot.button.onClick.RemoveAllListeners();
                slot.button.onClick.AddListener(slot.Load);
            }
        }

        public void SaveGame()
        {
            titleText.text = "SAVE";
            MenuManager.Instance.SavesMenu(true);
            InitalizeSlots();
            foreach (var slot in saveSlots)
            {
                slot.button.onClick.RemoveAllListeners();
                slot.button.onClick.AddListener(slot.Save);
            }
        }
    }
}
