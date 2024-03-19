using System.Collections;
using Decel.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Decel
{
    public class MenuManager : MonoBehaviour
    {
        public static MenuManager Instance { get; private set; }
        public GameObject titleScreen;
        [SerializeField] private CanvasGroup buttonGroup;
        [SerializeField] private GameObject configScreen;
        [SerializeField] private GameObject pauseScreen;
        public GameObject saveLoadScreen;
        [SerializeField] private GameObject hudScreen;
        [SerializeField] private GameObject mapScreen;
        [SerializeField] private GameObject deathScreen;

        private int lastTimeScale;

        private void Start()
        {
            Instance = this;

            StartCoroutine(TitleScreen());

            titleScreen.SetActive(true);
            configScreen.SetActive(false);
            pauseScreen.SetActive(false);
            saveLoadScreen.SetActive(false);
            hudScreen.SetActive(false);
            mapScreen.SetActive(false);
            deathScreen.SetActive(false);
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                PauseScreen(!pauseScreen.activeSelf);
            }

            if (Input.GetKeyDown(KeyCode.M))
            {
                MapScreen(!mapScreen.activeSelf);
            }
        }

        public void LockCursor(bool state)
        {
            if (state)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        public void HudScreen(bool state)
        {
            if (state)
            {
                LockCursor(true);
                hudScreen.SetActive(true);
            }
            else
            {
                LockCursor(false);
                hudScreen.SetActive(false);
            }
        }

        public void PauseScreen(bool state)
        {
            if (!configScreen.activeSelf && !saveLoadScreen.activeSelf && FadeManager.CurrentScene != 1)
            {
                if (state)
                {
                    lastTimeScale = PhysicsManager.timeScaleIndex;
                    PhysicsManager.timeScaleIndex = 0;
                    pauseScreen.SetActive(true);
                    FindObjectOfType<LocalCamera>(true).enabled = false;
                    LockCursor(false);
                }
                else
                {
                    PhysicsManager.timeScaleIndex = lastTimeScale;
                    pauseScreen.SetActive(false);
                    FindObjectOfType<LocalCamera>(true).enabled = true;
                    LockCursor(true);
                }
            }
        }

        public void MapScreen(bool state)
        {
            if (!configScreen.activeSelf && !saveLoadScreen.activeSelf && !pauseScreen.activeSelf && FadeManager.CurrentScene == 2)
            {
                if (state)
                {
                    LockCursor(false);
                    hudScreen.SetActive(false);
                    mapScreen.SetActive(true);
                    FindObjectOfType<LocalCamera>(true).gameObject.SetActive(false);
                    FindObjectOfType<ScaledCamera>().enabled = false;
                    MapManager.Instance.TrajectoryLines(true);
                    // mapCamera.enabled = true;
                }
                else
                {
                    LockCursor(true);
                    hudScreen.SetActive(true);
                    mapScreen.SetActive(false);
                    FindObjectOfType<LocalCamera>(true).gameObject.SetActive(true);
                    FindObjectOfType<ScaledCamera>().enabled = true;
                    MapManager.Instance.TrajectoryLines(true);
                    // mapCamera.enabled = true;
                }
            }
        }

        public void ConfigScreen(bool state)
        {
            StartCoroutine(ConfigEnumerator(state));
        }

        public void SaveLoadScreen(bool state)
        {
            StartCoroutine(SaveLoadEnumerator(state));
        }

        public void DeathScreen()
        {
            StartCoroutine(DeathEnumerator());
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

        private IEnumerator DeathEnumerator()
        {
            yield return FadeManager.Instance.Fade(FadeDirection.In, FadeManager.fadeTime * 8);
            deathScreen.SetActive(true);
            yield return FadeManager.Instance.Fade(FadeDirection.Out, FadeManager.fadeTime * 2);

            bool PressAnyKey()
            {
                return Input.anyKey;
            }

            LockCursor(false);

            yield return new WaitUntil(PressAnyKey);
            yield return ExitEnumerator();
            deathScreen.SetActive(false);
        }

        private IEnumerator TitleScreen()
        {
            FadeManager.LoadScene(1, LoadSceneMode.Single);
            buttonGroup.alpha = 0;
            yield return FadeManager.Instance.Fade(FadeDirection.Out, FadeManager.fadeTime * 4);
            yield return FadeManager.Fade(buttonGroup, FadeDirection.In, FadeManager.fadeTime);
        }

        private IEnumerator ConfigEnumerator(bool state)
        {
            if (state)
            {
                yield return FadeManager.Instance.Fade(FadeDirection.In, FadeManager.fadeTime);
                configScreen.SetActive(true);
                yield return FadeManager.Instance.Fade(FadeDirection.Out, FadeManager.fadeTime);
            }
            else
            {
                yield return FadeManager.Instance.Fade(FadeDirection.In, FadeManager.fadeTime);
                configScreen.SetActive(false);
                yield return FadeManager.Instance.Fade(FadeDirection.Out, FadeManager.fadeTime);
            }
        }

        private IEnumerator SaveLoadEnumerator(bool state)
        {
            if (state)
            {
                yield return FadeManager.Instance.Fade(FadeDirection.In, FadeManager.fadeTime);
                saveLoadScreen.SetActive(true);
                yield return FadeManager.Instance.Fade(FadeDirection.Out, FadeManager.fadeTime);
            }
            else
            {
                yield return FadeManager.Instance.Fade(FadeDirection.In, FadeManager.fadeTime);
                saveLoadScreen.SetActive(false);
                yield return FadeManager.Instance.Fade(FadeDirection.Out, FadeManager.fadeTime);
            }
        }

        private IEnumerator NewGameEnumerator()
        {
            SavesManager.Instance.saveData = new SaveData()
            {
                characterName = "NONAME",
                date = 1
            };
            yield return FadeManager.Instance.Fade(FadeDirection.In, 1);

            LockCursor(true);

            titleScreen.SetActive(false);
            yield return SceneManager.LoadSceneAsync(2, LoadSceneMode.Single);

            var playerVessel = PhysicsManager.mainBody.GetComponent<Vessel>();
            playerVessel.controlable = false;
            playerVessel.GetComponent<Mover>().mainEngine = true;

            yield return FadeManager.Instance.Fade(FadeDirection.Out, 1);
            yield return FadeManager.Instance.Fade(FadeDirection.In, FadeManager.fadeTime);

            playerVessel.GetComponent<Mover>().mainEngine = false;

            yield return FadeManager.Instance.Fade(FadeDirection.Out, FadeManager.fadeTime);

            playerVessel.controlable = true;
            HudScreen(false);
        }

        private IEnumerator PlayEnumerator(int scene)
        {
            yield return FadeManager.Instance.Fade(FadeDirection.In, FadeManager.fadeTime);
            titleScreen.SetActive(false);
            yield return SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
            HudScreen(true);
            yield return FadeManager.Instance.Fade(FadeDirection.Out, FadeManager.fadeTime);
        }

        private IEnumerator QuitEnumerator()
        {
            yield return FadeManager.Instance.Fade(FadeDirection.In, FadeManager.fadeTime * 2);
            Application.Quit();
            if (Application.isEditor)
            {
                yield return FadeManager.Instance.Fade(FadeDirection.Out, FadeManager.fadeTime);
            }
        }

        private IEnumerator ExitEnumerator()
        {
            yield return FadeManager.Instance.Fade(FadeDirection.In, FadeManager.fadeTime);
            HudScreen(false);
            pauseScreen.SetActive(false);
            yield return SceneManager.LoadSceneAsync(1, LoadSceneMode.Single);
            titleScreen.SetActive(true);
            StartCoroutine(TitleScreen());
        }
    }
}