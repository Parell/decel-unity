using UnityEngine;
using UnityEngine.SceneManagement;

//[DefaultExecutionOrder(-1000)]
public class Bootstrap : MonoBehaviour
{
    private TransitionManager sceneManager;

    private void Awake()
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
