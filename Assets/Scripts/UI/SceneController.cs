using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class SceneController : MonoBehaviour
{
    public static SceneController Instance;

    public enum FadeDirection { In, Out }
    [SerializeField] private int previousScene;
    [SerializeField] private int currentScene;
    [SerializeField] private CanvasGroup fadeImage;
    [SerializeField] private float fadeTime = 0.5f;

    private void Start()
    {
        DontDestroyOnLoad(this);
        Instance = this;

        SceneManager.sceneLoaded += OnSceneLoaded;
        fadeImage.alpha = 1f;
        StartCoroutine(Fade(FadeDirection.Out));

        SceneManager.LoadScene(1);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        previousScene = currentScene;
        currentScene = SceneManager.GetActiveScene().buildIndex;

        Application.targetFrameRate = 50;

        if (!FindObjectOfType<EventSystem>())
        {
            var newObject = new GameObject("EventSystem");

            newObject.AddComponent<EventSystem>();
            newObject.AddComponent<StandaloneInputModule>().forceModuleActive = true;
        }
    }

    public IEnumerator Fade(FadeDirection fadeDirection)
    {
        float alpha = (fadeDirection == FadeDirection.Out) ? 1 : 0;
        float fadeEndValue = (fadeDirection == FadeDirection.Out) ? 0 : 1;
        if (fadeDirection == FadeDirection.Out)
        {
            while (alpha >= fadeEndValue)
            {
                SetAlpha(ref alpha, fadeDirection);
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
                SetAlpha(ref alpha, fadeDirection);
                yield return null;
            }
            fadeImage.alpha = 1;
        }
    }

    private void SetAlpha(ref float alpha, FadeDirection fadeDirection)
    {
        fadeImage.alpha = alpha;
        alpha += Time.deltaTime * (1f / fadeTime) * ((fadeDirection == FadeDirection.Out) ? -1 : 1);
    }

    public static void LoadScene(int sceneToLoad, LoadSceneMode loadSceneMode)
    {
        SceneManager.LoadScene(sceneToLoad, loadSceneMode);
    }

    public IEnumerator FadeAndLoadScene(FadeDirection fadeDirection, int sceneToLoad, LoadSceneMode loadSceneMode)
    {
        yield return Fade(fadeDirection);
        yield return SceneManager.LoadSceneAsync(sceneToLoad, loadSceneMode);
        yield return Fade(fadeDirection == FadeDirection.In ? FadeDirection.Out : FadeDirection.In);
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
