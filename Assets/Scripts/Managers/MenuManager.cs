using System.Collections;
using UnityEngine;

public class MenuManager : MonoBehaviour
{
    public static MenuManager instance;
    public enum MenuStates { Title, Match, Map, Pause, Config, Hud }
    public MenuStates menuState;
    [SerializeField] private GameObject titleMenu;
    [SerializeField] private GameObject matchMenu;
    [SerializeField] private GameObject mapMenu;
    [SerializeField] private GameObject pauseMenu;
    [SerializeField] private GameObject configMenu;
    [SerializeField] private GameObject hud;

    private void Start()
    {
        instance = this;
        titleMenu.SetActive(true);
        matchMenu.SetActive(false);
        mapMenu.SetActive(false);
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
                SetMenu("Pause<true>");
            }
        }

        bool state = !mapMenu.activeSelf;
        if (Input.GetKeyDown(KeyCode.M))
        {
            SetMenu("Map<" + state.ToString() + ">");
        }
    }

    public void SetMenu(string command)
    {
        command = command.ToLower();
        bool toggle;
        if (command.EndsWith("<true>"))
        {
            toggle = true;
            command = command.Replace("<true>", "");
        }
        else if (command.EndsWith("<false>"))
        {
            toggle = false;
            command = command.Replace("<false>", "");
        }
        else
        {
            Debug.Log("No toggle state <true...false>");
            return;
        }

        if (command == MenuStates.Title.ToString().ToLower())
        {
            menuState = MenuStates.Title;
            titleMenu.SetActive(toggle);
        }
        else if (command == MenuStates.Match.ToString().ToLower())
        {
            menuState = MenuStates.Match;
            MatchMenu(toggle);
        }
        else if (command == MenuStates.Map.ToString().ToLower())
        {
            menuState = MenuStates.Map;
            MapMenu(toggle);
        }
        else if (command == MenuStates.Pause.ToString().ToLower())
        {
            menuState = MenuStates.Pause;
            PauseMenu(toggle);
        }
        else if (command == MenuStates.Config.ToString().ToLower())
        {
            menuState = MenuStates.Config;
            ConfigMenu(toggle);
        }
        else if (command == MenuStates.Hud.ToString().ToLower())
        {
            menuState = MenuStates.Hud;
            Hud(toggle);
        }
        else
        {
            Debug.Log("No menu by the name: " + command);
            return;
        }
    }

    private void MatchMenu(bool state)
    {

    }

    private void MapMenu(bool state)
    {
        if (SceneManager.CurrentScene != 2) { return; }

        if (state)
        {
            mapMenu.SetActive(true);
            pauseMenu.SetActive(false);
            hud.SetActive(false);
            CursorManager.instance.LockState(false);
            StateManager.instance.MapMode(true);
        }
        else
        {
            mapMenu.SetActive(false);
            pauseMenu.SetActive(false);
            hud.SetActive(true);
            CursorManager.instance.LockState(true);
            StateManager.instance.MapMode(false);
        }
    }

    private void PauseMenu(bool state)
    {
        if (SceneManager.CurrentScene != 2) { return; }

        if (state)
        {
            menuState = MenuStates.Pause;
            pauseMenu.SetActive(true);
            hud.SetActive(false);
            CursorManager.instance.LockState(false);
        }
        else
        {
            menuState = MenuStates.Hud;
            pauseMenu.SetActive(false);
            hud.SetActive(true);
            CursorManager.instance.LockState(true);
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
