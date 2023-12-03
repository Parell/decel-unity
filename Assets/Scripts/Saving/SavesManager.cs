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

        private void InitalizeSlots()
        {
            for (int i = 0; i < saveSlots.Length; i++)
            {
                saveSlots[i].index = i;
                if (FileManager.Exists("Data/saveslot_" + i + ".json"))
                {
                    var saveData = FileManager.Load<SaveData>("Data/saveslot_" + i + ".json");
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
            MenuManager.Instance.SaveLoadMenu(true);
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
            MenuManager.Instance.SaveLoadMenu(true);
            InitalizeSlots();
            foreach (var slot in saveSlots)
            {
                slot.button.onClick.RemoveAllListeners();
                slot.button.onClick.AddListener(slot.Save);
            }
        }

        public void NewGame()
        {
            saveData = new SaveData()
            {
                characterName = "NONAME",
                date = 1,
                //...
            };

            //MenuManager.Instance.NameCreator(true);
            MenuManager.Instance.Play();

            // Cutscene? plan out early dialogue
            // Have a character ask for name in dialouge
            // Dialogue call back to SetNameMenu()
            // Updates name in saveLoadHandler.saveData
        }
    }
}
