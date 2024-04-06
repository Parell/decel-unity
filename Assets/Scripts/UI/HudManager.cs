using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Decel.UI
{
    public class HudManager : MonoBehaviour
    {
        [SerializeField] private Text velocityText;
        [SerializeField] private Text velocityAxisText;
        [SerializeField] private Text timeScaleText;
        [SerializeField] private Text referenceFrameText;
        private int referenceFrameValue;
        private List<(string text, Body body)> frameSelectionData;

        private void Update()
        {
            if (!PhysicsManager.Instance || !PredictionManager.Instance) { return; }

            timeScaleText.text = "TIME SCALE " + PhysicsManager.timeScale.ToString("###0.0");

            var body = PhysicsManager.mainBody;
            var referenceBody = PredictionManager.Instance.referenceFrameBody;

            var velocity = (referenceBody.rigidbody.velocity - body.rigidbody.velocity).magnitude;

            if (velocity >= 1000)
            {
                velocityText.text = (velocity / 1000).ToString("###0.00 km/s");
            }
            else
            {
                velocityText.text = velocity.ToString("###0.00 m/s");
            }


            TargetSelection();

            var delta = 0f;
            if (Input.GetKey(KeyCode.LeftAlt))
            {
                delta = Input.mouseScrollDelta.y;
            }

            referenceFrameValue = Mathf.Clamp(referenceFrameValue += (int)delta, 0, frameSelectionData.Count - 1);
            referenceFrameText.text = frameSelectionData[referenceFrameValue].text.ToUpper();
        }

        private void TargetSelection()
        {
            var bodies = PhysicsManager.bodies;

            frameSelectionData = new List<(string text, Body body)>();

            for (int i = 0; i < bodies.Count; i++)
            {
                if (bodies[i] == PhysicsManager.mainBody || bodies[i].bodyData.type != BodyType.Celestial) { continue; }

                frameSelectionData.Add((bodies[i].name.ToUpper(), bodies[i]));
            }

            if (PredictionManager.Instance.referenceFrameBody == null)
            {
                referenceFrameValue = 0;
            }

            PredictionManager.Instance.referenceFrameBody = bodies[bodies.IndexOf(frameSelectionData[referenceFrameValue].body)];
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
