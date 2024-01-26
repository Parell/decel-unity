using UnityEngine;
using UnityEngine.UI;

namespace Decel
{
    public class MapManager : MonoBehaviour
    {
        [SerializeField] private GameObject mapMenu;

        [SerializeField] private LocalCamera localCamera;
        [SerializeField] private ScaledCamera scaledCamera;

        private void OnEnable()
        {
            localCamera = FindObjectOfType<LocalCamera>();
            scaledCamera = FindObjectOfType<ScaledCamera>();
        }

        public void Update()
        {
            if (Input.GetKeyDown(KeyCode.M))
            {
                MapMenu(!mapMenu.activeSelf);
            }
        }

        public void MapMenu(bool state)
        {
            if (state)
            {
                Debug.Log("Open");
                // TrajectoryVisibility(true);
                mapMenu.SetActive(true);
                localCamera.gameObject.SetActive(false);
                scaledCamera.enabled = false;
                // mapCamera.enabled = true;
            }
            else
            {
                Debug.Log("Close");
                // TrajectoryVisibility(true);
                mapMenu.SetActive(false);
                localCamera.gameObject.SetActive(true);
                scaledCamera.enabled = true;
                // mapCamera.enabled = true;
            }
        }

        //    var lines = FindObjectsOfType<TrajectoryLine>();
        //    foreach (var line in lines)
        //    {
        //        line.visable = state;
        //    }
    }
}