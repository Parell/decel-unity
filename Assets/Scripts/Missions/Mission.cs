using UnityEngine;

namespace Decel
{
    public class Mission : MonoBehaviour
    {
        public int missionID;
        [SerializeField] private bool showStartDistance;
        public float missionStartDistance;
        public float missionUnloadDistance;
        public MissionState missionState;
        public Mission[] prerequisites;
        public MissionStep[] missionSteps;
        public int stepIndex;

#if UNITY_EDITOR
        private void OnValidate()
        {
            missionStartDistance = Mathf.Max(0f, missionStartDistance);
            missionUnloadDistance = Mathf.Max(missionStartDistance, missionUnloadDistance);
        }

        private void OnDrawGizmos()
        {
            if (showStartDistance)
            {
                Gizmos.color = new Color(1, 1f, 1f, 0.5f);
                Gizmos.DrawSphere(transform.position, missionStartDistance);

                float unloadDistance = Mathf.Max(missionStartDistance, missionUnloadDistance);
                if (unloadDistance > missionStartDistance)
                {
                    Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.25f);
                    Gizmos.DrawSphere(transform.position, unloadDistance);
                }
            }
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
            else if (missionState == MissionState.InProgress)
            {
                // display all previous quests with strikethroughs
                for (int i = 0; i < stepIndex; i++)
                {
                    fullStatus += "<s>" + missionSteps[i].status + "</s>\n";
                }
                // display the current step, if it exists
                if (StepExists())
                {
                    fullStatus += missionSteps[stepIndex].status;
                }
                // when the quest is completed or turned in
            }
            else if (missionState == MissionState.Finished)
            {
                fullStatus += "The quest has been completed!";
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
