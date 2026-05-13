using UnityEngine;
using UnityEngine.UI;

namespace Decel
{
    public class Indicator : MonoBehaviour
    {
        [SerializeField] private float velocityDirectionSmoothing = 10f;
        private Image indicatorImage;
        private Image velocityLineImage;
        private RectTransform velocityLineRect;
        private Text text;
        private Vector2 smoothedVelocityDirection;
        private bool hasSmoothedVelocityDirection;
        private const float VelocityLineThickness = 2f;
        private const float VelocityLineMinLength = 1f;
        private const float VelocityLineMaxLength = 18f;

        private void Awake()
        {
            indicatorImage = GetComponent<Image>();
            text = GetComponentInChildren<Text>();
            EnsureVelocityLine();
        }

        private void OnEnable()
        {
            ResetCanvasPlane();
            ResetVelocityLineState();
        }

        private void OnDisable()
        {
            ResetVelocityLineState();
        }

        public void SetIndicatorImageColor(Color color)
        {
            indicatorImage.color = color;
            if (velocityLineImage)
            {
                var lineColor = color;
                lineColor.a = Mathf.Clamp01(color.a * 0.9f);
                velocityLineImage.color = lineColor;
            }
        }

        public void SetIndicatorSprite(Sprite sprite)
        {
            if (sprite)
            {
                indicatorImage.sprite = sprite;
            }
        }

        public void SetText(float distance, bool hasInterceptTime, float interceptTime, string label, bool includeDistance)
        {
            text.text = string.Empty;
            string header = string.Empty;

            if (!string.IsNullOrEmpty(label)) { header = string.IsNullOrEmpty(header) ? label : $"{header} {label}"; }
            if (!string.IsNullOrEmpty(header)) { text.text += header + "\n"; }

            if (includeDistance)
            {
                string distanceText = distance >= 1e3f
                    ? (distance / 1000f).ToString("###0.0") + "km"
                    : distance.ToString("###0") + "m";
                string interceptText = hasInterceptTime
                    ? $"[{Mathf.RoundToInt(interceptTime)}s]"
                    : "[--]";
                text.text += $"{distanceText} {interceptText}\n";
            }
        }

        public void SetTextRotation(Quaternion rotation)
        {
            text.rectTransform.localRotation = rotation;
        }

        public void SetIndicatorScale(Vector3 scale)
        {
            indicatorImage.rectTransform.localScale = scale;
        }

        public void SetVelocityLine(bool visible, Vector2 direction, float normalizedSpeed, bool resetSmoothing = false)
        {
            if (!velocityLineImage || !velocityLineRect) { return; }

            velocityLineImage.enabled = visible;
            if (!visible)
            {
                if (resetSmoothing) { ResetVelocityLineState(); }
                return;
            }

            if (direction.sqrMagnitude <= 0.000001f)
            {
                velocityLineImage.enabled = false;
                if (resetSmoothing) { ResetVelocityLineState(); }
                return;
            }

            Vector2 targetDirection = direction.normalized;
            Vector2 lineDirection = GetSmoothedDirection(targetDirection, resetSmoothing);
            float angle = Mathf.Atan2(lineDirection.y, lineDirection.x) * Mathf.Rad2Deg;
            velocityLineRect.localRotation = Quaternion.Euler(0f, 0f, angle);

            float speed01 = Mathf.Clamp01(normalizedSpeed);
            float lineLength = Mathf.Lerp(VelocityLineMinLength, VelocityLineMaxLength, speed01);
            velocityLineRect.sizeDelta = new Vector2(lineLength, VelocityLineThickness);
        }

        private void EnsureVelocityLine()
        {
            var existingLine = transform.Find("VelocityLine");
            if (existingLine)
            {
                velocityLineRect = existingLine as RectTransform;
                velocityLineImage = existingLine.GetComponent<Image>();
            }

            if (!velocityLineRect || !velocityLineImage)
            {
                var lineObject = new GameObject("VelocityLine", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                velocityLineRect = lineObject.GetComponent<RectTransform>();
                velocityLineImage = lineObject.GetComponent<Image>();

                velocityLineRect.SetParent(indicatorImage.rectTransform, false);
                velocityLineRect.anchorMin = new Vector2(0.5f, 0.5f);
                velocityLineRect.anchorMax = new Vector2(0.5f, 0.5f);
                velocityLineRect.pivot = new Vector2(0f, 0.5f);
                velocityLineRect.anchoredPosition = Vector2.zero;
                velocityLineRect.sizeDelta = new Vector2(VelocityLineMinLength, VelocityLineThickness);
            }

            if (velocityLineImage && !velocityLineImage.sprite) { velocityLineImage.sprite = Resources.Load<Sprite>("UI/Textures/Square"); }

            if (velocityLineImage)
            {
                velocityLineImage.raycastTarget = false;
                velocityLineImage.enabled = false;
            }
        }

        public void Activate(bool value)
        {
            if (value) { gameObject.SetActive(true); }
            else
            {
                ResetVelocityLineState();
                PoolManager.Deallocate(gameObject);
            }
        }

        private void ResetCanvasPlane()
        {
            if (!indicatorImage) { return; }

            RectTransform rectTransform = indicatorImage.rectTransform;
            Vector3 localPosition = rectTransform.localPosition;
            localPosition.z = 0f;
            rectTransform.localPosition = localPosition;
        }

        private Vector2 GetSmoothedDirection(Vector2 targetDirection, bool resetSmoothing)
        {
            if (resetSmoothing || !hasSmoothedVelocityDirection)
            {
                smoothedVelocityDirection = targetDirection;
                hasSmoothedVelocityDirection = true;
                return smoothedVelocityDirection;
            }

            float smoothing = Mathf.Max(0f, velocityDirectionSmoothing);
            if (smoothing <= 0f)
            {
                smoothedVelocityDirection = targetDirection;
                return smoothedVelocityDirection;
            }

            float lerpFactor = 1f - Mathf.Exp(-smoothing * Time.unscaledDeltaTime);
            Vector2 blendedDirection = Vector2.Lerp(smoothedVelocityDirection, targetDirection, lerpFactor);
            if (blendedDirection.sqrMagnitude <= 0.000001f)
            {
                smoothedVelocityDirection = targetDirection;
                return smoothedVelocityDirection;
            }

            smoothedVelocityDirection = blendedDirection.normalized;
            return smoothedVelocityDirection;
        }

        private void ResetVelocityLineState()
        {
            hasSmoothedVelocityDirection = false;
            smoothedVelocityDirection = Vector2.right;

            if (velocityLineImage) { velocityLineImage.enabled = false; }

            if (velocityLineRect)
            {
                velocityLineRect.localRotation = Quaternion.identity;
                velocityLineRect.sizeDelta = new Vector2(VelocityLineMinLength, VelocityLineThickness);
            }
        }

        public bool active
        {
            get { return gameObject.activeInHierarchy; }
        }
    }
}
