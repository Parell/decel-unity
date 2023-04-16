using System.Collections;
using UnityEngine;

public class MenuUI : MonoBehaviour
{
    public static MenuUI Instance;

    [SerializeField] private GameObject mainMenu;
    [SerializeField] private GameObject configMenu;
    [SerializeField] private GameObject pauseMenu;
    [SerializeField] private GameObject hudMenu;
    [HideInInspector] public bool inPauseMenu;
    [HideInInspector] public bool inGame;

    private void Start()
    {
        Instance = this;
    }

    private void Update()
    {
        if (SceneController.CurrentScene == 2) { inGame = true; }
        else { inGame = false; }

        if (Input.GetKeyDown(KeyCode.Escape) && inGame)
        {
            SetPauseMenu(!pauseMenu.activeSelf);
        }

        if (inPauseMenu == true)
        {
            hudMenu.SetActive(false);
        }

        if (inPauseMenu || !inGame)
        {
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }
        else
        {
            Cursor.visible = false;
            Cursor.lockState = CursorLockMode.Locked;
        }
    }

    public void SetConfigMenu(bool state)
    {
        if (inGame == true)
        {
            configMenu.SetActive(state);
            pauseMenu.SetActive(!state);
        }
        else
        {
            configMenu.SetActive(state);
            mainMenu.SetActive(!state);
        }
    }

    public void SetPauseMenu(bool state)
    {
        if (inGame == false) { return; }

        if (state == true)
        {
            pauseMenu.SetActive(true);
            hudMenu.SetActive(false);
            inPauseMenu = true;
        }
        else
        {
            pauseMenu.SetActive(false);
            hudMenu.SetActive(true);
            inPauseMenu = false;
        }
    }

    public void Button(string functionName)
    {
        StartCoroutine(functionName);
    }

    private IEnumerator OnStart()
    {
        mainMenu.SetActive(false);
        yield return SceneController.Instance.FadeAndLoadScene(SceneController.FadeDirection.In, 2, 0);
        hudMenu.SetActive(true);
    }

    private IEnumerator OnExit()
    {
        pauseMenu.SetActive(false);
        inPauseMenu = false;
        hudMenu.SetActive(false);
        yield return SceneController.Instance.FadeAndLoadScene(SceneController.FadeDirection.In, 1, 0);
        mainMenu.SetActive(true);
    }

    private IEnumerator OnQuit()
    {
        yield return SceneController.Instance.Fade(SceneController.FadeDirection.In);
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}
