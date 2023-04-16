using UnityEngine;
using UnityEngine.UI;

public class HudUI : MonoBehaviour
{
    //Stats, Targeting, Cursor, Direction markers, Time
    public Text timeText;
    public int timeIndex;
    public int[] timeScales;
    public GameObject[] timeVisuals;

    private void Update()
    {
        if (PhysicsController.Instance != null)
        {
            HandleTimeUI();
        }
    }

    private void HandleTimeUI()
    {
        timeText.text = "UT " + PhysicsController.ConvertTimeToString(PhysicsController.CurrentTime);

        var maxTimeIndex = timeScales.Length - 1;

        if (Input.GetKeyUp(KeyCode.Period))
        {
            if (timeIndex == maxTimeIndex)
            {
                SetButtons();
            }
            else
            {
                timeIndex++;

                SetButtons();
            }

        }
        else if (Input.GetKeyUp(KeyCode.Comma))
        {
            if (timeIndex == 0)
            {
                SetButtons();
            }
            else
            {
                timeIndex--;

                SetButtons();

            }
        }
        else if (Input.GetKeyUp(KeyCode.Slash))
        {
            timeIndex = 0;

            SetButtons();
        }

        PhysicsController.TimeScale = timeScales[timeIndex];
    }

    private void SetButtons()
    {
        for (int i = 0; i < timeVisuals.Length; i++)
        {
            if (i <= timeIndex)
            {
                timeVisuals[i].SetActive(true);
            }
            else
            {
                timeVisuals[i].SetActive(false);
            }
        }
    }
}
