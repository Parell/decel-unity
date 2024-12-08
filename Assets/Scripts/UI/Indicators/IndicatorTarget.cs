using UnityEngine;

namespace Decel
{
    public class IndicatorTarget : MonoBehaviour
    {
        [SerializeField] private string _label;
        [SerializeField] private Color _targetColor = Color.white;
        [SerializeField] private bool _needBoxIndicator = true;
        [SerializeField] private bool _needArrowIndicator = true;
        [SerializeField] private bool _needDistanceText = true;
        [SerializeField] private bool _needVelocityText = true;
        [HideInInspector] public Indicator indicator;
        [HideInInspector] public Body body;

        private void OnEnable()
        {
            if (IndicatorManager.indicatorTargetStateChanged != null)
            {
                IndicatorManager.indicatorTargetStateChanged.Invoke(this, true);
                body = GetComponent<Body>();
            }
        }

        private void OnDisable()
        {
            if (IndicatorManager.indicatorTargetStateChanged != null)
            {
                IndicatorManager.indicatorTargetStateChanged.Invoke(this, false);
                body = null;
            }
        }

        public string label
        {
            get { return _label; }
        }

        public Color targetColor
        {
            get { return _targetColor; }
        }

        public bool needBoxIndicator
        {
            get { return _needBoxIndicator; }
        }

        public bool needArrowIndicator
        {
            get { return _needArrowIndicator; }
        }

        public bool needDistanceText
        {
            get { return _needDistanceText; }
        }

        public bool needVelocityText
        {
            get { return _needVelocityText; }
        }
    }
}