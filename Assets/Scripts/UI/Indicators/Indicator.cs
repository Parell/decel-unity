using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Assign this script to the indicator prefabs.
/// </summary>
/// 
namespace Decel
{
    public class Indicator : MonoBehaviour
    {
        [SerializeField] private IndicatorType indicatorType;
        private Image indicatorImage;
        private Text text;

        /// <summary>
        /// Gets if the game object is active in hierarchy.
        /// </summary>
        public bool Active
        {
            get
            {
                return transform.gameObject.activeInHierarchy;
            }
        }

        /// <summary>
        /// Gets the indicator type
        /// </summary>
        public IndicatorType Type
        {
            get
            {
                return indicatorType;
            }
        }

        void Awake()
        {
            indicatorImage = transform.GetComponent<Image>();
            text = transform.GetComponentInChildren<Text>();
        }

        /// <summary>
        /// Sets the image color for the indicator.
        /// </summary>
        /// <param name="color"></param>
        public void SetImageColor(Color color)
        {
            indicatorImage.color = color;
        }

        /// <summary>
        /// Sets the distance text for the indicator.
        /// </summary>
        /// <param name="distance"></param>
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

        /// <summary>
        /// Sets the distance text rotation of the indicator.
        /// </summary>
        /// <param name="rotation"></param>
        public void SetTextRotation(Quaternion rotation)
        {
            text.rectTransform.rotation = rotation;
        }

        /// <summary>
        /// Sets the indicator as active or inactive.
        /// </summary>
        /// <param name="value"></param>
        public void Activate(bool value)
        {
            transform.gameObject.SetActive(value);
        }
    }

    public enum IndicatorType
    {
        BOX,
        ARROW
    }
}