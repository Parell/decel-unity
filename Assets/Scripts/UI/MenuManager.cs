using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Decel
{
    public class MenuManager : MonoBehaviour
    {
        public static MenuManager Instance { get; private set; }
        [SerializeField] private float fadeTime = 1f;
        [Space]
        public GameObject titleMenu;
        [SerializeField] private CanvasGroup buttonGroup;
        [SerializeField] private GameObject configMenu;
        [SerializeField] private GameObject gameMenu;
        public GameObject savesMenu;
        [SerializeField] private GameObject hud;

        private void Start()
        {
            Instance = this;

            StartCoroutine(TitleMenu());

            titleMenu.SetActive(true);
            configMenu.SetActive(false);
            gameMenu.SetActive(false);
            savesMenu.SetActive(false);
            hud.SetActive(false);
        }

        private void Update()
        {
            if (TransitionManager.CurrentScene != 1)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    GameMenu(!gameMenu.activeSelf);
                }
            }
        }

        public void Hud(bool state)
        {
            if (state)
            {
                hud.SetActive(true);
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else
            {
                hud.SetActive(false);
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        public void GameMenu(bool state)
        {
            if (!configMenu.activeSelf && !savesMenu.activeSelf)
            {
                if (TransitionManager.CurrentScene != 1)
                {
                    if (state)
                    {
                        gameMenu.SetActive(true);
                        Hud(false);
                    }
                    else
                    {
                        gameMenu.SetActive(false);
                        Hud(true);
                    }
                }
            }
        }

        public void ConfigMenu(bool state)
        {
            StartCoroutine(ConfigMenuEnumerator(state));
        }

        public void SavesMenu(bool state)
        {
            StartCoroutine(SavesMenuEnumerator(state));
        }

        public void NewGame()
        {
            StartCoroutine(NewGameEnumerator());
        }

        public void Play(int scene)
        {
            StartCoroutine(PlayEnumerator(scene));
        }

        public void Quit()
        {
            StartCoroutine(QuitEnumerator());
        }

        public void Exit()
        {
            StartCoroutine(ExitEnumerator());
        }

        private IEnumerator TitleMenu()
        {
            TransitionManager.LoadScene(1, LoadSceneMode.Single);
            buttonGroup.alpha = 0f;
            yield return TransitionManager.Instance.Fade(FadeDirection.Out, fadeTime * 2);
            yield return TransitionManager.Fade(buttonGroup, FadeDirection.In, fadeTime);
        }

        private IEnumerator ConfigMenuEnumerator(bool state)
        {
            if (state)
            {
                yield return TransitionManager.Instance.Fade(FadeDirection.In, fadeTime);
                configMenu.SetActive(true);
                yield return TransitionManager.Instance.Fade(FadeDirection.Out, fadeTime);
            }
            else
            {
                yield return TransitionManager.Instance.Fade(FadeDirection.In, fadeTime);
                configMenu.SetActive(false);
                yield return TransitionManager.Instance.Fade(FadeDirection.Out, fadeTime);
            }
        }

        private IEnumerator SavesMenuEnumerator(bool state)
        {
            if (state)
            {
                yield return TransitionManager.Instance.Fade(FadeDirection.In, fadeTime);
                savesMenu.SetActive(true);
                yield return TransitionManager.Instance.Fade(FadeDirection.Out, fadeTime);
            }
            else
            {
                yield return TransitionManager.Instance.Fade(FadeDirection.In, fadeTime);
                savesMenu.SetActive(false);
                yield return TransitionManager.Instance.Fade(FadeDirection.Out, fadeTime);
            }
        }

        public IEnumerator NewGameEnumerator()
        {
            SavesManager.Instance.saveData = new SaveData()
            {
                characterName = "NONAME",
                date = 1
            };
            Play(3);
            yield return null;
        }

        public IEnumerator PlayEnumerator(int scene)
        {
            yield return TransitionManager.Instance.Fade(FadeDirection.In, fadeTime);
            titleMenu.SetActive(false);
            yield return SceneManager.LoadSceneAsync(scene, 0);
            Hud(true);
            yield return TransitionManager.Instance.Fade(FadeDirection.Out, fadeTime);
        }

        public IEnumerator QuitEnumerator()
        {
            yield return TransitionManager.Instance.Fade(FadeDirection.In, fadeTime);
            Application.Quit();
            if (Application.isEditor)
            {
                yield return TransitionManager.Instance.Fade(FadeDirection.Out, fadeTime);
            }
        }

        public IEnumerator ExitEnumerator()
        {
            yield return TransitionManager.Instance.Fade(FadeDirection.In, fadeTime);
            Hud(false);
            gameMenu.SetActive(false);
            yield return SceneManager.LoadSceneAsync(1, 0);
            titleMenu.SetActive(true);
            StartCoroutine(TitleMenu());
        }
    }
}