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
        [SerializeField] private GameObject deathScreen;

        private int lastTimeScale;
        public LocalCamera localCamera;
        public ScaledCamera scaledCamera;

        private void Start()
        {
            Instance = this;

            StartCoroutine(TitleScreen());

            titleScreen.SetActive(true);
            configScreen.SetActive(false);
            pauseScreen.SetActive(false);
            saveLoadScreen.SetActive(false);
            hudScreen.SetActive(false);
            deathScreen.SetActive(false);
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                PauseScreen(!pauseScreen.activeSelf);
            }

            if (Input.GetKey(KeyCode.Tab) && hudScreen.activeSelf)
            {
                if (Cursor.visible == false)
                {
                    CursorVisible(true);
                    PhysicsManager.mainBody.TryGetComponent(out Vessel vessel);
                    vessel.controlable = false;
                }
            }

            if (Input.GetKeyUp(KeyCode.Tab) && hudScreen.activeSelf)
            {
                if (Cursor.visible == true)
                {
                    CursorVisible(false);
                    PhysicsManager.mainBody.TryGetComponent(out Vessel vessel);
                    vessel.controlable = true;
                }
            }
        }

        public void CursorVisible(bool state)
        {
            if (state && Cursor.lockState == CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else if (!state && Cursor.lockState == CursorLockMode.None)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        public void HudScreen(bool state)
        {
            if (state)
            {
                CursorVisible(false);
                hudScreen.SetActive(true);

                localCamera = FindObjectOfType<LocalCamera>(true);
                scaledCamera = FindObjectOfType<ScaledCamera>(true);
            }
            else
            {
                CursorVisible(true);
                hudScreen.SetActive(false);
            }
        }

        public void PauseScreen(bool state)
        {
            if (!configScreen.activeSelf && !saveLoadScreen.activeSelf && FadeManager.CurrentScene != 1)
            {
                if (state)
                {
                    pauseScreen.SetActive(true);
                    CursorVisible(true);

                    lastTimeScale = PhysicsManager.timeScaleIndex;
                    PhysicsManager.timeScaleIndex = 0;

                    localCamera.enabled = false;
                    PhysicsManager.mainBody.TryGetComponent(out Vessel vessel);
                    vessel.controlable = false;
                }
                else
                {
                    pauseScreen.SetActive(false);
                    CursorVisible(false);

                    PhysicsManager.timeScaleIndex = lastTimeScale;

                    localCamera.enabled = true;
                    PhysicsManager.mainBody.TryGetComponent(out Vessel vessel);
                    vessel.controlable = true;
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

            CursorVisible(true);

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
            // SavesManager.Instance.saveData = new SaveData()
            // {
            //     characterName = "NONAME",
            //     date = 1
            // };
            // yield return FadeManager.Instance.Fade(FadeDirection.In, 1);

            // CursorVisible(false);

            // titleScreen.SetActive(false);
            // yield return SceneManager.LoadSceneAsync(2, LoadSceneMode.Single);

            // var playerVessel = PhysicsManager.mainBody.GetComponent<Vessel>();
            // playerVessel.controlable = false;
            // playerVessel.GetComponent<Mover>().mainEngine = true;

            // yield return FadeManager.Instance.Fade(FadeDirection.Out, 1);
            // yield return FadeManager.Instance.Fade(FadeDirection.In, FadeManager.fadeTime);

            // playerVessel.GetComponent<Mover>().mainEngine = false;

            // yield return FadeManager.Instance.Fade(FadeDirection.Out, FadeManager.fadeTime);

            // playerVessel.controlable = true;
            // HudScreen(false);
            yield return null;
        }

        private IEnumerator PlayEnumerator(int scene)
        {
            yield return FadeManager.Instance.Fade(FadeDirection.In, FadeManager.fadeTime * 2);
            yield return SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
            titleScreen.SetActive(false);
            HudScreen(true);
            yield return FadeManager.Instance.Fade(FadeDirection.Out, FadeManager.fadeTime * 2);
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