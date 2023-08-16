using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Decel.UI
{
    public class MenuManagers : MonoBehaviour
    {
        public static MenuManagers instance;
        public GameObject titleMenu;
        public GameObject gameMenu;
        public GameObject configMenu;
        public GameObject hud;

        private void Start()
        {
            instance = this;
            titleMenu.SetActive(true);
            gameMenu.SetActive(false);
            configMenu.SetActive(false);
            hud.SetActive(false);
        }

        private void Update()
        {
            if (TransitionManager.CurrentScene == 2)
            {
                if (Input.GetKeyDown(KeyCode.Escape)/* && !gameMenu.activeSelf*/)
                {
                    GameMenu(!gameMenu.activeSelf);
                }
            }
        }

        public void MatchMenu(bool state)
        {

        }

        public void GameMenu(bool state)
        {
            if (TransitionManager.CurrentScene == 2 && !configMenu.activeSelf)
            {
                if (state)
                {
                    gameMenu.SetActive(true);
                    hud.SetActive(false);
                    Cursor.lockState = CursorLockMode.None;
                    Camera.main.GetComponent<LocalCamera>().lockInputs = true;
                }
                else
                {
                    gameMenu.SetActive(false);
                    hud.SetActive(true);
                    Cursor.lockState = CursorLockMode.Locked;
                    Camera.main.GetComponent<LocalCamera>().lockInputs = false;
                }
            }
        }

        public void ConfigMenu(bool state)
        {
            if (TransitionManager.CurrentScene == 2)
            {
                if (state)
                {
                    configMenu.SetActive(true);
                    gameMenu.SetActive(false);
                }
                else
                {
                    configMenu.SetActive(false);
                    gameMenu.SetActive(true);
                }
            }
            else if (TransitionManager.CurrentScene == 1)
            {
                if (state)
                {
                    configMenu.SetActive(true);
                    titleMenu.SetActive(false);
                }
                else
                {
                    configMenu.SetActive(false);
                    titleMenu.SetActive(true);
                }
            }
        }

        private void Hud(bool state)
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

        public void Button(string functionName)
        {
            StartCoroutine(functionName);
        }

        private IEnumerator OnStart()
        {
            yield return TransitionManager.instance.Fade(FadeDirection.In, 0.5f);
            titleMenu.SetActive(false);
            yield return SceneManager.LoadSceneAsync(2, 0);
            Hud(true);
            yield return TransitionManager.instance.Fade(FadeDirection.Out, 0.5f);
        }

        private IEnumerator OnExitToTitle()
        {
            yield return TransitionManager.instance.Fade(FadeDirection.In, 0.5f);
            Hud(false);
            gameMenu.SetActive(false);
            configMenu.SetActive(false);
            yield return SceneManager.LoadSceneAsync(1, 0);
            titleMenu.SetActive(true);
            yield return TransitionManager.instance.Fade(FadeDirection.Out, 0.5f);
        }

        private IEnumerator OnExit()
        {
            yield return TransitionManager.instance.Fade(FadeDirection.In, 1f);
            Application.Quit();
            if (Application.isEditor)
            {
                yield return TransitionManager.instance.Fade(FadeDirection.Out, 1f);
            }
        }
    }
}