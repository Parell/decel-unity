using UnityEngine;
using UnityEngine.UI;

public class VersionText : MonoBehaviour
{
    private Text text;

    private void Start()
    {
        text = GetComponent<Text>();
        text.text = Application.version;
    }
}
