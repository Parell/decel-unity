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
        [SerializeField] private GameObject deathScreen;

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
            if (MissionManager.IsPlaying || deathScreen.activeSelf)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                PauseScreen(!pauseScreen.activeSelf);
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

        public void ToGameFocused(bool state)
        {
            if (FadeManager.CurrentScene == 2)
            {
                if (state)
                {
                    CursorVisible(false);
                    if (PhysicsManager.Instance != null)
                    {
                        PhysicsManager.timeScaleIndex = 1;
                    }
                    // FindObjectOfType<LocalCamera>(true).enabled = false;
                    // if (PhysicsManager.mainBody.TryGetComponent(out Vessel vessel))
                    // {
                    //     vessel.controlable = false;
                    // }
                }
                else
                {
                    CursorVisible(true);
                    if (PhysicsManager.Instance != null)
                    {
                        PhysicsManager.timeScaleIndex = 0;
                    }
                    // FindObjectOfType<LocalCamera>(true).enabled = false;
                    // if (PhysicsManager.mainBody.TryGetComponent(out Vessel vessel))
                    // {
                    //     vessel.controlable = false;
                    // }
                }
            }
        }

        public void HudScreen(bool state)
        {
            if (state)
            {
                hudScreen.SetActive(true);
                ToGameFocused(true);
            }
            else
            {
                hudScreen.SetActive(false);
                ToGameFocused(false);
            }
        }

        public void SetHudVisible(bool state)
        {
            hudScreen.SetActive(state);
        }

        public bool PauseVisible
        {
            get { return pauseScreen.activeSelf; }
        }

        public void SetPauseVisible(bool state)
        {
            pauseScreen.SetActive(state);
        }

        public void PauseScreen(bool state)
        {
            if (MissionManager.IsPlaying || deathScreen.activeSelf)
            {
                return;
            }

            if (!configScreen.activeSelf && !saveLoadScreen.activeSelf && FadeManager.CurrentScene != 1)
            {
                if (state)
                {
                    pauseScreen.SetActive(true);
                    ToGameFocused(false);
                }
                else
                {
                    pauseScreen.SetActive(false);
                    ToGameFocused(true);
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
            pauseScreen.SetActive(false);

            yield return FadeManager.Instance.Fade(FadeDirection.In, FadeManager.fadeTime * 4);
            deathScreen.SetActive(true);
            hudScreen.SetActive(false);
            yield return FadeManager.Instance.Fade(FadeDirection.Out, FadeManager.fadeTime * 2);

            //CursorVisible(true);

            while (Input.GetKey(KeyCode.Space))
            {
                yield return null;
            }

            yield return new WaitUntil(() => Input.GetKeyDown(KeyCode.Space));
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
                ToGameFocused(false);
                yield return FadeManager.Instance.Fade(FadeDirection.Out, FadeManager.fadeTime);
            }
            else
            {
                yield return FadeManager.Instance.Fade(FadeDirection.In, FadeManager.fadeTime);
                saveLoadScreen.SetActive(false);
                ToGameFocused(true);
                yield return FadeManager.Instance.Fade(FadeDirection.Out, FadeManager.fadeTime);
            }
        }

        private IEnumerator PlayEnumerator(int scene)
        {
            yield return FadeManager.Instance.Fade(FadeDirection.In, FadeManager.fadeTime * 2);
            yield return SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
            titleScreen.SetActive(false);
            PoolManager.ClearAllPools();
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
            Time.timeScale = 1;
            titleScreen.SetActive(true);
            StartCoroutine(TitleScreen());
        }
    }
}
