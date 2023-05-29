using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class CursorManager : MonoBehaviour
{
    public static CursorManager instance;
    [SerializeField] private LocalCamera targetCamera;
    [SerializeField] private CursorGraphic[] cursorGraphics;
    public bool mouseOverUI;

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

    private void Update()
    {
        if (IsMouseOverIgnores())
        {
            mouseOverUI = true;
        }
        else if (!IsMouseOverIgnores())
        {
            mouseOverUI = false;
        }
    }

    private bool IsMouseOverIgnores()
    {
        PointerEventData pointerEventData = new PointerEventData(EventSystem.current);

        pointerEventData.position = Input.mousePosition;

        List<RaycastResult> raycastResultList = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointerEventData, raycastResultList);
        for (int i = 0; i < raycastResultList.Count; i++)
        {
            if (raycastResultList[i].gameObject.GetComponent<Clickthrough>() != null)
            {
                raycastResultList.RemoveAt(i);
                i--;
            }
        }
        return raycastResultList.Count > 0;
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
            targetCamera.lockInputs = false;
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            targetCamera.lockInputs = true;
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
