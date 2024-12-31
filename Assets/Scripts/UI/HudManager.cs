using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Decel
{
    public class HudManager : MonoBehaviour
    {
        [SerializeField] private int refreshRate = 2;
        [SerializeField] private Text velocityText;
        [SerializeField] private Text timeScaleText;
        [SerializeField] private Text referenceFrameText;
        [SerializeField] private Text healthText;
        [SerializeField] private Slider temperatureSlider;
        private int referenceFrameValue;
        private List<(string text, Body body)> referenceFrames;
        private Vessel vessel;
        private Body mainBody;

        private void Update()
        {
            if (Time.frameCount % refreshRate == 0)
            {
                if (!PhysicsManager.Instance || !PredictionManager.Instance) { return; }

                mainBody = PhysicsManager.mainBody;
                if (vessel == null)
                {
                    vessel = mainBody.GetComponent<Vessel>();
                }

                healthText.text = vessel.Health + "/" + vessel.MaxHealth;

                temperatureSlider.maxValue = vessel.maxTemperature;
                temperatureSlider.value = vessel.temperature;

                var velocity = (PredictionManager.Instance.referenceFrameBody.bodyData.velocity - mainBody.bodyData.velocity).magnitude;

                timeScaleText.text = "TIME SCALE " + PhysicsManager.timeScale.ToString("###0.0");

                if (velocity >= 1000) { velocityText.text = (velocity / 1000).ToString("###0.00 km/s"); }
                else { velocityText.text = velocity.ToString("###0.0 m/s"); }

                UpdateSelections();

                int delta = 0;
                if (Input.GetKey(KeyCode.LeftAlt))
                {
                    delta = (int)Input.mouseScrollDelta.y;
                }

                referenceFrameValue = Mathf.Clamp(referenceFrameValue += delta, 0, referenceFrames.Count - 1);
                referenceFrameText.text = referenceFrames[referenceFrameValue].text.ToUpper();
            }
        }

        private void UpdateSelections()
        {
            var bodies = PhysicsManager.bodies;

            referenceFrames = new List<(string text, Body body)>();

            for (int i = 0; i < bodies.Count; i++)
            {
                if (bodies[i] == mainBody || bodies[i].bodyData.type != BodyType.Celestial) { continue; }

                referenceFrames.Add((bodies[i].name.ToUpper(), bodies[i]));
            }

            if (PredictionManager.Instance.referenceFrameBody == null) { referenceFrameValue = 0; }

            PredictionManager.Instance.referenceFrameBody = bodies[bodies.IndexOf(referenceFrames[referenceFrameValue].body)];
        }
    }
}
