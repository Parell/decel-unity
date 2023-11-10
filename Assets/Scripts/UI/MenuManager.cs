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
        [SerializeField] private GameObject titleScreen;
        [Space]
        [SerializeField] private GameObject gameScreen;
        [SerializeField] private GameObject configScreen;
        [SerializeField] private GameObject hudScreen;
        [SerializeField] private GameObject storeScreen; //After release
        [Space]
        [SerializeField] private CursorGraphic[] cursorGraphics;
        [SerializeField] private bool cursorOverUI;
        private NetManager netManager;

        private void Start()
        {
            Instance = this;
            netManager = GetComponent<NetManager>();

            SetCursorGraphic(0);

            titleScreen.SetActive(true);
            gameScreen.SetActive(false);
            configScreen.SetActive(false);
            hudScreen.SetActive(false);
        }

        private void Update()
        {
            if (IsMouseOverIgnores()) { cursorOverUI = true; }
            else { cursorOverUI = false; }

            if (LoadingManager.CurrentScene == 2)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    GameScreen(!gameScreen.activeSelf);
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

        public void HudScreen(bool state)
        {
            if (state)
            {
                hudScreen.SetActive(true);
                Cursor.lockState = CursorLockMode.Locked;
            }
            else
            {
                hudScreen.SetActive(false);
                Cursor.lockState = CursorLockMode.None;
            }
        }

        public void GameScreen(bool state)
        {
            IEnumerator enumerator = GameScreenEnumerator(state);
            StartCoroutine(enumerator);
        }

        public void ConfigScreen(bool state)
        {
            IEnumerator enumerator = ConfigScreenEnumerator(state);
            StartCoroutine(enumerator);
        }

        private IEnumerator GameScreenEnumerator(bool state)
        {
            if (LoadingManager.CurrentScene == 2 && !configScreen.activeSelf)
            {
                if (state)
                {
                    yield return LoadingManager.Instance.Fade(FadeDirection.In, fadeTime);
                    gameScreen.SetActive(true);
                    hudScreen.SetActive(false);
                    Cursor.lockState = CursorLockMode.None;
                    //Camera.main.GetComponent<LocalCamera>().lockInput = true;
                    yield return LoadingManager.Instance.Fade(FadeDirection.Out, fadeTime);
                }
                else
                {
                    yield return LoadingManager.Instance.Fade(FadeDirection.In, fadeTime);
                    gameScreen.SetActive(false);
                    hudScreen.SetActive(true);
                    Cursor.lockState = CursorLockMode.Locked;
                    //Camera.main.GetComponent<LocalCamera>().lockInput = false;
                    yield return LoadingManager.Instance.Fade(FadeDirection.Out, fadeTime);
                }
            }
        }

        private IEnumerator ConfigScreenEnumerator(bool state)
        {
            if (LoadingManager.CurrentScene == 2)
            {
                if (state)
                {
                    yield return LoadingManager.Instance.Fade(FadeDirection.In, fadeTime);
                    configScreen.SetActive(true);
                    gameScreen.SetActive(false);
                    yield return LoadingManager.Instance.Fade(FadeDirection.Out, fadeTime);
                }
                else
                {
                    yield return LoadingManager.Instance.Fade(FadeDirection.In, fadeTime);
                    configScreen.SetActive(false);
                    gameScreen.SetActive(true);
                    yield return LoadingManager.Instance.Fade(FadeDirection.Out, fadeTime);
                }
            }
            else if (LoadingManager.CurrentScene == 1)
            {
                if (state)
                {
                    yield return LoadingManager.Instance.Fade(FadeDirection.In, fadeTime);
                    configScreen.SetActive(true);
                    titleScreen.SetActive(false);
                    yield return LoadingManager.Instance.Fade(FadeDirection.Out, fadeTime);
                }
                else
                {
                    yield return LoadingManager.Instance.Fade(FadeDirection.In, fadeTime);
                    configScreen.SetActive(false);
                    titleScreen.SetActive(true);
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
            titleScreen.SetActive(false);
            yield return SceneManager.LoadSceneAsync(2, 0);
            HudScreen(true);
            //networkManager.StartConnection();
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
            HudScreen(false);
            gameScreen.SetActive(false);
            configScreen.SetActive(false);
            yield return SceneManager.LoadSceneAsync(1, 0);
            titleScreen.SetActive(true);
            //networkManager.StopConnection();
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