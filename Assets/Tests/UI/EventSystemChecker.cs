using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class EventSystemChecker : MonoBehaviour
{
    private void Start()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!FindObjectOfType<EventSystem>())
        {
            var newObject = new GameObject("EventSystem");

            newObject.AddComponent<EventSystem>();
            newObject.AddComponent<StandaloneInputModule>().forceModuleActive = true;
        }
    }
}