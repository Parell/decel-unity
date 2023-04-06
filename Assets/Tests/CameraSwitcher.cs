using UnityEngine;

public class CameraSwitcher : MonoBehaviour
{
    public bool mapMode;
    [SerializeField] private ScaledCamera scaledCamera;
    [SerializeField] private GameObject localCamera;
    [SerializeField] private MapCamera mapCamera;

    private void Start()
    {
        SetLineVisibility(mapMode);
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.M))
        {
            SwitchCamera();
        }
    }

    private void SetLineVisibility(bool visable)
    {
        //var lines = FindObjectsOfType<OrbitUI>();

        //foreach (var line in lines)
        //{
        //    line.visable = visable;
        //}
    }

    private void SwitchCamera()
    {
        mapMode = !mapMode;

        if (mapMode)
        {
            scaledCamera.enabled = false;
            localCamera.SetActive(false);
            mapCamera.enabled = true;

            SetLineVisibility(true);

            return;
        }

        SetLineVisibility(false);

        scaledCamera.enabled = true;
        localCamera.SetActive(true);
        mapCamera.enabled = false;
    }
}
