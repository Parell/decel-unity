using UnityEngine;
using UnityEngine.SceneManagement;

public class Bootstrap : MonoBehaviour
{
    private TransitionManager sceneManager;

    private void Start()
    {
        sceneManager = TransitionManager.instance;

        if (!sceneManager)
        {
            SceneManager.LoadScene(0, LoadSceneMode.Single);
        }
        else
        {
            Destroy(this);
        }
    }
}
