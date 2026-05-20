using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Decel
{
    public class Bootstrapper : MonoBehaviour
    {
        [SerializeField] private new bool enabled = true;
        private static bool bootstrapped;

        private void Awake()
        {
            if (!enabled || bootstrapped)
            {
                Destroy(gameObject);
                return;
            }

            bootstrapped = true;
            DontDestroyOnLoad(gameObject);
            StartCoroutine(BootAndPlay());
        }

        private IEnumerator BootAndPlay()
        {
            if (SceneManager.GetActiveScene().buildIndex != 0)
            {
                SceneManager.LoadScene(0, LoadSceneMode.Single);
            }

            while (SceneManager.GetActiveScene().buildIndex != 0)
            {
                yield return null;
            }

            while (FadeManager.Instance == null || MenuManager.Instance == null || SavesManager.Instance == null)
            {
                yield return null;
            }

            var path = SavesManager.Path(0);
            if (FileManager.Exists(path))
            {
                SavesManager.Instance.saveData = FileManager.Load<SaveData>(path);
            }
            else
            {
                SavesManager.Instance.saveData = default;
            }

            MenuManager.Instance.Play(2);
            Destroy(gameObject);
        }
    }
}
