using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Decel.UI
{
    public class CursorController : MonoBehaviour
    {
        public static CursorController instance;
        [SerializeField] private CursorGraphic[] cursorGraphics;
        [SerializeField] private bool cursorOverUI;

        private void Start()
        {
            instance = this;
            SetCursorGraphic("Default");
        }

        private void Update()
        {
            if (IsMouseOverIgnores())
            {
                cursorOverUI = true;
            }
            else
            {
                cursorOverUI = false;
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

        public static bool CursorOverUI
        {
            get { return instance.cursorOverUI; }
        }

        [System.Serializable]
        private class CursorGraphic
        {
            public string name;
            public Texture2D texture;
            public Vector2 targetPoint;
        }
    }
}