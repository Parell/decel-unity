using System.Collections;
using UnityEngine;

public class MenuManager : MonoBehaviour
{
    public static MenuManager instance;
    public enum MenuStates { Title, Match, Pause, Config, Hud }
    public MenuStates menuState;
    [SerializeField] private GameObject titleMenu;
    [SerializeField] private GameObject matchMenu;
    [SerializeField] private GameObject pauseMenu;
    [SerializeField] private GameObject configMenu;
    [SerializeField] private GameObject hud;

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
        if (Input.GetKeyDown(KeyCode.Escape) &&
            SceneManager.CurrentScene == 2 && menuState != MenuStates.Config)
        {
            if (pauseMenu.activeSelf)
            {
                SetMenu("Pause<false>");
            }
            else
            {
                SetMenu("Pause<true>");
            }
        }
    }

    public void SetMenu(string menuNameAndState)
    {
        int state = -1;
        menuNameAndState = menuNameAndState.ToLower();
        bool toggle = false;
        bool isToggleAssigned = false;
        if (menuNameAndState.EndsWith("<true>"))
        {
            toggle = true;
            menuNameAndState = menuNameAndState.Replace("<true>", "");
            isToggleAssigned = true;
        }
        else if (menuNameAndState.EndsWith("<false>"))
        {
            toggle = false;
            menuNameAndState = menuNameAndState.Replace("<false>", "");
            isToggleAssigned = true;
        }
        else
        {
            Debug.Log("No toggle state <true...false>");
            state = -1;
            isToggleAssigned = false;
        }

        if (menuNameAndState == MenuStates.Title.ToString().ToLower())
        {
            state = (int)MenuStates.Title;
        }
        else if (menuNameAndState == MenuStates.Match.ToString().ToLower())
        {
            state = (int)MenuStates.Match;
        }
        else if (menuNameAndState == MenuStates.Pause.ToString().ToLower())
        {
            state = (int)MenuStates.Pause;
        }
        else if (menuNameAndState == MenuStates.Config.ToString().ToLower())
        {
            state = (int)MenuStates.Config;
        }
        else if (menuNameAndState == MenuStates.Hud.ToString().ToLower())
        {
            state = (int)MenuStates.Hud;
        }

        if (!isToggleAssigned) { return; }
        //string debugMessage = "menuState" + " : " + state + " : " + toggle;
        if (state == -1)
        {
            Debug.Log("No menu by the name: " + menuNameAndState);
            return;
        }
        else if (state == 0)
        {
            //Debug.Log(debugMessage);
            titleMenu.SetActive(toggle);
        }
        else if (state == 1)
        {
            //Debug.Log(debugMessage);
            MatchMenu(toggle);
        }
        else if (state == 2)
        {
            //Debug.Log(debugMessage);
            PauseMenu(toggle);
        }
        else if (state == 3)
        {
            //Debug.Log(debugMessage);
            ConfigMenu(toggle);
        }
        else if (state == 4)
        {
            //Debug.Log(debugMessage);
            Hud(toggle);
        }
    }

    private void MatchMenu(bool state)
    {
        
    }

    private void PauseMenu(bool state)
    {
        if (SceneManager.CurrentScene != 2) { return; }

        if (state)
        {
            menuState = MenuStates.Pause;
            pauseMenu.SetActive(true);
            hud.SetActive(false);
        }
        else
        {
            menuState = MenuStates.Hud;
            pauseMenu.SetActive(false);
            hud.SetActive(true);
        }
    }

    private void ConfigMenu(bool state)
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
        }
        else
        {
            hud.SetActive(false);
        }
    }

    public void Button(string functionName)
    {
        StartCoroutine(functionName);
    }

    private IEnumerator OnStart()
    {
        yield return SceneManager.instance.Fade(SceneManager.FadeDirection.In, 1);
        SetMenu("Title<false>");
        yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(2, 0);
        SetMenu("Hud<true>");
        yield return SceneManager.instance.Fade(SceneManager.FadeDirection.Out, 1);
    }

    private IEnumerator OnExit()
    {
        yield return SceneManager.instance.Fade(SceneManager.FadeDirection.In, 1);
        SetMenu("Hud<false>");
        pauseMenu.SetActive(false);
        configMenu.SetActive(false);
        yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(1, 0);
        SetMenu("Title<true>");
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
