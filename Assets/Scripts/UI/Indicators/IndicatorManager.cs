using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Decel
{
    public class IndicatorManager : MonoBehaviour
    {
        private const float InterceptSolveMaxTime = 60f;
        private const int HighPrioritySlotCount = 5;

        [Range(0.5f, 1)]
        [SerializeField] private float screenBoundOffset = 0.9f;
        public Indicator boxPooledObject;
        public Indicator arrowPooledObject;
        [Header("Track Sprites")]
        [SerializeField] private Sprite missileTrackSprite;
        [SerializeField] private Sprite vesselTrackSprite;
        [SerializeField] private Sprite missionTrackSprite;
        public static Action<IndicatorTarget, bool> indicatorTargetStateChanged;
        [Header("Velocity Line")]
        [SerializeField] private float minVelocityLineMagnitude = 0.05f;
        [SerializeField] private float velocityLineMaxMagnitude = 250f;

        private readonly List<IndicatorTarget> indicatorTargets = new List<IndicatorTarget>();
        private readonly List<IndicatorTarget> highPriorityTargets = new List<IndicatorTarget>(HighPrioritySlotCount);
        private Camera mainCamera;
        private Camera uiCamera;
        private Canvas rootCanvas;
        private RectTransform indicatorRootRect;
        private Vector3 screenCenter;
        private Vector3 screenBounds;
        private Rect cachedPixelRect;
        private bool hasScreenMetrics;

        private void Awake()
        {
            indicatorRootRect = transform as RectTransform;
            rootCanvas = GetComponentInParent<Canvas>();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;

            indicatorTargetStateChanged -= IndicatorTargetStateChanged;
            indicatorTargetStateChanged += IndicatorTargetStateChanged;

            ResolveReferences();
            SyncTargetsFromScene();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            indicatorTargetStateChanged -= IndicatorTargetStateChanged;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ResolveReferences();
            SyncTargetsFromScene();
        }

        private void Update()
        {
            if (!TryPrepareForDraw()) { return; }
            DrawIndicators();
        }

        private bool TryPrepareForDraw()
        {
            if (!ResolveReferences()) { return false; }
            if (!PhysicsManager.mainBody) { return false; }

            UpdateScreenMetrics();
            return hasScreenMetrics;
        }

        private bool ResolveReferences()
        {
            if (!mainCamera) { mainCamera = Camera.main; }
            if (!indicatorRootRect) { indicatorRootRect = transform as RectTransform; }
            if (!rootCanvas) { rootCanvas = GetComponentInParent<Canvas>(); }
            if (!rootCanvas || !indicatorRootRect || !mainCamera) { return false; }

            uiCamera = rootCanvas.worldCamera ? rootCanvas.worldCamera : mainCamera;
            return uiCamera != null;
        }

        private void UpdateScreenMetrics()
        {
            var pixelRect = uiCamera.pixelRect;
            if (!hasScreenMetrics || PixelRectChanged(cachedPixelRect, pixelRect))
            {
                cachedPixelRect = pixelRect;
                screenCenter = new Vector3(pixelRect.x + (pixelRect.width * 0.5f), pixelRect.y + (pixelRect.height * 0.5f), 0f);
                screenBounds = new Vector3(pixelRect.width * 0.5f, pixelRect.height * 0.5f, 0f) * screenBoundOffset;
                hasScreenMetrics = true;
            }
        }

        private static bool PixelRectChanged(Rect left, Rect right)
        {
            return !Mathf.Approximately(left.xMin, right.xMin)
                || !Mathf.Approximately(left.yMin, right.yMin)
                || !Mathf.Approximately(left.width, right.width)
                || !Mathf.Approximately(left.height, right.height);
        }

        private void DrawIndicators()
        {
            UpdateHighPriorityTargets();

            foreach (var target in indicatorTargets)
            {
                if (!target) { continue; }

                float distance = (target.transform.position - PhysicsManager.mainBody.transform.position).magnitude;

                Vector3 screenPosition = mainCamera.WorldToScreenPoint(target.transform.position);
                bool targetVisible = TargetVisible(screenPosition, cachedPixelRect);
                if (!targetVisible)
                {
                    float angle = 0f;
                    PositionAndAngleToCenter(ref screenPosition, ref angle, screenCenter, screenBounds);
                }

                Indicator indicator = GetIndicator(ref target.indicator);
                if (!indicator) { continue; }
                if (indicator.transform is RectTransform boxRect) { boxRect.localRotation = Quaternion.identity; }

                bool isHighPriority = highPriorityTargets.Contains(target);

                string label;
                switch (target.trackType)
                {
                    case IndicatorTrackType.Missile:
                        label = target.label + "\u2726";
                        break;
                    case IndicatorTrackType.Vessel:
                        label = target.label + "\u25A0";
                        break;
                    case IndicatorTrackType.Mission:
                        label = target.label + "\u2731";
                        break;
                    default:
                        label = target.label;
                        break;
                }

                Vector3 shipRelativeVelocity = Vector3.zero;
                bool hasRelativeVelocity = false;
                if (target.body && target.body.rb && PhysicsManager.mainBody && PhysicsManager.mainBody.rb)
                {
                    shipRelativeVelocity = target.body.rb.velocity - PhysicsManager.mainBody.rb.velocity;
                    hasRelativeVelocity = true;
                }

                float interceptTime = 0f;
                if (isHighPriority)
                {
                    TryGetInterceptTime(target, out interceptTime);
                }

                indicator.SetIndicatorImageColor(target.targetColor);
                indicator.SetText(distance, interceptTime, label, isHighPriority);
                indicator.SetTextRotation(Quaternion.identity);

                Vector2 velocityDirection = default;
                float normalizedVelocity = 0f;
                bool showVelocityLine = hasRelativeVelocity && TryGetVelocityLineData(shipRelativeVelocity, out velocityDirection, out normalizedVelocity);
                indicator.SetVelocityLine(showVelocityLine, velocityDirection, normalizedVelocity, !showVelocityLine);

                SetIndicatorPosition(indicator, screenPosition);
                indicator.SetIndicatorScale(Vector3.one);
            }
        }

        private void SetIndicatorPosition(Indicator indicator, Vector3 screenPosition)
        {
            if (!(indicator.transform is RectTransform indicatorRect)) { return; }

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(indicatorRootRect, screenPosition, uiCamera, out Vector2 localPoint))
            {
                indicatorRect.anchoredPosition = localPoint;

                Vector3 localPosition = indicatorRect.localPosition;
                localPosition.z = 0f;
                indicatorRect.localPosition = localPosition;
            }
        }

        private void SyncTargetsFromScene()
        {
            var sceneTargets = FindObjectsOfType<IndicatorTarget>();
            for (int i = 0; i < sceneTargets.Length; i++)
            {
                var target = sceneTargets[i];
                if (!target || !target.isActiveAndEnabled) { continue; }

                if (!indicatorTargets.Contains(target)) { indicatorTargets.Add(target); }
            }
        }

        private void UpdateHighPriorityTargets()
        {
            highPriorityTargets.Clear();

            for (int i = 0; i < indicatorTargets.Count; i++)
            {
                var target = indicatorTargets[i];
                if (highPriorityTargets.Count >= HighPrioritySlotCount)
                {
                    break;
                }

                if (TryGetApproachingTargetData(target))
                {
                    highPriorityTargets.Add(target);
                }
            }
        }

        private bool TryGetApproachingTargetData(IndicatorTarget target)
        {
            if (!target || !target.body || !target.body.rb || !PhysicsManager.mainBody || !PhysicsManager.mainBody.rb) { return false; }

            Vector3 relativePosition = target.body.rb.position - PhysicsManager.mainBody.rb.position;
            if (relativePosition.sqrMagnitude <= 0.000001f) { return false; }

            Vector3 relativeVelocity = target.body.rb.velocity - PhysicsManager.mainBody.rb.velocity;
            if (Vector3.Dot(relativePosition, relativeVelocity) >= 0f) { return false; }

            return true;
        }

        private Indicator GetIndicator(ref Indicator indicator)
        {
            if (indicator == null)
            {
                indicator = PoolManager.Allocate(gameObject, boxPooledObject.gameObject, Vector3.zero, Quaternion.identity, true).GetComponent<Indicator>();
                indicator.Activate(true);
            }
            return indicator;
        }

        private void IndicatorTargetStateChanged(IndicatorTarget indicatorTarget, bool active)
        {
            if (active)
            {
                if (!indicatorTargets.Contains(indicatorTarget)) { indicatorTargets.Add(indicatorTarget); }
            }
            else
            {
                if (indicatorTarget.indicator != null) { indicatorTarget.indicator.Activate(false); }
                indicatorTarget.indicator = null;
                indicatorTargets.Remove(indicatorTarget);
            }
        }

        public static bool TargetVisible(Vector3 screenPosition, Rect screenRect)
        {
            return screenPosition.z > 0
                && screenPosition.x > screenRect.xMin
                && screenPosition.x < screenRect.xMax
                && screenPosition.y > screenRect.yMin
                && screenPosition.y < screenRect.yMax;
        }

        public static void PositionAndAngleToCenter(ref Vector3 screenPosition, ref float angle, Vector3 screenCenter, Vector3 screenBounds)
        {
            screenPosition -= screenCenter;
            if (screenPosition.z < 0) { screenPosition *= -1; }
            angle = Mathf.Atan2(screenPosition.y, screenPosition.x);
            var slope = Mathf.Tan(angle);

            if (screenPosition.x > 0) { screenPosition = new Vector3(screenBounds.x, screenBounds.x * slope, 0); }
            else { screenPosition = new Vector3(-screenBounds.x, -screenBounds.x * slope, 0); }

            if (screenPosition.y > screenBounds.y) { screenPosition = new Vector3(screenBounds.y / slope, screenBounds.y, 0); }
            else if (screenPosition.y < -screenBounds.y) { screenPosition = new Vector3(-screenBounds.y / slope, -screenBounds.y, 0); }
            screenPosition += screenCenter;
        }

        private bool TryGetInterceptTime(IndicatorTarget target, out float interceptTime)
        {
            interceptTime = 0f;
            if (!target || !target.body || !target.body.rb || !PhysicsManager.mainBody || !PhysicsManager.mainBody.rb) { return false; }

            Vector3 relativePosition = target.body.rb.position - PhysicsManager.mainBody.rb.position;
            if (relativePosition.sqrMagnitude <= 0.000001f) { return false; }

            Vector3 relativeVelocity = target.body.rb.velocity - PhysicsManager.mainBody.rb.velocity;
            Vector3 relativeAcceleration = (Vector3)(target.body.bodyData.acceleration - PhysicsManager.mainBody.bodyData.acceleration);

            float closestTime = PhysicsManager.ClosestTimeToApproach(relativePosition, relativeVelocity, relativeAcceleration, InterceptSolveMaxTime);
            if (float.IsNaN(closestTime) || float.IsInfinity(closestTime) || closestTime <= 0f) { return false; }

            Vector3 predictedOffset = PhysicsManager.PredictPosition(relativePosition, relativeVelocity, relativeAcceleration, closestTime);
            if (predictedOffset.sqrMagnitude >= relativePosition.sqrMagnitude) { return false; }

            interceptTime = closestTime;
            return true;
        }

        private bool TryGetVelocityLineData(Vector3 relativeVelocity, out Vector2 direction, out float normalizedVelocity)
        {
            direction = Vector2.zero;
            normalizedVelocity = 0f;

            Vector3 cameraPlaneVelocity = Vector3.ProjectOnPlane(relativeVelocity, mainCamera.transform.forward);
            float planarSpeed = cameraPlaneVelocity.magnitude;
            float minMagnitude = Mathf.Max(0f, minVelocityLineMagnitude);
            if (planarSpeed <= minMagnitude) { return false; }

            Vector3 cameraSpaceVelocity = mainCamera.transform.InverseTransformDirection(cameraPlaneVelocity);
            Vector2 cameraPlaneDirection = new Vector2(cameraSpaceVelocity.x, cameraSpaceVelocity.y);
            if (cameraPlaneDirection.sqrMagnitude <= 0.000001f) { return false; }

            direction = cameraPlaneDirection.normalized;
            normalizedVelocity = Mathf.Clamp01(planarSpeed / Mathf.Max(minVelocityLineMagnitude + 0.001f, velocityLineMaxMagnitude));
            return true;
        }
    }
}
