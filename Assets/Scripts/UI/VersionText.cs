using UnityEngine;
using UnityEngine.UI;

namespace Decel.UI
{
    public class VersionText : MonoBehaviour
    {
        private void Start()
        {
            GetComponent<Text>().text = Application.version;
        }
    }
}