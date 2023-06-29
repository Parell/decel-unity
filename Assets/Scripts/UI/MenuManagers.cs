using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum MenuState { Title, Match, GameMenu, Config, Hud }

public class MenuManagers : MonoBehaviour
{
    public static MenuManagers instance;
    public MenuState menuState;
    public GameObject titleMenu;
    public GameObject gameMenu;
    public GameObject configMenu;
    public GameObject hudOverlay;

    private void Start()
    {
        instance = this;
        titleMenu.SetActive(true);
        gameMenu.SetActive(false);
        configMenu.SetActive(false);
        hudOverlay.SetActive(false);
    }

    private void Update()
    {
        if (TransitionManager.CurrentScene == 2)
        {
            if (Input.GetKeyDown(KeyCode.Escape) && !gameMenu.activeSelf)
            {
                GameMenu(true);
            }
        }
    }

    public void MatchMenu(bool state)
    {

    }

    public void GameMenu(bool state)
    {
        if (TransitionManager.CurrentScene == 2 && !configMenu.activeSelf)
        {
            if (state)
            {
                menuState = MenuState.GameMenu;
                gameMenu.SetActive(true);
                hudOverlay.SetActive(false);
                Cursor.lockState = CursorLockMode.None;
                Camera.main.GetComponent<LocalCamera>().lockInputs = true;
            }
            else
            {
                menuState = MenuState.Hud;
                gameMenu.SetActive(false);
                hudOverlay.SetActive(true);
                Cursor.lockState = CursorLockMode.Locked;
                Camera.main.GetComponent<LocalCamera>().lockInputs = false;
            }
        }
    }

    public void ConfigMenu(bool state)
    {
        if (TransitionManager.CurrentScene == 2)
        {
            if (state)
            {
                menuState = MenuState.Config;
                configMenu.SetActive(true);
                gameMenu.SetActive(false);
            }
            else
            {
                menuState = MenuState.GameMenu;
                configMenu.SetActive(false);
                gameMenu.SetActive(true);
            }
        }
        else if (TransitionManager.CurrentScene == 1)
        {
            if (state)
            {
                menuState = MenuState.Config;
                configMenu.SetActive(true);
                titleMenu.SetActive(false);
            }
            else
            {
                menuState = MenuState.Title;
                configMenu.SetActive(false);
                titleMenu.SetActive(true);
            }
        }
    }

    private void Hud(bool state)
    {
        if (state)
        {
            menuState = MenuState.Hud;
            hudOverlay.SetActive(true);
            Cursor.lockState = CursorLockMode.Locked;
        }
        else
        {
            hudOverlay.SetActive(false);
            Cursor.lockState = CursorLockMode.None;
        }
    }

    public void Button(string functionName)
    {
        StartCoroutine(functionName);
    }

    private IEnumerator OnStart()
    {
        yield return TransitionManager.instance.Fade(FadeDirection.In, 1);
        titleMenu.SetActive(false);
        yield return SceneManager.LoadSceneAsync(2, 0);
        Hud(true);
        yield return TransitionManager.instance.Fade(FadeDirection.Out, 1);
    }

    private IEnumerator OnExitToTitle()
    {
        yield return TransitionManager.instance.Fade(FadeDirection.In, 1);
        Hud(false);
        gameMenu.SetActive(false);
        configMenu.SetActive(false);
        yield return SceneManager.LoadSceneAsync(1, 0);
        titleMenu.SetActive(true);
        menuState = MenuState.Title;
        yield return TransitionManager.instance.Fade(FadeDirection.Out, 1);
    }

    private IEnumerator OnExitGame()
    {
        yield return TransitionManager.instance.Fade(FadeDirection.In, 1);
        Application.Quit();
        if (Application.isEditor)
        {
            yield return TransitionManager.instance.Fade(FadeDirection.Out, 1);
        }
    }
}
