using UnityEngine;
using UnityEngine.UI;

namespace Decel.UI
{
    public class MapManager : MonoBehaviour
    {
        public static MapManager Instance;
        [SerializeField] private Text timeScaleText;

        // Draw indicators at points on plot data, velocity, altitude, TOI, closest approch distance

        private void Start()
        {
            Instance = this;
        }

        private void Update()
        {
            if (!PhysicsManager.Instance) { return; }

            timeScaleText.text = "TIME SCALE: " + PhysicsManager.timeScale.ToString("###0.0");
        }

        public void TrajectoryLines(bool state)
        {
            // var travectoryLines = FindObjectsOfType<TrajectoryLine>();
            // foreach (var travectoryLine in travectoryLines)
            // {
            //    travectoryLine.visable = state;
            // }
        }
    }
}