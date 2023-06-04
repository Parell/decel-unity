using UnityEngine;
using UnityEngine.SceneManagement;

public class Bootstrap : MonoBehaviour
{
    private SceneManager sceneManager;

    private void Start()
    {
        sceneManager = SceneManager.instance;

        if (!sceneManager)
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene(0, LoadSceneMode.Single);
        }
        else
        {
            Destroy(this);
        }
    }
}
