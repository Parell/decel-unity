using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace Decel
{
    public enum FadeDirection { In, Out }
    public class TransitionManager : MonoBehaviour
    {
        public static TransitionManager Instance { get; private set; }
        [SerializeField] private CanvasGroup loadingScreen;
        [SerializeField] private int sceneToLoadOnStart = 1;
        [SerializeField] private int previousScene;
        [SerializeField] private int currentScene;

        private void Start()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;

            StartCoroutine(Fade(FadeDirection.Out, 1f));
            SceneManager.LoadScene(sceneToLoadOnStart);
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            previousScene = currentScene;
            currentScene = SceneManager.GetActiveScene().buildIndex;

            if (!FindObjectOfType<EventSystem>())
            {
                var newObject = new GameObject("EventSystem");
                newObject.AddComponent<EventSystem>();
                newObject.AddComponent<StandaloneInputModule>().forceModuleActive = true;
            }
        }

        private void SetAlpha(ref float alpha, FadeDirection fadeDirection, float fadeTime)
        {
            loadingScreen.alpha = alpha;
            alpha += Time.deltaTime * (1f / fadeTime) * ((fadeDirection == FadeDirection.Out) ? -1 : 1);
        }

        public IEnumerator Fade(FadeDirection fadeDirection, float fadeTime)
        {
            loadingScreen.gameObject.SetActive(true);
            loadingScreen.alpha = fadeDirection == FadeDirection.Out ? 1 : 0;
            float alpha = (fadeDirection == FadeDirection.Out) ? 1 : 0;
            float fadeEndValue = (fadeDirection == FadeDirection.Out) ? 0 : 1;
            if (fadeDirection == FadeDirection.Out)
            {
                while (alpha >= fadeEndValue)
                {
                    SetAlpha(ref alpha, fadeDirection, fadeTime);
                    yield return null;
                }
                loadingScreen.gameObject.SetActive(false);
                loadingScreen.alpha = 0;
            }
            else
            {
                loadingScreen.gameObject.SetActive(true);
                while (alpha <= fadeEndValue)
                {
                    SetAlpha(ref alpha, fadeDirection, fadeTime);
                    yield return null;
                }
                loadingScreen.alpha = 1;
            }
        }

        public static void LoadScene(int sceneToLoad, LoadSceneMode loadSceneMode)
        {
            SceneManager.LoadScene(sceneToLoad, loadSceneMode);
        }

        public IEnumerator FadeAndLoadScene(FadeDirection fadeDirection, int sceneToLoad, LoadSceneMode loadSceneMode, float fadeTime)
        {
            yield return Fade(fadeDirection, fadeTime);
            yield return SceneManager.LoadSceneAsync(sceneToLoad, loadSceneMode);
            yield return Fade(fadeDirection == FadeDirection.In ? FadeDirection.Out : FadeDirection.In, fadeTime);
        }

        public static int CurrentScene
        {
            get { return Instance.currentScene; }
        }

        public static int PreviousScene
        {
            get { return Instance.previousScene; }
        }
    }
}