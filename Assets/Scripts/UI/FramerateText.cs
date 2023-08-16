using UnityEngine;
using UnityEngine.UI;

namespace Decel.UI
{
    public class FramerateText : MonoBehaviour
    {
        [SerializeField] private float refresh = 0.5f;
        private float timer;
        private Text text;

        private void Start()
        {
            text = GetComponent<Text>();
        }

        private void Update()
        {
            timer -= Time.deltaTime;
            if (timer <= 0)
            {
                text.text = string.Format("FPS {0}", Mathf.RoundToInt(1f / Time.deltaTime).ToString());
                timer = refresh;
            }
        }
    }
}