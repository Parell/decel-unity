using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class HudManager : MonoBehaviour
{
    [SerializeField] private Transform playerTransform;
    [SerializeField] private Text timeText;
    [SerializeField] private Text timeScaleText;
    [SerializeField] private int timeIndex;
    [SerializeField] private int[] timeScales;
    [SerializeField] private Text velocityText;
    [SerializeField] private Text accelerationText;
    [SerializeField] private Text targetText;
    [SerializeField] private GameObject mapMenu;
    [SerializeField] private GameObject selectionMenu;
    [SerializeField] private Dropdown selectionDropdown;
    private float updateTimer;
    private float updateInterval = 0.2f;
    private Body playerBody;
    private Mover playerMover;
    private Vessel playerVessel;

    private void Start()
    {
        updateTimer = updateInterval;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;

        mapMenu.SetActive(false);
        selectionMenu.SetActive(false);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (SceneManager.CurrentScene == 2)
        {
            playerTransform = GameObject.FindWithTag("Player").transform;
            playerBody = playerTransform.GetComponent<Body>();
            playerMover = playerTransform.GetComponent<Mover>();
            playerVessel = playerTransform.GetComponent<Vessel>();
        }
        else
        {
            selectionMenu.SetActive(false);
        }
    }

    private void Update()
    {
        if (SceneManager.CurrentScene != 2 || !playerTransform) { return; }

        if (Input.GetKeyDown(KeyCode.M))
        {
            MapMenu(!mapMenu.activeSelf);
        }

        if (Input.GetKeyDown(KeyCode.Tab))
        {
            SelectionMenu(true);
            Camera.main.GetComponent<LocalCamera>().lockInputs = true;
        }
        else if (Input.GetKeyUp(KeyCode.Tab))
        {
            SelectionMenu(false);
            Camera.main.GetComponent<LocalCamera>().lockInputs = false;
        }

        UpdateUI();

        updateTimer -= Time.deltaTime;
        if (updateTimer <= 0)
        {
            SlowUpdateUI();
            updateTimer = updateInterval;
        }
    }

    private void UpdateUI()
    {
        TimeScaleUI();
        timeText.text = PhysicsManager.ConvertTimeToString(PhysicsManager.CurrentTime);
        timeScaleText.text = PhysicsManager.TimeScale.ToString() + "x";

        var velocity = playerBody.relitiveVelocity.magnitude;

        var m = velocity;
        var km = velocity / 1000;
        string newString;

        if (velocity >= 1000)
        {
            newString = km.ToString("#,##0.0") + " km/s";
        }
        else
        {
            newString = m.ToString("#,##0.0") + " m/s";
        }

        velocityText.text = newString;
        accelerationText.text = (playerMover.inducedAccelerations.magnitude).ToString("#,##0.0") + " m/s/s";
    }

    private void TimeScaleUI()
    {
        if (PhysicsManager.instance != null && StateManager.instance != null)
        {
            if (StateManager.LowPhysics) { timeIndex = 0; }

            var maxTimeIndex = timeScales.Length - 1;
            if (Input.GetKeyUp(KeyCode.Period))
            {
                if (timeIndex != maxTimeIndex)
                {
                    timeIndex++;
                }
            }
            else if (Input.GetKeyUp(KeyCode.Comma))
            {
                if (timeIndex != 0)
                {
                    timeIndex--;
                }
            }
            else if (Input.GetKeyUp(KeyCode.Slash))
            {
                timeIndex = 0;
            }

            PhysicsManager.TimeScale = timeScales[timeIndex];
        }
    }

    private void SlowUpdateUI()
    {
        UpdateSelectionDropdown();
        targetText.text = selectionDropdown.options[selectionDropdown.value].text;
    }

    private void MapMenu(bool state)
    {
        if (SceneManager.CurrentScene != 2) { return; }

        if (state)
        {
            mapMenu.SetActive(true);
            MenuManager.instance.gameMenu.SetActive(false);
            MenuManager.instance.hud.SetActive(false);
            StateManager.instance.MapMode(true);
            Cursor.lockState = CursorLockMode.Confined;
        }
        else
        {
            mapMenu.SetActive(false);
            MenuManager.instance.gameMenu.SetActive(false);
            MenuManager.instance.hud.SetActive(true);
            StateManager.instance.MapMode(false);
            Cursor.lockState = CursorLockMode.Locked;
        }
    }

    private void SelectionMenu(bool state)
    {
        if (state)
        {
            selectionMenu.SetActive(true);
            Cursor.lockState = CursorLockMode.Confined;
        }
        else
        {
            selectionMenu.SetActive(false);
            Cursor.lockState = CursorLockMode.Locked;
        }
    }

    private void UpdateSelectionDropdown()
    {
        var bodies = PhysicsManager.Bodies;
        var selectionData = new List<SelectionData>();
        var options = new List<Dropdown.OptionData>();

        for (int i = 0; i < bodies.Count; i++)
        {
            if (bodies[i].TryGetComponent<Vessel>(out Vessel vessel))
            {
                if (bodies[i] == playerBody)
                {
                    selectionData.Insert(0, new SelectionData("NONE", bodies[i].bodyData.index));
                }
                else
                {
                    selectionData.Add(new SelectionData(vessel.vesselName, bodies[i].bodyData.index));
                }
            }
            else if (bodies[i].TryGetComponent<SimpleCelestial>(out SimpleCelestial simpleCelestial))
            {
                selectionData.Add(new SelectionData(simpleCelestial.celestialName, bodies[i].bodyData.index));
            }
            else if (bodies[i].TryGetComponent<Celestial>(out Celestial celestial))
            {
                selectionData.Add(new SelectionData(celestial.celestialName, bodies[i].bodyData.index));
            }
        }

        for (int i = 0; i < selectionData.Count; i++)
        {
            options.Add(new Dropdown.OptionData(selectionData[i].text));
        }

        playerBody.targetBody = bodies[selectionData[selectionDropdown.value].index];

        selectionDropdown.options = options;
    }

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
