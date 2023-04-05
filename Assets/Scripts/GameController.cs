using UnityEngine;

public class GameController : MonoBehaviour
{
    //public static GameController Instance;
    [SerializeField] private int targetFrameRate = 50;
    private int lastTargetFrameRate;
    //public Transform selectedObject;
    //[Space]
    //public bool mapMode;
    //[SerializeField] private ScaledCamera scaledCamera;
    //[SerializeField] private GameObject localCamera;
    //[SerializeField] private MapCamera mapCamera;

    //private void Start()
    //{
    //    Instance = this;
    //    SetLineVisibility(mapMode);
    //}

    private void Update()
    {
        if (lastTargetFrameRate != targetFrameRate)
        {
            Application.targetFrameRate = targetFrameRate;

            lastTargetFrameRate = targetFrameRate;
        }

        //if (Input.GetKeyDown(KeyCode.M))
        //{
        //    SwitchCamera();
        //}
    }

    //private void SetLineVisibility(bool visable)
    //{
    //    var lines = FindObjectsOfType<OrbitLine>();

    //    foreach (var line in lines)
    //    {
    //        line.visable = visable;
    //    }
    //}

    //private void SwitchCamera()
    //{
    //    mapMode = !mapMode;

    //    if (mapMode)
    //    {
    //        scaledCamera.enabled = false;
    //        localCamera.SetActive(false);
    //        mapCamera.enabled = true;

    //        SetLineVisibility(true);

    //        return;
    //    }

    //    SetLineVisibility(false);

    //    scaledCamera.enabled = true;
    //    localCamera.SetActive(true);
    //    mapCamera.enabled = false;
    //}
}
