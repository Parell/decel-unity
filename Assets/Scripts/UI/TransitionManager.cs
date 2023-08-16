using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace Decel.UI
{
    public enum FadeDirection { In, Out }

    [DefaultExecutionOrder(-10)]
    public class TransitionManager : MonoBehaviour
    {
        public static TransitionManager instance;
        [SerializeField] private CanvasGroup fade;
        [SerializeField] private int previousScene;
        [SerializeField] private int currentScene;
        private Canvas canvas;

        private void Start()
        {
            DontDestroyOnLoad(gameObject);
            instance = this;
            SceneManager.sceneLoaded += OnSceneLoaded;
            fade.alpha = 1f;
            StartCoroutine(Fade(FadeDirection.Out, 1f));
            SceneManager.LoadScene(1);
            canvas = GetComponentInChildren<Canvas>();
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

            //canvas.worldCamera = GameObject.FindGameObjectWithTag("UICamera").GetComponent<Camera>();
        }

        private void SetAlpha(ref float alpha, FadeDirection fadeDirection, float fadeTime)
        {
            fade.alpha = alpha;
            alpha += Time.deltaTime * (1f / fadeTime) * ((fadeDirection == FadeDirection.Out) ? -1 : 1);
        }

        public IEnumerator Fade(FadeDirection fadeDirection, float fadeTime)
        {
            float alpha = (fadeDirection == FadeDirection.Out) ? 1 : 0;
            float fadeEndValue = (fadeDirection == FadeDirection.Out) ? 0 : 1;
            if (fadeDirection == FadeDirection.Out)
            {
                while (alpha >= fadeEndValue)
                {
                    SetAlpha(ref alpha, fadeDirection, fadeTime);
                    yield return null;
                }
                fade.gameObject.SetActive(false);
                fade.alpha = 0;
            }
            else
            {
                fade.gameObject.SetActive(true);
                while (alpha <= fadeEndValue)
                {
                    SetAlpha(ref alpha, fadeDirection, fadeTime);
                    yield return null;
                }
                fade.alpha = 1;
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
            get { return instance.currentScene; }
        }

        public static int PreviousScene
        {
            get { return instance.previousScene; }
        }
    }
}