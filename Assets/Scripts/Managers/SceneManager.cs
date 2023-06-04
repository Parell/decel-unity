using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class SceneManager : MonoBehaviour
{
    public static SceneManager instance;

    public bool bootstrap;
    public enum FadeDirection { In, Out }
    private int previousScene;
    private int currentScene;
    [SerializeField] private CanvasGroup fadeImage;

    private void Awake()
    {
        instance = this;
        DontDestroyOnLoad(gameObject);
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        fadeImage.alpha = 1f;
        StartCoroutine(Fade(FadeDirection.Out, 1f));
        UnityEngine.SceneManagement.SceneManager.LoadScene("Title");
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        previousScene = currentScene;
        currentScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex;

        if (!FindObjectOfType<EventSystem>())
        {
            var newObject = new GameObject("EventSystem");

            newObject.AddComponent<EventSystem>();
            newObject.AddComponent<StandaloneInputModule>().forceModuleActive = true;
        }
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
            fadeImage.gameObject.SetActive(false);
            fadeImage.alpha = 0;
        }
        else
        {
            fadeImage.gameObject.SetActive(true);
            while (alpha <= fadeEndValue)
            {
                SetAlpha(ref alpha, fadeDirection, fadeTime);
                yield return null;
            }
            fadeImage.alpha = 1;
        }
    }

    private void SetAlpha(ref float alpha, FadeDirection fadeDirection, float fadeTime)
    {
        fadeImage.alpha = alpha;
        alpha += Time.deltaTime * (1f / fadeTime) * ((fadeDirection == FadeDirection.Out) ? -1 : 1);
    }

    public static void LoadScene(int sceneToLoad, LoadSceneMode loadSceneMode)
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene(sceneToLoad, loadSceneMode);
    }

    public IEnumerator FadeAndLoadScene(FadeDirection fadeDirection, int sceneToLoad, LoadSceneMode loadSceneMode, float fadeTime)
    {
        yield return Fade(fadeDirection, fadeTime);
        yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(sceneToLoad, loadSceneMode);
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