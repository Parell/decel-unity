using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class SelectionUI : MonoBehaviour
{
    [SerializeField] private Dropdown selectionDropdown;
    [SerializeField] private float updateInterval = 0.1f;
    private float updateTimer;

    private void Start()
    {
        updateTimer = updateInterval;
    }

    private void Update()
    {
        updateTimer -= Time.deltaTime;
        if (updateTimer <= updateInterval)
        {
            if (PhysicsManager.instance == null) { return; }
            UpdateSelectionOptions();
            updateTimer = updateInterval;
        }
    }

    private void UpdateSelectionOptions()
    {
        var options = new List<Dropdown.OptionData>();
        //int selected = 0;

        for (int i = 0; i < PhysicsManager.Bodies.Count; i++)
        {
            string text = "";
            if (PhysicsManager.Bodies[i].TryGetComponent(out Vessel vessel))
            {
                text = vessel.vesselName;
                if (PhysicsManager.Bodies[i].tag == "Player")
                {
                    text = "NONE";
                }
            }
            else if (PhysicsManager.Bodies[i].TryGetComponent(
                out SimpleCelestial simpleCelestial))
            {
                text = simpleCelestial.celestialName;
            }
            else if (PhysicsManager.Bodies[i].TryGetComponent(
                out Celestial celestial))
            {
                text = celestial.celestialName;
            }
            options.Add(new Dropdown.OptionData(text));
        }
        selectionDropdown.options = options;
        //selectionDropdown.value = selected;
    }
}
