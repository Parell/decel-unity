using UnityEngine;

public class GameController : MonoBehaviour
{
    public static GameController Instance;

    public bool inMenus;
    [SerializeField] private GameObject localCamera;
    [SerializeField] private ScaledCamera scaledCamera;
    [SerializeField] private MapCamera mapCamera;
    [SerializeField] private int targetFrameRate = 50;
    private int lastTargetFrameRate;

    private void Start()
    {
        Instance = this;
        SetTrajectoryVisibility(inMenus);
    }

    private void Update()
    {
        if (lastTargetFrameRate != targetFrameRate)
        {
            Application.targetFrameRate = targetFrameRate;

            lastTargetFrameRate = targetFrameRate;
        }

        if (MenuUI.Instance == null) { return; }

        if (MenuUI.Instance.inPauseMenu == true)
        {
            inMenus = true;
            SetMapMode(inMenus);
        }
        else
        {
            inMenus = false;
            SetMapMode(inMenus);
        }
    }

    private void SetTrajectoryVisibility(bool state)
    {
        var lines = FindObjectsOfType<TrajectoryUI>();
        foreach (var line in lines)
        {
            line.visable = state;
        }
    }

    private void SetMapMode(bool state)
    {
        if (state)
        {
            SetTrajectoryVisibility(true);
            localCamera.SetActive(false);
            scaledCamera.enabled = false;
            mapCamera.enabled = true;
        }
        else
        {
            SetTrajectoryVisibility(false);
            localCamera.SetActive(true);
            scaledCamera.enabled = true;
            mapCamera.enabled = false;
        }
    }
}
