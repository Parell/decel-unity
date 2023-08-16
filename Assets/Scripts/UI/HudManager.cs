using UnityEngine;
using UnityEngine.SceneManagement;

namespace Decel.UI
{
    public class HudManager : MonoBehaviour
    {
        [SerializeField] private CustomTextField velocityText;
        [SerializeField] private CustomTextField accelerationText;
        //[SerializeField] private CustomTextField lockText;
        //[SerializeField] private GameObject targeterOverlay;
        //[SerializeField] private Dropdown targeterDropdown;

        private Body bodyComponent;
        private Vessel vesselComponent;
        private Mover moverComponent;

        private void Start()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (TransitionManager.CurrentScene == 2)
            {
                bodyComponent = PhysicsManager.MainBody;
                vesselComponent = bodyComponent.GetComponent<Vessel>();
                moverComponent = bodyComponent.GetComponent<Mover>();
            }
            //else if (TransitionManager.CurrentScene == 1)
            //{
            //    targeterOverlay.SetActive(false);
            //}
        }

        private void Update()
        {
            if (PhysicsManager.instance == null) { return; }

            //if (Input.GetKeyDown(KeyCode.Tab))
            //{
            //    TargeterOverlay(true);
            //    Camera.main.GetComponent<LocalCamera>().lockInputs = true;
            //}
            //else if (Input.GetKeyUp(KeyCode.Tab))
            //{
            //    TargeterOverlay(false);
            //    Camera.main.GetComponent<LocalCamera>().lockInputs = false;
            //}

            if (Time.frameCount % 10 == 0)
            {
                UpdateHud();
            }
        }

        private void UpdateHud()
        {
            double velocity = bodyComponent.GetRelitiveVelocity(bodyComponent.bodyFrame).magnitude;

            if (velocity >= 1e3d)
            {
                velocityText.SetValueText((velocity / 1000).ToString("###0.00"));
                velocityText.SetUnitText("km/s");
            }
            else
            {
                velocityText.SetValueText(velocity.ToString("###0.00"));
                velocityText.SetUnitText("m/s");
            }

            accelerationText.SetValueText(((moverComponent.acceleration + moverComponent.angularAcceleration).magnitude / Constant.G0).ToString("###0.00"));
            //lockText.SetValueText(targeterDropdown.options[targeterDropdown.value].text);

            //UpdateTargeterDropdown();
        }

        //private void TargeterOverlay(bool state)
        //{
        //    if (state)
        //    {
        //        targeterOverlay.SetActive(true);
        //        Cursor.lockState = CursorLockMode.Confined;
        //    }
        //    else
        //    {
        //        targeterOverlay.SetActive(false);
        //        Cursor.lockState = CursorLockMode.Locked;
        //    }
        //}

        //private void UpdateTargeterDropdown()
        //{
        //    var bodies = PhysicsManager.Bodies;
        //    var selectionData = new List<SelectionData>();
        //    var options = new List<Dropdown.OptionData>();

        //    for (int i = 0; i < bodies.Count; i++)
        //    {
        //        if (bodies[i].TryGetComponent(out Vessel vessel))
        //        {
        //            if (bodies[i] == bodyComponent)
        //            {
        //                continue;
        //            }
        //            else
        //            {
        //                selectionData.Add(new SelectionData(bodies[i].name, bodies[i].bodyData.index));
        //            }
        //        }
        //        else if (bodies[i].TryGetComponent(out SimplifiedCelestial simpleCelestial))
        //        {
        //            selectionData.Add(new SelectionData(bodies[i].name, bodies[i].bodyData.index));
        //        }
        //        else if (bodies[i].TryGetComponent(out Celestial celestial))
        //        {
        //            selectionData.Add(new SelectionData(bodies[i].name, bodies[i].bodyData.index));
        //        }
        //    }

        //    for (int i = 0; i < selectionData.Count; i++)
        //    {
        //        options.Add(new Dropdown.OptionData(selectionData[i].text));
        //    }

        //    bodyComponent.bodyFrame = bodies[selectionData[targeterDropdown.value].index];
        //    targeterDropdown.options = options;
        //}

        private class SelectionData
        {
            public string text;
            public int index;

            public SelectionData(string text, int index)
            {
                this.text = text;
                this.index = index;
            }
        }
    }
}