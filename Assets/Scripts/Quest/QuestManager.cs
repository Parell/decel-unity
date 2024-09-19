using UnityEngine;

namespace Decel
{
    public class QuestManager : MonoBehaviour
    {
        public static QuestManager Instance { get; private set; }

        private Quest[] quests;

        private void Start()
        {
            Instance = this;

            quests = FindObjectsOfType<Quest>();
            CheckIDs();
            LoadQuests();

            for (int i = 0; i < quests.Length; i++)
            {
                if (quests[i].questState == QuestState.InProgress)
                {
                    quests[i].InstantiateQuestStep();
                }

                EventsManager.Instance.QuestStateChange(quests[i]);
            }
        }

        private void OnEnable()
        {
            EventsManager.Instance.onStartQuest += StartQuest;
            EventsManager.Instance.onAdvanceQuest += AdvanceQuest;
            EventsManager.Instance.onQuestStateChange += QuestStateChange;
        }

        private void OnDisable()
        {
            EventsManager.Instance.onStartQuest -= StartQuest;
            EventsManager.Instance.onAdvanceQuest -= AdvanceQuest;
            EventsManager.Instance.onQuestStateChange -= QuestStateChange;
        }

        private void OnApplicationQuit()
        {
            SaveQuests();
        }

        private void Update()
        {
            for (int i = 0; i < quests.Length; i++)
            {
                if (quests[i].questState == QuestState.CantStart && quests[i].PrerequisitesFinished())
                {
                    UpdateQuestState(quests[i], QuestState.InProgress);
                    quests[i].InstantiateQuestStep();
                }
            }
        }

        private void UpdateQuestState(Quest quest, QuestState questState)
        {
            quest.questState = questState;
            EventsManager.Instance.QuestStateChange(quest);
        }

        private void QuestStateChange(Quest quest)
        {
            // only update the quest state if this point has the corresponding quest
            // if (quest.info.id.Equals(questId))
            // {
            //     currentQuestState = quest.state;
            //     questIcon.SetState(currentQuestState, startPoint, finishPoint);
            // }
        }

        private void StartQuest(Quest quest)
        {
            quest.InstantiateQuestStep();
            UpdateQuestState(quest, QuestState.InProgress);
        }

        private void AdvanceQuest(Quest quest)
        {
            // move on to the next step
            quest.stepIndex++;

            if (quest.StepExists())
            {
                // if there are more steps, instantiate the next one
                quest.InstantiateQuestStep();
            }
            else
            {
                // if there are no more steps, then we've finished all of them for this quest
                UpdateQuestState(quest, QuestState.Finished);
            }
        }

        private void CheckIDs()
        {
            for (int i = 0; i < quests.Length; i++)
            {
                for (int j = 0; j < quests.Length; j++)
                {
                    if (quests[i] == quests[j]) { continue; }

                    if (quests[i].questID == quests[j].questID)
                    {
                        Debug.LogError($"{quests[i].name} and {quests[j].name} have the same quest ID's");
                        break;
                    }
                }
            }
        }

        public void SaveQuests()
        {
            QuestData[] questData = new QuestData[quests.Length];

            for (int i = 0; i < quests.Length; i++)
            {
                questData[i] = new QuestData(quests[i].questID, quests[i].questState);
            }

            SavesManager.Instance.saveData.questData = questData;
        }

        private void LoadQuests()
        {
            var questData = SavesManager.Instance.saveData.questData;

            if (quests.Length != questData.Length)
            {
                Debug.Log("The number of quests in the scene is diffrent then quest data saved");
            }

            for (int i = 0; i < quests.Length; i++)
            {
                for (int j = 0; j < questData.Length; j++)
                {
                    if (quests[i].questID == questData[j].questID)
                    {
                        quests[i].questState = questData[j].questState;
                        break;
                    }
                }
            }
        }
    }
}
