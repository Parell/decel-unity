using UnityEngine;

namespace Decel
{
    public class Mission : MonoBehaviour
    {
        public int missionID;
        public float missionStartDistance;
        public MissionState missionState;
        public Mission[] prerequisites;
        public MissionStep[] missionSteps;
        public int stepIndex;

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0, 1f, 0f, 0.5f);
            Gizmos.DrawSphere(transform.position, missionStartDistance);
        }
#endif

        public bool PrerequisitesFinished()
        {
            for (int i = 0; i < prerequisites.Length; i++)
            {
                if (prerequisites[i].missionState != MissionState.Finished)
                {
                    return false;
                }
            }

            return true;
        }

        private MissionStep GetQuestStepPrefab()
        {
            if (stepIndex < missionSteps.Length)
            {
                return missionSteps[stepIndex];
            }

            Debug.Log("Step index is more then length of quest steps, step does not exsist.");
            return null;
        }

        public bool StepExists()
        {
            return stepIndex < missionSteps.Length;
        }

        public void InstantiateMissionStep()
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

            if (missionState == MissionState.CantStart)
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
    public class MissionData
    {
        public int missionID;
        public MissionState missionState; // If not finished then load that mission

        public MissionData(int missionID, MissionState missionState)
        {
            this.missionID = missionID;
            this.missionState = missionState;
        }
    }

    public enum MissionState
    {
        CantStart, InProgress, Finished
    }
}
