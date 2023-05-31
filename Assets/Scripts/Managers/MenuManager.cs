using System.Collections;
using UnityEngine;

public class MenuManager : MonoBehaviour
{
    public static MenuManager instance;
    public enum MenuStates { Title, Match, Pause, Config, Hud }
    public MenuStates menuState;
    public GameObject titleMenu;
    public GameObject matchMenu;
    public GameObject pauseMenu;
    public GameObject configMenu;
    public GameObject hud;

    private void Start()
    {
        instance = this;
        titleMenu.SetActive(true);
        matchMenu.SetActive(false);
        pauseMenu.SetActive(false);
        configMenu.SetActive(false);
        hud.SetActive(false);
    }

    private void Update()
    {
        if (SceneManager.CurrentScene != 2 && menuState == MenuStates.Config) { return; }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (!pauseMenu.activeSelf)
            {
                PauseMenu(true);
            }
        }
    }

    public void MatchMenu(bool state)
    {

    }

    public void PauseMenu(bool state)
    {
        if (SceneManager.CurrentScene != 2) { return; }

        if (state)
        {
            menuState = MenuStates.Pause;
            pauseMenu.SetActive(true);
            hud.SetActive(false);
            Cursor.lockState = CursorLockMode.None;
            Camera.main.GetComponent<LocalCamera>().lockInputs = true;
        }
        else
        {
            menuState = MenuStates.Hud;
            pauseMenu.SetActive(false);
            hud.SetActive(true);
            Cursor.lockState = CursorLockMode.Locked;
            Camera.main.GetComponent<LocalCamera>().lockInputs = false;
        }
    }

    public void ConfigMenu(bool state)
    {
        if (SceneManager.CurrentScene == 2)
        {
            if (state)
            {
                menuState = MenuStates.Config;
                configMenu.SetActive(true);
                pauseMenu.SetActive(false);
            }
            else
            {
                menuState = MenuStates.Pause;
                configMenu.SetActive(false);
                pauseMenu.SetActive(true);
            }
        }
        else if (SceneManager.CurrentScene == 1)
        {
            if (state)
            {
                menuState = MenuStates.Config;
                configMenu.SetActive(true);
                titleMenu.SetActive(false);
            }
            else
            {
                menuState = MenuStates.Title;
                configMenu.SetActive(false);
                titleMenu.SetActive(true);
            }
        }
    }

    private void Hud(bool state)
    {
        if (state)
        {
            menuState = MenuStates.Hud;
            hud.SetActive(true);
            Cursor.lockState = CursorLockMode.Locked;
        }
        else
        {
            hud.SetActive(false);
            Cursor.lockState = CursorLockMode.None;
        }
    }

    public void Button(string functionName)
    {
        StartCoroutine(functionName);
    }

    private IEnumerator OnStart()
    {
        yield return SceneManager.instance.Fade(SceneManager.FadeDirection.In, 1);
        titleMenu.SetActive(false);
        yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(2, 0);
        Hud(true);
        yield return SceneManager.instance.Fade(SceneManager.FadeDirection.Out, 1);
    }

    private IEnumerator OnExit()
    {
        yield return SceneManager.instance.Fade(SceneManager.FadeDirection.In, 1);
        Hud(false);
        pauseMenu.SetActive(false);
        configMenu.SetActive(false);
        yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(1, 0);
        titleMenu.SetActive(true);
        menuState = MenuStates.Title;
        yield return SceneManager.instance.Fade(SceneManager.FadeDirection.Out, 1);
    }

    private IEnumerator OnQuit()
    {
        yield return SceneManager.instance.Fade(SceneManager.FadeDirection.In, 1);
        Application.Quit();
#if UNITY_EDITOR
        yield return SceneManager.instance.Fade(SceneManager.FadeDirection.Out, 1);
#endif
    }
}
