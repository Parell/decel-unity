using UnityEngine;
using Decel.Dialogue;
using UnityEngine.SceneManagement;
using System.Collections;

namespace Decel
{
    public class TutorialDialogue
    {
        public static IEnumerator BeginDialogue()
        {
            Debug.Log("Tutorial Start");

            //yield return new WaitForSecondsRealtime(1);

            Debug.Log("Dock");

            yield return FadeManager.Instance.Fade(FadeDirection.In, 1);

            yield return SceneManager.LoadSceneAsync(3, 0);

            yield return FadeManager.Instance.Fade(FadeDirection.Out, 1);
        }
    }
}
