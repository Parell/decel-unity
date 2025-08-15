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
        public void StartMission(Mission mission)
        {
            if (onStartMission != null)
            {
                onStartMission(mission);
            }
        }

        public event Action<Mission> onAdvanceMission;
        public void AdvanceMission(Mission mission)
        {
            if (onAdvanceMission != null)
            {
                onAdvanceMission(mission);
            }
        }

        public event Action<Mission> onMissionStateChange;
        public void MissionStateChange(Mission mission)
        {
            if (onMissionStateChange != null)
            {
                onMissionStateChange(mission);
            }
        }
    }
}
