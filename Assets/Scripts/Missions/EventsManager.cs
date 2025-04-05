using System;
using UnityEngine;

namespace Decel
{
    [DefaultExecutionOrder(-100)]
    public class EventsManager : MonoBehaviour
    {
        public static EventsManager Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
        }

        public event Action<Mission> onStartMission;
        public void StartQuest(Mission quest)
        {
            if (onStartMission != null)
            {
                onStartMission(quest);
            }
        }

        public event Action<Mission> onAdvanceMission;
        public void AdvanceQuest(Mission quest)
        {
            if (onAdvanceMission != null)
            {
                onAdvanceMission(quest);
            }
        }

        public event Action<Mission> onMissionStateChange;
        public void MissionStateChange(Mission quest)
        {
            if (onMissionStateChange != null)
            {
                onMissionStateChange(quest);
            }
        }
    }
}
