using UnityEngine;
using UnityEngine.UI;

namespace Decel
{
    public enum IndicatorType
    {
        Box,
        Arrow
    }

    public class Indicator : MonoBehaviour
    {
        [SerializeField] private IndicatorType indicatorType;
        private Image indicatorImage;
        [SerializeField] private Image directionImage;
        private Text text;

        private void Awake()
        {
            indicatorImage = GetComponent<Image>();
            text = GetComponentInChildren<Text>();
        }

        public void SetIndicatorImageColor(Color color)
        {
            indicatorImage.color = color;
        }

        public void SetDirectionImageColor(Color color)
        {
            directionImage.color = color;
        }

        public void SetText(float distance, float velocity, string label)
        {
            text.text = "";

            if (label != "")
            {
                text.text += label + "\n";
            }

            if (distance >= 1e3f)
            {
                text.text += (distance / 1000).ToString("###0.0") + "km" + "\n";
            }
            else
            {
                text.text += distance.ToString("###0") + "m" + "\n";
            }

            if (velocity >= 1e3f)
            {
                text.text += velocity >= 0 ? (velocity / 1000).ToString("###0.0") + "km/s" : "";
            }
            else
            {
                text.text += velocity >= 0 ? velocity.ToString("###0") + "m/s" : "";
            }
        }

        public void SetTextRotation(Quaternion rotation)
        {
            text.rectTransform.rotation = rotation;
        }

        public void Activate(bool value)
        {
            if (value)
            {
                gameObject.SetActive(true);
            }
            else
            {
                PoolManager.Deallocate(gameObject);
            }
        }

        public bool active
        {
            get { return gameObject.activeInHierarchy; }
        }

        public IndicatorType type
        {
            get { return indicatorType; }
        }
    }
}
