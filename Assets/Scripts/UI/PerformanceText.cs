using UnityEngine;
using UnityEngine.UI;

namespace Decel
{
    public class PerformanceText : MonoBehaviour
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
                text.text = string.Format("{0}      {1}ms",
                Mathf.RoundToInt(1f / Time.deltaTime).ToString(), 0/*, UnityEngine.Mathd.Round(NetworkTime.rtt * 1000)*/);
                timer = refresh;
            }
        }
    }
}