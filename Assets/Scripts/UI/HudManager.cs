using UnityEngine;
using UnityEngine.UI;

namespace Decel.UI
{
    public class HudManager : MonoBehaviour
    {
        [SerializeField] private Text referenceFrameText;
        [SerializeField] private Text velocityText;
        [SerializeField] private Text timeScaleText;
        // [SerializeField] private GameObject targeterOverlay;
        // [SerializeField] private Dropdown targetSelectorDropdown;

        private Body body;

        private void Update()
        {
            if (!PhysicsManager.Instance) { return; }

            timeScaleText.text = "TIME SCALE: " + PhysicsManager.timeScale.ToString("###0.0");

            body = PhysicsManager.mainBody;

            var velocity = (body.localBody.bodyData.velocity - body.bodyData.velocity).magnitude;

            if (velocity >= 1000)
            {
                velocityText.text = (velocity / 1000).ToString("###0.00 km/s");
            }
            else
            {
                velocityText.text = velocity.ToString("###0.00 m/s");
            }

            referenceFrameText.text = body.localBody.name.ToUpper();
        }

        // private void TargeterOverlay(bool state)
        // {
        //     if (state)
        //     {
        //         targeterOverlay.SetActive(true);
        //         Cursor.lockState = CursorLockMode.Confined;
        //     }
        //     else
        //     {
        //         targeterOverlay.SetActive(false);
        //         Cursor.lockState = CursorLockMode.Locked;
        //     }
        // }

        // private void Update()
        // {
        //     if (FadeManager.CurrentScene != 2 && !PhysicsManager.Instance) { return; }

        //     if (Input.GetKeyDown(KeyCode.Tab))
        //     {
        //         Cursor.lockState = CursorLockMode.None;
        //         Cursor.visible = true;
        //         TargeterOverlay(true);
        //         Camera.main.GetComponent<LocalCamera>().lockInput = true;
        //     }
        //     else if (Input.GetKeyUp(KeyCode.Tab))
        //     {
        //         Cursor.lockState = CursorLockMode.Locked;
        //         Cursor.visible = false;
        //         TargeterOverlay(false);
        //         Camera.main.GetComponent<LocalCamera>().lockInput = false;
        //     }

        //     if (Time.frameCount % 10 == 0)
        //     {
        //         UpdateHud();
        //         UpdateTargetSelector();
        //     }
        // }

        // private void UpdateHud()
        // {
        //     body = PhysicsManager.mainBody;
        //     var velocity = body.RelitiveVelocity(body.localBody.bodyData).magnitude;

        //     if (velocity >= 1000)
        //     {
        //         velocityText.text = (velocity / 1000).ToString("###0.00km/s");
        //     }
        //     else
        //     {
        //         velocityText.text = velocity.ToString("###0.00m/s");
        //     }

        //     targetNameText.text = targetSelectorDropdown.options[targetSelectorDropdown.value].text.ToUpper();
        // }

        // private void UpdateTargetSelector()
        // {
        //     var bodies = PhysicsManager.bodies;
        //     var selectionData = new List<SelectionData>();
        //     var options = new List<Dropdown.OptionData>();

        //     for (int i = 0; i < bodies.Count; i++)
        //     {
        //         if (bodies[i].TryGetComponent(out Vessel vessel))
        //         {
        //             if (bodies[i] == body)
        //                 continue;
        //         }
        //         else
        //         {
        //             selectionData.Add(new SelectionData(bodies[i].name, bodies[i].bodyData.index));
        //         }
        //     }
        //     // else if (bodies[i].TryGetComponent(out SimpleCelestial simpleCelestial))
        //     // {
        //     //     selectionData.Add(new SelectionData(bodies[i].name, bodies[i].bodyData.index));
        //     // }
        //     // else if (bodies[i].TryGetComponent(out Celestial celestial))
        //     // {
        //     //     selectionData.Add(new SelectionData(bodies[i].name, bodies[i].bodyData.index));
        //     // }
        //     //}

        //     for (int i = 0; i < selectionData.Count; i++)
        //     {
        //         options.Add(new Dropdown.OptionData(selectionData[i].text.ToUpper()));
        //     }

        //     body.localBody = bodies[selectionData[targetSelectorDropdown.value].index];
        //     targetSelectorDropdown.options = options;
        // }

        // private class SelectionData
        // {
        //     public string text;
        //     public int index;

        //     public SelectionData(string text, int index)
        //     {
        //         this.text = text;
        //         this.index = index;
        //     }
        // }
    }
}
