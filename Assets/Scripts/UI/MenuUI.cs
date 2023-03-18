using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MenuUI : MonoBehaviour
{
    [SerializeField] private GameObject tint;
    [SerializeField] private GameObject menu;
    [SerializeField] private GameObject hud;
    [SerializeField] private GameObject options;
    [SerializeField] private GameObject pauseMenu;
    [SerializeField] private bool inGame;

    private void Update()
    {
        if (Input.GetKeyUp(KeyCode.Escape) && !menu.activeSelf && !options.activeSelf)
        {
            TogglePause(!pauseMenu.activeSelf);
            ToggleTint(pauseMenu.activeSelf);
        }
    }

    public void PlayButton()
    {
        StartCoroutine(OnPlay());
    }

    public IEnumerator OnPlay()
    {
        ToggleMenu(false);

        yield return TransitionController.Instance.FadeAndLoadScene(TransitionController.FadeDirection.In, 2, LoadSceneMode.Single);

        ToggleHud(true);
        inGame = true;
    }

    public void TogglePause(bool state)
    {
        pauseMenu.SetActive(state);
    }

    public void ToggleTint(bool state)
    {
        tint.SetActive(state);
    }

    public void ToggleMenu(bool state)
    {
        menu.SetActive(state);
    }

    public void ToggleHud(bool state)
    {
        hud.SetActive(state);
    }

    public void ToggleOptions(bool state)
    {
        options.SetActive(state);

        if (inGame)
        {
            TogglePause(true);
        }
        else
        {
            ToggleMenu(true);
            ToggleTint(false);
        }
    }

    public void ExitButton()
    {
        StartCoroutine(OnExit());
    }

    public IEnumerator OnExit()
    {
        inGame = false;
        ToggleHud(false);
        TogglePause(false);
        ToggleTint(false);

        yield return TransitionController.Instance.FadeAndLoadScene(TransitionController.FadeDirection.In, 1, LoadSceneMode.Single);

        ToggleMenu(true);
    }

    public void QuitButton()
    {
        Debug.Log("Application quit!"); //☺
        StartCoroutine(OnQuit());
    }

    private IEnumerator OnQuit()
    {
        yield return TransitionController.Instance.Fade(TransitionController.FadeDirection.In);

        Application.Quit();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}
