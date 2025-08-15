using UnityEngine;

namespace Decel
{
    public class MissionManager : MonoBehaviour
    {
        public static MissionManager Instance { get; private set; }

        private Mission[] missions;

        private void Start()
        {
            Instance = this;

            missions = FindObjectsOfType<Mission>();
            CheckIDs();
            LoadMissions();

            for (int i = 0; i < missions.Length; i++)
            {
                if (missions[i].missionState == MissionState.InProgress)
                {
                    missions[i].InstantiateMissionStep();
                }

                EventsManager.Instance.MissionStateChange(missions[i]);
            }
        }

        private void OnEnable()
        {
            EventsManager.Instance.onStartMission += StartMission;
            EventsManager.Instance.onAdvanceMission += AdvanceMission;
            EventsManager.Instance.onMissionStateChange += MissionStateChange;
        }

        private void OnDisable()
        {
            EventsManager.Instance.onStartMission -= StartMission;
            EventsManager.Instance.onAdvanceMission -= AdvanceMission;
            EventsManager.Instance.onMissionStateChange -= MissionStateChange;
        }

        private void Update()
        {
            for (int i = 0; i < missions.Length; i++)
            {
                if (missions[i].missionState == MissionState.CantStart && missions[i].PrerequisitesFinished()
                && (PhysicsManager.mainBody.rb.position - missions[i].transform.position).sqrMagnitude < (missions[i].missionStartDistance * missions[i].missionStartDistance))
                {
                    UpdateMissionState(missions[i], MissionState.InProgress);
                    missions[i].InstantiateMissionStep();
                }
            }
        }

        private void UpdateMissionState(Mission mission, MissionState missionState)
        {
            mission.missionState = missionState;
            EventsManager.Instance.MissionStateChange(mission);
        }

        private void MissionStateChange(Mission quest)
        {
            // only update the quest state if this point has the corresponding quest
            // if (quest.info.id.Equals(questId))
            // {
            //     currentQuestState = quest.state;
            //     questIcon.SetState(currentQuestState, startPoint, finishPoint);
            // }
        }

        private void StartMission(Mission mission)
        {
            mission.InstantiateMissionStep();
            UpdateMissionState(mission, MissionState.InProgress);
        }

        private void AdvanceMission(Mission mission)
        {
            // move on to the next step
            mission.stepIndex++;

            if (mission.StepExists())
            {
                // if there are more steps, instantiate the next one
                mission.InstantiateMissionStep();
            }
            else
            {
                // if there are no more steps, then we've finished all of them for this quest
                UpdateMissionState(mission, MissionState.Finished);
            }
        }

        private void CheckIDs()
        {
            for (int i = 0; i < missions.Length; i++)
            {
                for (int j = 0; j < missions.Length; j++)
                {
                    if (missions[i] == missions[j]) { continue; }

                    if (missions[i].missionID == missions[j].missionID)
                    {
                        Debug.LogError($"{missions[i].name} and {missions[j].name} have the same mission ID's");
                        break;
                    }
                }
            }
        }

        public void SaveMissions()
        {
            MissionData[] missionData = new MissionData[missions.Length];

            for (int i = 0; i < missions.Length; i++)
            {
                missionData[i] = new MissionData(missions[i].missionID, missions[i].missionState);
            }

            SavesManager.Instance.saveData.missionData = missionData;
        }

        private void LoadMissions()
        {
            MissionData[] missionData = SavesManager.Instance.saveData.missionData;

            if (missions.Length != missionData.Length)
            {
                Debug.Log("The number of missions in the scene is diffrent then mission data saved");
            }

            for (int i = 0; i < missions.Length; i++)
            {
                for (int j = 0; j < missionData.Length; j++)
                {
                    if (missions[i].missionID == missionData[j].missionID)
                    {
                        missions[i].missionState = missionData[j].missionState;
                        break;
                    }
                }
            }
        }
    }
}
