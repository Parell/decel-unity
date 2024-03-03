using System.Collections;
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

        private float lastTimeScale;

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
            if (FadeManager.CurrentScene != 1)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    PauseScreen(!pauseScreen.activeSelf);
                }
            }
        }

        public void HudScreen(bool state)
        {
            if (state)
            {
                hudScreen.SetActive(true);
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else
            {
                hudScreen.SetActive(false);
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        public void PauseScreen(bool state)
        {
            if (!configScreen.activeSelf && !saveLoadScreen.activeSelf)
            {
                if (FadeManager.CurrentScene != 1)
                {
                    if (state)
                    {
                        lastTimeScale = PhysicsManager.timeScale;
                        PhysicsManager.timeScale = 0;
                        pauseScreen.SetActive(true);
                        Camera.main.GetComponent<LocalCamera>().enabled = false;
                        HudScreen(false);
                    }
                    else
                    {
                        PhysicsManager.timeScale = lastTimeScale;
                        pauseScreen.SetActive(false);
                        Camera.main.GetComponent<LocalCamera>().enabled = true;
                        HudScreen(true);
                    }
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

        public void MapScreen()
        {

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

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            yield return new WaitUntil(PressAnyKey);
            yield return ExitEnumerator();
            deathScreen.SetActive(false);
        }

        private IEnumerator TitleScreen()
        {
            FadeManager.LoadScene(1, LoadSceneMode.Single);
            buttonGroup.alpha = 0f;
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

        public IEnumerator NewGameEnumerator()
        {
            SavesManager.Instance.saveData = new SaveData()
            {
                characterName = "NONAME",
                date = 1
            };
            yield return FadeManager.Instance.Fade(FadeDirection.In, 1);
            // Play music
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            titleScreen.SetActive(false);
            yield return SceneManager.LoadSceneAsync(2, LoadSceneMode.Single);

            var mainCamera = Camera.main.transform;
            var localCamera = mainCamera.GetComponent<LocalCamera>();
            //var dollyCamera = mainCamera.GetComponent<DollyCamera>();

            //localCamera.enabled = false;
            //dollyCamera.enabled = true;

            // Load state of world? Start ship engine effect

            //PhysicsManager.mainBody.bodyData.position = Vector3d.zero;
            //PhysicsManager.mainBody.bodyData.velocity = Vector3d.zero;

            //PhysicsManager.Instance.AddBody(List of object to spawn);

            var playerVessel = PhysicsManager.mainBody.GetComponent<Vessel>();
            playerVessel.controlable = false;
            playerVessel.GetComponent<Mover>().mainEngine = true;

            //openingText.SetActive(true);

            yield return FadeManager.Instance.Fade(FadeDirection.Out, 1);


            // bool DollyCameraComplete()
            // {
            //     return dollyCamera.complete == true;
            // }

            //yield return new WaitUntil(DollyCameraComplete);

            yield return FadeManager.Instance.Fade(FadeDirection.In, FadeManager.fadeTime);

            playerVessel.GetComponent<Mover>().mainEngine = false;
            //openingText.SetActive(false);
            //dollyCamera.enabled = false;
            //localCamera.enabled = true;

            yield return FadeManager.Instance.Fade(FadeDirection.Out, FadeManager.fadeTime);

            playerVessel.controlable = true;
            HudScreen(false);

            //PhysicsManager.timeScale = 0;

            //StartCoroutine(TutorialDialogue.BeginDialogue());
        }

        public IEnumerator PlayEnumerator(int scene)
        {
            yield return FadeManager.Instance.Fade(FadeDirection.In, FadeManager.fadeTime);
            titleScreen.SetActive(false);
            yield return SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
            HudScreen(true);
            yield return FadeManager.Instance.Fade(FadeDirection.Out, FadeManager.fadeTime);
        }

        public IEnumerator QuitEnumerator()
        {
            yield return FadeManager.Instance.Fade(FadeDirection.In, FadeManager.fadeTime * 2);
            Application.Quit();
            if (Application.isEditor)
            {
                yield return FadeManager.Instance.Fade(FadeDirection.Out, FadeManager.fadeTime);
            }
        }

        public IEnumerator ExitEnumerator()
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