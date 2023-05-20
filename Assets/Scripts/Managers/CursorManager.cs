using UnityEngine;
using UnityEngine.SceneManagement;

public class CursorManager : MonoBehaviour
{
    public static CursorManager instance;
    [SerializeField] private LocalCamera targetCamera;
    [SerializeField] private CursorGraphic[] cursorGraphics;

    private void Start()
    {
        instance = this;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        SetCursorGraphic("default");
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (SceneManager.CurrentScene == 2)
        {
            targetCamera = Camera.main.GetComponent<LocalCamera>();
        }
    }

    public void SetCursorGraphic(string name)
    {
        foreach (var cursorGraphic in cursorGraphics)
        {
            if (name.ToLower() == cursorGraphic.name.ToLower())
            {
                Cursor.SetCursor(cursorGraphic.texture, cursorGraphic.targetPoint, CursorMode.Auto);
            }
        }
    }

    public void LockState(bool state)
    {
        if (state)
        {
            Cursor.lockState = CursorLockMode.Locked;
            targetCamera.input = true;
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            targetCamera.input = false;
        }
    }

    [System.Serializable]
    private class CursorGraphic
    {
        public string name;
        public Texture2D texture;
        public Vector2 targetPoint;
    }
}
