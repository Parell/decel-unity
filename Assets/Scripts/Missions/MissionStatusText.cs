using UnityEngine;
using UnityEngine.UI;

namespace Decel
{
    public class MissionStatusText : MonoBehaviour
    {
        [SerializeField] private Text statusText;

        private void Start()
        {
            if (EventsManager.Instance)
            {
                EventsManager.Instance.onMissionStateChange += UpdateMissionStatus;
            }
        }

        private void UpdateMissionStatus(Mission mission)
        {
            statusText.text = mission.GetFullStatusText();
        }
    }
}