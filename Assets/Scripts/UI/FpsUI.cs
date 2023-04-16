using UnityEngine;
using UnityEngine.UI;

public class FpsUI : MonoBehaviour
{
    [SerializeField] private float timer;
    [SerializeField] private float refresh = 0.5f;
    [SerializeField] private float avgFramerate;
    [SerializeField] private Text text;

    private void Update()
    {
        text.text = string.Format("{0} FPS", avgFramerate.ToString());
        float timelapse = Time.deltaTime;
        timer = timer <= 0 ? refresh : timer -= timelapse;
        if (timer <= 0) { avgFramerate = (int)(1f / timelapse); }
    }
}
