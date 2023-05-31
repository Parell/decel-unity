using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-1)]
public class IndicatorManager : MonoBehaviour
{
    [Range(0.5f, 0.9f)]
    [SerializeField] private float screenBoundOffset = 0.9f;
    private Camera mainCamera;
    private Vector3 screenCentre;
    private Vector3 screenBounds;
    private List<Target> targets = new List<Target>();
    public static Action<Target, bool> TargetStateChanged;

    private void Start()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (SceneManager.CurrentScene == 2)
        {
            mainCamera = Camera.main;
            screenCentre = new Vector3(Screen.width, Screen.height, 0) / 2;
            screenBounds = screenCentre * screenBoundOffset;
            TargetStateChanged += HandleTargetStateChanged;
        }
        else
        {
            TargetStateChanged -= HandleTargetStateChanged;
        }
    }

    private void LateUpdate()
    {
        DrawIndicators();
    }

    private void DrawIndicators()
    {
        if (!mainCamera) { return; }

        foreach (Target target in targets)
        {
            if (!target) { return; }
            Vector3 screenPosition = GetScreenPosition(mainCamera, target.transform.position);
            bool isTargetVisible = IsTargetVisible(screenPosition);
            float distanceFromCamera = target.NeedDistanceText ? target.GetDistanceFromCamera(mainCamera.transform.parent.position) : 0;
            Indicator indicator = null;

            if (target.NeedBoxIndicator && isTargetVisible)
            {
                screenPosition.z = 0;
                indicator = GetIndicator(ref target.indicator, IndicatorType.Box);
            }
            else if (target.NeedArrowIndicator && !isTargetVisible)
            {
                float angle = float.MinValue;
                GetArrowIndicatorPositionAndAngle(ref screenPosition, ref angle, screenCentre, screenBounds);
                indicator = GetIndicator(ref target.indicator, IndicatorType.Arrow);
                indicator.transform.rotation = Quaternion.Euler(0, 0, angle * Mathf.Rad2Deg);
            }
            if (indicator)
            {
                indicator.SetTextDistance(distanceFromCamera);
                indicator.transform.position = screenPosition;
                indicator.SetTextRotation(Quaternion.identity);
                indicator.SetImageColor(target.TargetColor);
            }
            else
            {
                indicator = GetIndicator(ref target.indicator, IndicatorType.Box);
                indicator.SetImageColor(Color.clear);
                indicator.SetTextDistance(0);
            }
        }
    }

    private void HandleTargetStateChanged(Target target, bool active)
    {
        if (active)
        {
            targets.Add(target);
        }
        else
        {
            target.indicator?.Activate(false);
            target.indicator = null;
            targets.Remove(target);
        }
    }

    private Indicator GetIndicator(ref Indicator indicator, IndicatorType type)
    {
        if (indicator != null)
        {
            if (indicator.Type != type)
            {
                indicator.Activate(false);
                indicator = type == IndicatorType.Box
                    ? IndicatorObjectPool.instance.GetPooledObject(IndicatorType.Box)
                    : IndicatorObjectPool.instance.GetPooledObject(IndicatorType.Arrow);
                indicator.Activate(true);
            }
        }
        else
        {
            indicator = type == IndicatorType.Box
                    ? IndicatorObjectPool.instance.GetPooledObject(IndicatorType.Box)
                    : IndicatorObjectPool.instance.GetPooledObject(IndicatorType.Arrow);
            indicator.Activate(true);
        }
        return indicator;
    }

    public static Vector3 GetScreenPosition(Camera mainCamera, Vector3 targetPosition)
    {
        Vector3 screenPosition = mainCamera.WorldToScreenPoint(targetPosition);
        return screenPosition;
    }

    public static bool IsTargetVisible(Vector3 screenPosition)
    {
        bool isTargetVisible = screenPosition.z > 0 && screenPosition.x > 0 && screenPosition.x < Screen.width && screenPosition.y > 0 && screenPosition.y < Screen.height;
        return isTargetVisible;
    }

    private void GetArrowIndicatorPositionAndAngle(ref Vector3 screenPosition, ref float angle, Vector3 screenCentre, Vector3 screenBounds)
    {
        // Our screenPosition's origin is screen's bottom-left corner.
        // But we have to get the arrow's screenPosition and rotation with respect to screenCentre.
        screenPosition -= screenCentre;

        // When the targets are behind the camera their projections on the screen (WorldToScreenPoint) are inverted,
        // so just invert them.
        if (screenPosition.z <= 0)
        {
            screenPosition *= -1;
        }

        // Angle between the x-axis (bottom of screen) and a vector starting at zero(bottom-left corner of screen) and terminating at screenPosition.
        angle = Mathf.Atan2(screenPosition.y, screenPosition.x);
        // Slope of the line starting from zero and terminating at screenPosition.
        float slope = Mathf.Tan(angle);

        // Two point's line's form is (y2 - y1) = m (x2 - x1) + c, 
        // starting point (x1, y1) is screen botton-left (0, 0),
        // ending point (x2, y2) is one of the screenBounds,
        // m is the slope
        // c is y intercept which will be 0, as line is passing through origin.
        // Final equation will be y = mx.
        if (screenPosition.x > 0)
        {
            // Keep the x screen position to the maximum x bounds and
            // find the y screen position using y = mx.
            screenPosition = new Vector3(screenBounds.x, screenBounds.x * slope, 0);
        }
        else
        {
            screenPosition = new Vector3(-screenBounds.x, -screenBounds.x * slope, 0);
        }
        // Incase the y ScreenPosition exceeds the y screenBounds 
        if (screenPosition.y > screenBounds.y)
        {
            // Keep the y screen position to the maximum y bounds and
            // find the x screen position using x = y/m.
            screenPosition = new Vector3(screenBounds.y / slope, screenBounds.y, 0);
        }
        else if (screenPosition.y < -screenBounds.y)
        {
            screenPosition = new Vector3(-screenBounds.y / slope, -screenBounds.y, 0);
        }
        // Bring the ScreenPosition back to its original reference.
        screenPosition += screenCentre;
    }

    private void OnDestroy()
    {
        TargetStateChanged -= HandleTargetStateChanged;
    }
}
