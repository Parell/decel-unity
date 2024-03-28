using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Decel.UI
{
    public class HudManager : MonoBehaviour
    {
        [SerializeField] private Text velocityText;
        [SerializeField] private Text timeScaleText;
        [SerializeField] private Text referenceFrameText;
        [SerializeField] private Dropdown referenceFrameDropdown;
        [SerializeField] private CustomSlider healthSlider;
        [SerializeField] private CustomSlider fuelSlider;

        private void Update()
        {
            if (!PhysicsManager.Instance || !PredictionManager.Instance) { return; }

            timeScaleText.text = "TIME SCALE: " + PhysicsManager.timeScale.ToString("###0.0");

            var body = PhysicsManager.mainBody;
            var referenceBody = PredictionManager.Instance.referenceFrameBody;

            var velocity = (referenceBody.bodyData.velocity - body.bodyData.velocity).magnitude;

            if (velocity >= 1000)
            {
                velocityText.text = (velocity / 1000).ToString("###0.00 km/s");
            }
            else
            {
                velocityText.text = velocity.ToString("###0.00 m/s");
            }

            referenceFrameText.text = referenceBody.name.ToUpper();

            //TargetSelection();

            // if (Input.GetKey(KeyCode.Tab) && hudScreen.activeSelf)
            // {
            //     if (Cursor.visible == false)
            //     {
            //         CursorVisible(true);
            //         PhysicsManager.mainBody.TryGetComponent(out Vessel vessel);
            //         vessel.controlable = false;
            //     }
            // }

            // if (Input.GetKeyUp(KeyCode.Tab) && hudScreen.activeSelf)
            // {
            //     if (Cursor.visible == true)
            //     {
            //         CursorVisible(false);
            //         PhysicsManager.mainBody.TryGetComponent(out Vessel vessel);
            //         vessel.controlable = true;
            //     }
            // }
        }

        private void TargetSelection()
        {
            var bodies = PhysicsManager.bodies;

            var selectionData = new List<(string text, Body body)>();
            for (int i = 0; i < bodies.Count; i++)
            {
                if (i == 0)
                {
                    selectionData.Add(("NEAREST", FindNearestBody()));
                }

                if (PhysicsManager.bodies[i] == PhysicsManager.mainBody || PhysicsManager.bodyData[i].bodyType == BodyType.Bullet
            || PhysicsManager.bodyData[i].bodyType == BodyType.Missile) { continue; }

                selectionData.Add((bodies[i].name.ToUpper(), bodies[i]));
            }

            var dropdownData = new List<Dropdown.OptionData>();
            for (int j = 0; j < selectionData.Count; j++)
            {
                dropdownData.Add(new Dropdown.OptionData(selectionData[j].text));
            }
            referenceFrameDropdown.options = dropdownData;

            if (PredictionManager.Instance.referenceFrameBody == null)
            {
                referenceFrameDropdown.value = 0; // Nearest
            }

            PredictionManager.Instance.referenceFrameBody = bodies[bodies.IndexOf(selectionData[referenceFrameDropdown.value].body)];
        }

        public Body FindNearestBody()
        {
            var mainBody = PhysicsManager.mainBody;
            Body nearestBody = null;
            var lowestDistance = Mathf.Infinity;
            for (int i = 0; i < PhysicsManager.bodies.Count; i++)
            {
                var body = PhysicsManager.bodies[i];

                if (PhysicsManager.bodies[i] == PhysicsManager.mainBody || PhysicsManager.bodyData[i].bodyType == BodyType.Bullet
            || PhysicsManager.bodyData[i].bodyType == BodyType.Missile) { continue; }

                if (PhysicsManager.distances[i] < lowestDistance)
                {
                    lowestDistance = (mainBody.rigidbody.position - body.rigidbody.position).magnitude;
                    nearestBody = body;
                }
            }
            return nearestBody;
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
