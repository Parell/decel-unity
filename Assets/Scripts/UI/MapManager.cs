using UnityEngine;

namespace Decel.UI
{
    public class MapManager : MonoBehaviour
    {

        //[SerializeField] private GameObject localCamera;
        //[SerializeField] private ScaledCamera scaledCamera;
        //[SerializeField] private MapCamera mapCamera;
        //private float lastNearClipPlane;
        //private float lastFarClipPlane;

        //private void Start()
        //{
        //    instance = this;
        //    lastNearClipPlane = scaledCamera.GetComponent<Camera>().nearClipPlane;
        //    lastFarClipPlane = scaledCamera.GetComponent<Camera>().farClipPlane;
        //    TrajectoryVisibility(false);
        //}

        //private void TrajectoryVisibility(bool state)
        //{
        //    var lines = FindObjectsOfType<TrajectoryLine>();
        //    foreach (var line in lines)
        //    {
        //        line.visable = state;
        //    }
        //}

        //public void MapMode(bool state)
        //{
        //    if (state)
        //    {
        //        TrajectoryVisibility(true);
        //        localCamera.SetActive(false);
        //        scaledCamera.enabled = false;
        //        mapCamera.enabled = true;
        //        scaledCamera.GetComponent<Camera>().nearClipPlane = 0.1f;
        //        scaledCamera.GetComponent<Camera>().farClipPlane = 10000;
        //    }
        //    else
        //    {
        //        TrajectoryVisibility(false);
        //        localCamera.SetActive(true);
        //        scaledCamera.enabled = true;
        //        mapCamera.enabled = false;
        //        scaledCamera.GetComponent<Camera>().nearClipPlane = lastNearClipPlane;
        //        scaledCamera.GetComponent<Camera>().farClipPlane = lastFarClipPlane;
        //    }
        //}



        //[SerializeField] private int targetFrameRate = 60;
        //public bool mapMode;
        //[SerializeField]
        //private ScaledCamera scaledCamera;
        //[SerializeField]
        //private GameObject localCamera;
        //[SerializeField]
        //private MapCamera mapCamera;

        //private int lastTargetFrameRate;

        //private void Start()
        //{
        //    SetLineVisibility(mapMode);
        //    Instance = this;
        //}

        //private void Update()
        //{
        //    if (lastTargetFrameRate != targetFrameRate)
        //    {
        //        Application.targetFrameRate = targetFrameRate;

        //        lastTargetFrameRate = targetFrameRate;
        //    }

        //    if (Input.GetKeyDown(KeyCode.M))
        //    {
        //        SwitchCamera();
        //    }
        //}

        //private void SetLineVisibility(bool visable)
        //{
        //    var lines = FindObjectsOfType<Trajectory>();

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
}