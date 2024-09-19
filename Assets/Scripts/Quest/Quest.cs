using UnityEngine;

namespace Decel
{
    public class Quest : MonoBehaviour
    {
        public int questID;
        public QuestState questState;
        public Quest[] prerequisites;
        public QuestStep[] questSteps;
        public int stepIndex;

        public bool PrerequisitesFinished()
        {
            for (int i = 0; i < prerequisites.Length; i++)
            {
                if (prerequisites[i].questState != QuestState.Finished)
                {
                    return false;
                }
            }

            return true;
        }

        private QuestStep GetQuestStepPrefab()
        {
            if (stepIndex < questSteps.Length)
            {
                return questSteps[stepIndex];
            }

            Debug.Log("Step index is more then length of quest steps, step does not exsist.");
            return null;
        }

        public bool StepExists()
        {
            return stepIndex < questSteps.Length;
        }

        public void InstantiateQuestStep()
        {
            var prefab = GetQuestStepPrefab();

            if (prefab != null)
            {
                Instantiate(prefab, transform).Initialize(this, stepIndex);
            }
        }

        // QuestManager should check if there are any repeat ID's

        // QuestManager should get all Quest's and load there data from a json file and update Quests
        // The QuestManager should Spawn in all QuestSteps

        // QuestStep should update there quest parent in the scene when there state changes
        // When a Quest is updated then the QuestManager should check if the quest is complete
        // If the Quest is complete then the Quest should be deactivated.
        // If a QuestStep is complete then it should be destroyed on Quest completion.

        // Quest should never be deleted but reset, so that missions can be played again.

        // No support for mid-quest saving. 

        public string GetFullStatusText()
        {
            string fullStatus = "";

            if (questState == QuestState.CantStart)
            {
                fullStatus = "Requirements are not yet met to start this quest.";
            }
            // else if (questState == QuestState.InProgress)
            // {
            //     fullStatus = "This quest can be started!";
            // }
            else
            {
                // // display all previous quests with strikethroughs
                // for (int i = 0; i < currentQuestStepIndex; i++)
                // {
                //     fullStatus += "<s>" + questStepStates[i].status + "</s>\n";
                // }
                // // display the current step, if it exists
                // if (CurrentStepExists())
                // {
                //     fullStatus += questStepStates[currentQuestStepIndex].status;
                // }
                // // when the quest is completed or turned in
                // if (state == QuestState.CAN_FINISH)
                // {
                //     fullStatus += "The quest is ready to be turned in.";
                // }
                // else if (state == QuestState.FINISHED)
                // {
                //     fullStatus += "The quest has been completed!";
                // }
            }

            return fullStatus;
        }
    }

    [System.Serializable]
    public class QuestData
    {
        public int questID;
        public QuestState questState; // If not finished then load that quest

        public QuestData(int questID, QuestState questState)
        {
            this.questID = questID;
            this.questState = questState;
        }
    }

    public enum QuestState
    {
        CantStart, InProgress, Finished
    }
}
