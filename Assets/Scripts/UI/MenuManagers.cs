using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

//public enum MenuState { TitleMenu, MatchMenu, GameMenu, ConfigMenu, HudOverlay }

public class MenuManagers : MonoBehaviour
{
    public static MenuManagers instance;
    //public MenuState state;
    public GameObject titleMenu;
    public GameObject gameMenu;
    public GameObject configMenu;
    public GameObject hud;

    private void Start()
    {
        instance = this;
        titleMenu.SetActive(true);
        gameMenu.SetActive(false);
        configMenu.SetActive(false);
        hud.SetActive(false);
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
                //menuState = MenuState.GameMenu;
                gameMenu.SetActive(true);
                hud.SetActive(false);
                Cursor.lockState = CursorLockMode.None;
                Camera.main.GetComponent<LocalCamera>().lockInputs = true;
            }
            else
            {
                //menuState = MenuState.HudOverlay;
                gameMenu.SetActive(false);
                hud.SetActive(true);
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
                //menuState = MenuState.ConfigMenu;
                configMenu.SetActive(true);
                gameMenu.SetActive(false);
            }
            else
            {
                //menuState = MenuState.GameMenu;
                configMenu.SetActive(false);
                gameMenu.SetActive(true);
            }
        }
        else if (TransitionManager.CurrentScene == 1)
        {
            if (state)
            {
                //menuState = MenuState.ConfigMenu;
                configMenu.SetActive(true);
                titleMenu.SetActive(false);
            }
            else
            {
                //menuState = MenuState.TitleMenu;
                configMenu.SetActive(false);
                titleMenu.SetActive(true);
            }
        }
    }

    private void Hud(bool state)
    {
        if (state)
        {
            //menuState = MenuState.HudOverlay;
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
        //menuState = MenuState.TitleMenu;
        yield return TransitionManager.instance.Fade(FadeDirection.Out, 1);
    }

    private IEnumerator OnExit()
    {
        yield return TransitionManager.instance.Fade(FadeDirection.In, 1);
        Application.Quit();
        if (Application.isEditor)
        {
            yield return TransitionManager.instance.Fade(FadeDirection.Out, 1);
        }
    }
}
