using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Decel
{
    public class MenuManager : MonoBehaviour
    {
        public static MenuManager Instance { get; private set; }
        public GameObject titleMenu;
        [SerializeField] private CanvasGroup buttonGroup;
        [SerializeField] private GameObject configMenu;
        [SerializeField] private GameObject gameMenu;
        public GameObject savesMenu;
        [SerializeField] private GameObject hud;

        private float lastTimeScale;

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
            if (FadeManager.CurrentScene != 1)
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
                if (FadeManager.CurrentScene != 1)
                {
                    if (state)
                    {
                        lastTimeScale = PhysicsManager.timeScale;
                        PhysicsManager.timeScale = 0;
                        gameMenu.SetActive(true);
                        Hud(false);
                    }
                    else
                    {
                        PhysicsManager.timeScale = lastTimeScale;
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
            FadeManager.LoadScene(1, LoadSceneMode.Single);
            buttonGroup.alpha = 0f;
            yield return FadeManager.Instance.Fade(FadeDirection.Out, FadeManager.fadeTime * 4);
            yield return FadeManager.Fade(buttonGroup, FadeDirection.In, FadeManager.fadeTime * 2);
        }

        private IEnumerator ConfigMenuEnumerator(bool state)
        {
            if (state)
            {
                yield return FadeManager.Instance.Fade(FadeDirection.In, FadeManager.fadeTime);
                configMenu.SetActive(true);
                yield return FadeManager.Instance.Fade(FadeDirection.Out, FadeManager.fadeTime);
            }
            else
            {
                yield return FadeManager.Instance.Fade(FadeDirection.In, FadeManager.fadeTime);
                configMenu.SetActive(false);
                yield return FadeManager.Instance.Fade(FadeDirection.Out, FadeManager.fadeTime);
            }
        }

        private IEnumerator SavesMenuEnumerator(bool state)
        {
            if (state)
            {
                yield return FadeManager.Instance.Fade(FadeDirection.In, FadeManager.fadeTime);
                savesMenu.SetActive(true);
                yield return FadeManager.Instance.Fade(FadeDirection.Out, FadeManager.fadeTime);
            }
            else
            {
                yield return FadeManager.Instance.Fade(FadeDirection.In, FadeManager.fadeTime);
                savesMenu.SetActive(false);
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
            titleMenu.SetActive(false);
            yield return SceneManager.LoadSceneAsync(2, 0);

            var mainCamera = Camera.main.transform;
            var localCamera = mainCamera.GetComponent<LocalCamera>();
            var dollyCamera = mainCamera.GetComponent<DollyCamera>();

            localCamera.enabled = false;
            dollyCamera.enabled = true;

            // Load state of world? Start ship engine effect

            //PhysicsManager.mainBody.bodyData.position = Vector3d.zero;
            //PhysicsManager.mainBody.bodyData.velocity = Vector3d.zero;

            //PhysicsManager.Instance.AddBody(List of object to spawn);

            var playerVessel = PhysicsManager.mainBody.GetComponent<Vessel>();
            playerVessel.controlable = false;
            playerVessel.GetComponent<Mover>().mainEngine = true;

            //openingText.SetActive(true);

            yield return FadeManager.Instance.Fade(FadeDirection.Out, 1);


            bool DollyCameraComplete()
            {
                return dollyCamera.complete == true;
            }

            yield return new WaitUntil(DollyCameraComplete);

            yield return FadeManager.Instance.Fade(FadeDirection.In, FadeManager.fadeTime);

            playerVessel.GetComponent<Mover>().mainEngine = false;
            //openingText.SetActive(false);
            dollyCamera.enabled = false;
            localCamera.enabled = true;

            yield return FadeManager.Instance.Fade(FadeDirection.Out, FadeManager.fadeTime);

            playerVessel.controlable = true;
            Hud(false);

            //PhysicsManager.timeScale = 0;

            //StartCoroutine(TutorialDialogue.BeginDialogue());
        }

        public IEnumerator PlayEnumerator(int scene)
        {
            yield return FadeManager.Instance.Fade(FadeDirection.In, FadeManager.fadeTime);
            titleMenu.SetActive(false);
            yield return SceneManager.LoadSceneAsync(scene, 0);
            Hud(true);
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
            Hud(false);
            gameMenu.SetActive(false);
            yield return SceneManager.LoadSceneAsync(1, 0);
            titleMenu.SetActive(true);
            StartCoroutine(TitleMenu());
        }
    }
}