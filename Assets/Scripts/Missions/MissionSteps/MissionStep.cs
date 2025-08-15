using UnityEngine;

namespace Decel
{
    public abstract class MissionStep : MonoBehaviour
    {
        public bool isFinished;
        public string status;
        public Mission mission;
        public int stepIndex;

        public void Initialize(Mission mission, int stepIndex)
        {
            this.mission = mission;
            this.stepIndex = stepIndex;
        }

        public void Finish()
        {
            if (!isFinished)
            {
                isFinished = true;
                EventsManager.Instance.AdvanceMission(mission);
                Destroy(gameObject);
            }
        }
    }
}
