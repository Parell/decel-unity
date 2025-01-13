using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Decel
{
    public class IndicatorManager : MonoBehaviour
    {
        [Range(0.5f, 1)]
        [SerializeField] private float screenBoundOffset = 0.9f;
        public Indicator boxPooledObject;
        public Indicator arrowPooledObject;
        public static Action<IndicatorTarget, bool> indicatorTargetStateChanged;

        private List<IndicatorTarget> indicatorTargets = new List<IndicatorTarget>();
        private Camera mainCamera;
        private Vector3 screenCenter;
        private Vector3 screenBounds;

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            indicatorTargetStateChanged += IndicatorTargetStateChanged;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            mainCamera = Camera.main;
            screenCenter = new Vector3(Screen.width, Screen.height, 0) * 0.5f;
            screenBounds = screenCenter * screenBoundOffset;
        }

        private void OnDestroy()
        {
            indicatorTargetStateChanged -= IndicatorTargetStateChanged;
        }

        private void LateUpdate()
        {
            DrawIndicators();
        }

        private void DrawIndicators()
        {
            foreach (var target in indicatorTargets)
            {
                Indicator indicator = null;

                Vector3 screenPosition = WorldToScreenPoint(mainCamera, target.transform.position);
                bool targetVisible = TargetVisible(screenPosition);

                float distance = target.needDistanceText ? MathExtentions.FastMagnitude(target.transform.position - PhysicsManager.mainBody.transform.position) : float.MinValue;

                Vector3 velocity = target.body.rb.velocity - PredictionManager.Instance.referenceFrameBody.rb.velocity;
                float velocityMagnitude = target.needVelocityText ? MathExtentions.FastMagnitude(velocity) : float.MinValue;

                if (targetVisible && target.needBoxIndicator)
                {
                    screenPosition.z = 0;
                    indicator = GetIndicator(ref target.indicator, IndicatorType.Box);
                }
                else if (!targetVisible && target.needArrowIndicator)
                {
                    float angle = 0f;
                    PositionAndAngleToCenter(ref screenPosition, ref angle, screenCenter, screenBounds);
                    indicator = GetIndicator(ref target.indicator, IndicatorType.Arrow);

                    indicator.transform.rotation = Quaternion.Euler(0, 0, angle * Mathf.Rad2Deg);
                }
                else
                {
                    target.indicator?.Activate(false);
                    target.indicator = null;
                }

                if (indicator != null)
                {
                    indicator.SetIndicatorImageColor(target.targetColor);
                    indicator.SetText(distance, velocityMagnitude, target.label);

                    indicator.transform.position = screenPosition;
                    indicator.SetTextRotation(Quaternion.identity);

                    indicator.SetIndicatorScale(Vector3.one * Mathf.Clamp(1 - MathExtentions.FastMagnitude(target.transform.position - mainCamera.transform.position) / 10000, 0.5f, 1f));
                }
            }
        }

        private Indicator GetIndicator(ref Indicator indicator, IndicatorType type)
        {
            var pooledObject = type == IndicatorType.Box ? boxPooledObject.gameObject : arrowPooledObject.gameObject;

            if (indicator == null)
            {
                indicator = PoolManager.Allocate(gameObject, pooledObject, Vector3.zero, Quaternion.identity, true).GetComponent<Indicator>();
                indicator.Activate(true);
            }
            else
            {
                if (indicator.type != type)
                {
                    indicator.Activate(false);
                    indicator = PoolManager.Allocate(gameObject, pooledObject, Vector3.zero, Quaternion.identity, true).GetComponent<Indicator>();
                    indicator.Activate(true);
                }
            }
            return indicator;
        }

        private void IndicatorTargetStateChanged(IndicatorTarget indicatorTarget, bool active)
        {
            if (active)
            {
                indicatorTargets.Add(indicatorTarget);
            }
            else
            {
                if (indicatorTarget.indicator != null)
                {
                    indicatorTarget.indicator.Activate(false);
                }
                indicatorTarget.indicator = null;
                indicatorTargets.Remove(indicatorTarget);
            }
        }

        public static bool TargetVisible(Vector3 screenPosition)
        {
            return screenPosition.z > 0 && screenPosition.x > 0 && screenPosition.x < Screen.width && screenPosition.y > 0 && screenPosition.y < Screen.height;
        }

        public static Vector3 WorldToScreenPoint(Camera mainCamera, Vector3 targetPosition)
        {
            return mainCamera.WorldToScreenPoint(targetPosition);
        }

        public static void PositionAndAngleToCenter(ref Vector3 screenPosition, ref float angle, Vector3 screenCenter, Vector3 screenBounds)
        {
            screenPosition -= screenCenter;

            if (screenPosition.z < 0)
            {
                screenPosition *= -1;
            }

            angle = Mathf.Atan2(screenPosition.y, screenPosition.x);
            var slope = Mathf.Tan(angle);

            if (screenPosition.x > 0)
            {
                screenPosition = new Vector3(screenBounds.x, screenBounds.x * slope, 0);
            }
            else
            {
                screenPosition = new Vector3(-screenBounds.x, -screenBounds.x * slope, 0);
            }

            if (screenPosition.y > screenBounds.y)
            {
                screenPosition = new Vector3(screenBounds.y / slope, screenBounds.y, 0);
            }
            else if (screenPosition.y < -screenBounds.y)
            {
                screenPosition = new Vector3(-screenBounds.y / slope, -screenBounds.y, 0);
            }
            screenPosition += screenCenter;
        }
    }
}