using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace Decel
{
    public class MenuManager : MonoBehaviour
    {
        public static MenuManager Instance { get; private set; }
        [SerializeField] private float fadeTime = 0.5f;
        [Space]
        [SerializeField] private GameObject titleMenu;
        [SerializeField] private GameObject gameMenu;
        [SerializeField] private GameObject configMenu;
        [SerializeField] private GameObject nameCreator;
        [SerializeField] private GameObject hud;
        [SerializeField] private GameObject saveLoadMenu;
        [SerializeField] private GameObject storeMenu; //After release
        [Space]
        [SerializeField] private CursorGraphic[] cursorGraphics;
        [SerializeField] private bool cursorOverUI;

        private void Start()
        {
            Instance = this;

            SetCursorGraphic(0);

            titleMenu.SetActive(true);
            gameMenu.SetActive(false);
            configMenu.SetActive(false);
            hud.SetActive(false);
            saveLoadMenu.SetActive(false);
            nameCreator.SetActive(false);
        }

        private void Update()
        {
            if (IsMouseOverIgnores()) { cursorOverUI = true; }
            else { cursorOverUI = false; }

            if (LoadingManager.CurrentScene == 2)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    GameMenu(!gameMenu.activeSelf);
                }
            }
        }

        private bool IsMouseOverIgnores()
        {
            PointerEventData pointerEventData = new PointerEventData(EventSystem.current)
            {
                position = Input.mousePosition
            };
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

        public void SetCursorGraphic(uint index)
        {
            for (int i = 0; i < cursorGraphics.Length; i++)
            {
                if (index == i)
                {
                    Cursor.SetCursor(cursorGraphics[i].texture,
                    cursorGraphics[i].targetPoint, CursorMode.Auto);
                    return;
                }
            }
        }

        public static bool CursorOverUI
        {
            get { return Instance.cursorOverUI; }
        }

        public void NameCreator(bool state)
        {
            IEnumerator enumerator = NameCreatorEnumerator(state);
            StartCoroutine(enumerator);
        }

        private IEnumerator NameCreatorEnumerator(bool state)
        {
            if (state)
            {
                yield return LoadingManager.Instance.Fade(FadeDirection.In, fadeTime);
                nameCreator.SetActive(true);
                yield return LoadingManager.Instance.Fade(FadeDirection.Out, fadeTime);
            }
            else
            {
                yield return LoadingManager.Instance.Fade(FadeDirection.In, fadeTime);
                nameCreator.SetActive(false);
                yield return LoadingManager.Instance.Fade(FadeDirection.Out, fadeTime);
            }
        }

        public void SaveLoadMenu(bool state)
        {
            IEnumerator enumerator = SaveLoadMenuEnumerator(state);
            StartCoroutine(enumerator);
        }

        private IEnumerator SaveLoadMenuEnumerator(bool state)
        {
            if (state)
            {
                yield return LoadingManager.Instance.Fade(FadeDirection.In, fadeTime);
                saveLoadMenu.SetActive(true);
                yield return LoadingManager.Instance.Fade(FadeDirection.Out, fadeTime);
            }
            else
            {
                yield return LoadingManager.Instance.Fade(FadeDirection.In, fadeTime);
                saveLoadMenu.SetActive(false);
                yield return LoadingManager.Instance.Fade(FadeDirection.Out, fadeTime);
            }
        }

        public void Hud(bool state)
        {
            if (state)
            {
                hud.SetActive(true);
                Cursor.lockState = CursorLockMode.Locked;
            }
            else
            {
                hud.SetActive(false);
                Cursor.lockState = CursorLockMode.None;
            }
        }

        public void GameMenu(bool state)
        {
            if (LoadingManager.CurrentScene == 2 && !configMenu.activeSelf && !saveLoadMenu.activeSelf)
            {
                if (state)
                {
                    gameMenu.SetActive(true);
                    hud.SetActive(false);
                    Cursor.lockState = CursorLockMode.None;
                    //Camera.main.GetComponent<LocalCamera>().lockInput = true;
                }
                else
                {
                    gameMenu.SetActive(false);
                    hud.SetActive(true);
                    Cursor.lockState = CursorLockMode.Locked;
                    //Camera.main.GetComponent<LocalCamera>().lockInput = false;
                }
            }
        }

        public void ConfigMenu(bool state)
        {
            IEnumerator enumerator = ConfigMenuEnumerator(state);
            StartCoroutine(enumerator);
        }

        private IEnumerator ConfigMenuEnumerator(bool state)
        {
            if (LoadingManager.CurrentScene == 2)
            {
                if (state)
                {
                    yield return LoadingManager.Instance.Fade(FadeDirection.In, fadeTime);
                    configMenu.SetActive(true);
                    gameMenu.SetActive(false);
                    yield return LoadingManager.Instance.Fade(FadeDirection.Out, fadeTime);
                }
                else
                {
                    yield return LoadingManager.Instance.Fade(FadeDirection.In, fadeTime);
                    configMenu.SetActive(false);
                    gameMenu.SetActive(true);
                    yield return LoadingManager.Instance.Fade(FadeDirection.Out, fadeTime);
                }
            }
            else if (LoadingManager.CurrentScene == 1)
            {
                if (state)
                {
                    yield return LoadingManager.Instance.Fade(FadeDirection.In, fadeTime);
                    configMenu.SetActive(true);
                    titleMenu.SetActive(false);
                    yield return LoadingManager.Instance.Fade(FadeDirection.Out, fadeTime);
                }
                else
                {
                    yield return LoadingManager.Instance.Fade(FadeDirection.In, fadeTime);
                    configMenu.SetActive(false);
                    titleMenu.SetActive(true);
                    yield return LoadingManager.Instance.Fade(FadeDirection.Out, fadeTime);
                }
            }
        }

        public void Play()
        {
            IEnumerator enumerator = PlayEnumerator();
            StartCoroutine(enumerator);
        }

        public void Quit()
        {
            IEnumerator enumerator = QuitEnumerator();
            StartCoroutine(enumerator);
        }

        public void Exit()
        {
            IEnumerator enumerator = ExitEnumerator();
            StartCoroutine(enumerator);
        }

        public IEnumerator PlayEnumerator()
        {
            yield return LoadingManager.Instance.Fade(FadeDirection.In, fadeTime);
            titleMenu.SetActive(false);
            saveLoadMenu.SetActive(false);
            yield return SceneManager.LoadSceneAsync(2, 0);
            Hud(true);
            yield return LoadingManager.Instance.Fade(FadeDirection.Out, fadeTime);
        }

        public IEnumerator QuitEnumerator()
        {
            yield return LoadingManager.Instance.Fade(FadeDirection.In, fadeTime);
            Application.Quit();
            if (Application.isEditor)
            {
                yield return LoadingManager.Instance.Fade(FadeDirection.Out, fadeTime);
            }
        }

        public IEnumerator ExitEnumerator()
        {
            yield return LoadingManager.Instance.Fade(FadeDirection.In, fadeTime);
            Hud(false);
            gameMenu.SetActive(false);
            configMenu.SetActive(false);
            yield return SceneManager.LoadSceneAsync(1, 0);
            titleMenu.SetActive(true);
            yield return LoadingManager.Instance.Fade(FadeDirection.Out, fadeTime);
        }

        [System.Serializable]
        private class CursorGraphic
        {
            public Texture2D texture;
            public Vector2 targetPoint;
        }
    }
}