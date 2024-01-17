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
        private Text text;

        private void Awake()
        {
            indicatorImage = gameObject.GetComponent<Image>();
            text = gameObject.GetComponentInChildren<Text>();
        }

        public void SetImageColor(Color color)
        {
            indicatorImage.color = color;
        }

        public void SetText(float distance, float velocity)
        {
            if (distance >= 1e3f)
            {
                text.text = distance >= 0 ? (distance / 1000).ToString("###0.0") + "km" : "";
            }
            else
            {
                text.text = distance >= 0 ? distance.ToString("###0") + "m" : "";
            }

            if (velocity >= 1e3f)
            {
                text.text += velocity >= 0 ? "\n" + (velocity / 1000).ToString("###0.0") + "km/s" : "";
            }
            else
            {
                text.text += velocity >= 0 ? "\n" + velocity.ToString("###0") + "m/s" : "";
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
