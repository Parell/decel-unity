using UnityEngine;

namespace Decel
{
    public enum IndicatorTrackType
    {
        Missile,
        Vessel,
        Mission
    }

    public class IndicatorTarget : MonoBehaviour
    {
        [SerializeField] private string _label;
        [SerializeField] private Color _targetColor = Color.white;
        [SerializeField] private IndicatorTrackType _trackType = IndicatorTrackType.Vessel;
        [Min(0f)]
        [SerializeField] private float _hideWithinDistance = 3000f;
        [SerializeField] private bool _needDistanceText = true;
        [HideInInspector] public Indicator indicator;
        [HideInInspector] public Body body;

        private void OnEnable()
        {
            body = GetComponent<Body>();
            if (IndicatorManager.indicatorTargetStateChanged != null) { IndicatorManager.indicatorTargetStateChanged.Invoke(this, true); }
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

        public IndicatorTrackType trackType
        {
            get { return _trackType; }
        }

        public float hideWithinDistance
        {
            get { return _hideWithinDistance; }
        }

        public bool needDistanceText
        {
            get { return _needDistanceText; }
        }
    }
}
