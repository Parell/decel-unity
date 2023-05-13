using UnityEngine;
using UnityEngine.UI;

public class FpsText : MonoBehaviour
{
    [SerializeField] private float refresh = 0.5f;
    private float timer;
    private float avgFramerate;
    private Text text;

    private void Start()
    {
        text = GetComponent<Text>();
    }

    private void Update()
    {
        text.text = string.Format("{0} FPS", avgFramerate.ToString());
        float timelapse = Time.deltaTime;
        timer = timer <= 0 ? refresh : timer -= timelapse;
        if (timer <= 0) { avgFramerate = (int)(1f / timelapse); }
    }
}
