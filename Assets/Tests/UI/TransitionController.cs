using System.Collections;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.SceneManagement;

public class TransitionController : MonoBehaviour
{
    public static TransitionController Instance;
    public enum FadeDirection { In, Out }
    public int previousScene;
    public int currentScene;
    [SerializeField] private CanvasGroup fade;
    [SerializeField] private GameObject spinner;
    [SerializeField] private float fadeTime = 0.5f;

    private void Start()
    {
        Instance = this;

        SceneManager.sceneLoaded += OnSceneLoaded;
        fade.alpha = 1f;
        StartCoroutine(Fade(FadeDirection.Out));
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        previousScene = currentScene;
        currentScene = SceneManager.GetActiveScene().buildIndex;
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
            fade.gameObject.SetActive(false);
            fade.alpha = 0;
        }
        else
        {
            fade.gameObject.SetActive(true);
            while (alpha <= fadeEndValue)
            {
                SetAlpha(ref alpha, fadeDirection);
                yield return null;
            }
            fade.alpha = 1;
        }
    }

    private void SetAlpha(ref float alpha, FadeDirection fadeDirection)
    {
        fade.alpha = alpha;
        alpha += Time.deltaTime * (1f / fadeTime) * ((fadeDirection == FadeDirection.Out) ? -1 : 1);
    }

    public static void LoadScene(int sceneToLoad, LoadSceneMode loadSceneMode)
    {
        SceneManager.LoadScene(sceneToLoad, loadSceneMode);
    }

    public IEnumerator FadeAndLoadScene(FadeDirection fadeDirection, int sceneToLoad, LoadSceneMode loadSceneMode)
    {
        spinner.SetActive(true);
        yield return Fade(fadeDirection);
        yield return SceneManager.LoadSceneAsync(sceneToLoad, loadSceneMode);
        yield return Fade(fadeDirection == FadeDirection.In ? FadeDirection.Out : FadeDirection.In);
        spinner.SetActive(false);
    }
}
