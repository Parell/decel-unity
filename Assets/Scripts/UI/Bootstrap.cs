using UnityEngine;
using UnityEngine.SceneManagement;

namespace Decel.UI
{
    public class Bootstrap : MonoBehaviour
    {
        private TransitionManager sceneManager;
        [SerializeField] private bool bootstrapEnabled = true;

        private void Awake()
        {
            if (bootstrapEnabled == false) { return; }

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
}