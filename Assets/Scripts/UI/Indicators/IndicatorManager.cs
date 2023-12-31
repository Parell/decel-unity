using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    public class IndicatorManager : MonoBehaviour
    {
        [Range(0.5f, 0.9f)]
        [Tooltip("Distance offset of the indicators from the centre of the screen")]
        [SerializeField] private float screenBoundOffset = 0.9f;
        [Tooltip("Assign the box prefab.")]
        public Indicator boxPooledObject;
        public Indicator arrowPooledObject;

        private Camera mainCamera;
        private Vector3 screenCentre;
        private Vector3 screenBounds;

        private List<IndicatorTarget> targets = new List<IndicatorTarget>();

        public static System.Action<IndicatorTarget, bool> TargetStateChanged;



        void OnEnable()
        {
            mainCamera = Camera.main;
            screenCentre = new Vector3(Screen.width, Screen.height, 0) / 2;
            screenBounds = screenCentre * screenBoundOffset;
            TargetStateChanged += HandleTargetStateChanged;
        }

        // private void OnDisable()
        // {
        //     TargetStateChanged -= HandleTargetStateChanged;
        // }

        void LateUpdate()
        {
            DrawIndicators();
        }

        /// <summary>
        /// Draw the indicators on the screen and set thier position and rotation and other properties.
        /// </summary>
        void DrawIndicators()
        {
            foreach (IndicatorTarget target in targets)
            {
                Vector3 screenPosition = GetScreenPosition(mainCamera, target.transform.position);
                bool isTargetVisible = IsTargetVisible(screenPosition);
                float distanceFromCamera = target.NeedDistanceText ? target.GetDistanceFromBody((Vector3)PhysicsManagerOld.MainBody.bodyData.position) : float.MinValue;// Gets the target distance from the camera.
                float relitiveVelocity = target.NeedVelocityText ? /*(float)PhysicsManager.MainBody.RelitiveVelocity(target.body, false).magnitude*/ 0 : float.MinValue;// Gets the target distance from the camera.
                Indicator indicator = null;

                if (target.NeedBoxIndicator && isTargetVisible)
                {
                    screenPosition.z = 0;
                    indicator = GetIndicator(ref target.indicator, IndicatorType.BOX); // Gets the box indicator from the pool.
                }
                else if (target.NeedArrowIndicator && !isTargetVisible)
                {
                    float angle = float.MinValue;
                    GetArrowIndicatorPositionAndAngle(ref screenPosition, ref angle, screenCentre, screenBounds);
                    indicator = GetIndicator(ref target.indicator, IndicatorType.ARROW); // Gets the arrow indicator from the pool.
                    indicator.transform.rotation = Quaternion.Euler(0, 0, angle * Mathf.Rad2Deg); // Sets the rotation for the arrow indicator.
                }
                else
                {
                    target.indicator?.Activate(false);
                    target.indicator = null;
                }
                if (indicator)
                {
                    if (Time.frameCount % 10 == 0)
                    {
                        indicator.SetImageColor(target.TargetColor);// Sets the image color of the indicator.
                        indicator.SetText(distanceFromCamera, relitiveVelocity);
                    }

                    indicator.transform.position = screenPosition; //Sets the position of the indicator on the screen.
                    indicator.SetTextRotation(Quaternion.identity); // Sets the rotation of the distance text of the indicator.
                }
            }
        }

        /// <summary>
        /// 1. Add the target to targets list if <paramref name="active"/> is true.
        /// 2. If <paramref name="active"/> is false deactivate the targets indicator, 
        ///     set its reference null and remove it from the targets list.
        /// </summary>
        /// <param name="target"></param>
        /// <param name="active"></param>
        private void HandleTargetStateChanged(IndicatorTarget target, bool active)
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

        /// <summary>
        /// Get the indicator for the target.
        /// 1. If its not null and of the same required <paramref name="type"/> 
        ///     then return the same indicator;
        /// 2. If its not null but is of different type from <paramref name="type"/> 
        ///     then deactivate the old reference so that it returns to the pool 
        ///     and request one of another type from pool.
        /// 3. If its null then request one from the pool of <paramref name="type"/>.
        /// </summary>
        /// <param name="indicator"></param>
        /// <param name="type"></param>
        /// <returns></returns>
        private Indicator GetIndicator(ref Indicator indicator, IndicatorType type)
        {
            if (indicator != null)
            {
                if (indicator.Type != type)
                {
                    indicator.Activate(false);
                    indicator = type == IndicatorType.BOX
                    ? PoolManager.Allocate(boxPooledObject.gameObject, Vector3.zero, Quaternion.identity).GetComponent<Indicator>()
                    : PoolManager.Allocate(arrowPooledObject.gameObject, Vector3.zero, Quaternion.identity).GetComponent<Indicator>();
                    indicator.transform.SetParent(transform, false);
                    indicator.Activate(true); // Sets the indicator as active.
                }
            }
            else
            {
                indicator = type == IndicatorType.BOX
                ? PoolManager.Allocate(boxPooledObject.gameObject, Vector3.zero, Quaternion.identity).GetComponent<Indicator>()
                : PoolManager.Allocate(arrowPooledObject.gameObject, Vector3.zero, Quaternion.identity).GetComponent<Indicator>();
                indicator.transform.SetParent(transform, false);
                indicator.Activate(true); // Sets the indicator as active.
            }
            return indicator;
        }

        private void OnDestroy()
        {
            TargetStateChanged -= HandleTargetStateChanged;
        }

        /// <summary>
        /// Gets the position of the target mapped to screen cordinates.
        /// </summary>
        /// <param name="mainCamera">Refrence to the main camera</param>
        /// <param name="targetPosition">Target position</param>
        /// <returns></returns>
        public static Vector3 GetScreenPosition(Camera mainCamera, Vector3 targetPosition)
        {
            Vector3 screenPosition = mainCamera.WorldToScreenPoint(targetPosition);
            return screenPosition;
        }

        /// <summary>
        /// Gets if the target is within the view frustrum.
        /// </summary>
        /// <param name="screenPosition">Position of the target mapped to screen cordinates</param>
        /// <returns></returns>
        public static bool IsTargetVisible(Vector3 screenPosition)
        {
            bool isTargetVisible = screenPosition.z > 0 && screenPosition.x > 0 && screenPosition.x < Screen.width && screenPosition.y > 0 && screenPosition.y < Screen.height;
            return isTargetVisible;
        }

        /// <summary>
        /// Gets the screen position and angle for the arrow indicator. 
        /// </summary>
        /// <param name="screenPosition">Position of the target mapped to screen cordinates</param>
        /// <param name="angle">Angle of the arrow</param>
        /// <param name="screenCentre">The screen  centre</param>
        /// <param name="screenBounds">The screen bounds</param>
        public static void GetArrowIndicatorPositionAndAngle(ref Vector3 screenPosition, ref float angle, Vector3 screenCentre, Vector3 screenBounds)
        {
            // Our screenPosition's origin is screen's bottom-left corner.
            // But we have to get the arrow's screenPosition and rotation with respect to screenCentre.
            screenPosition -= screenCentre;

            // When the targets are behind the camera their projections on the screen (WorldToScreenPoint) are inverted,
            // so just invert them.
            if (screenPosition.z < 0)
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
    }
}