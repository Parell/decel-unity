using UnityEngine;
using UnityEngine.UI;

public class VersionText : MonoBehaviour
{
    private void Start()
    {
        GetComponent<Text>().text = Application.version;
    }
}
