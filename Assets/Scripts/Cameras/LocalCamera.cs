using UnityEngine;
using BlurEffect = SuperBlur.SuperBlur;

namespace Decel
{
    [DefaultExecutionOrder(1)]
    public class LocalCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 offset;
        [SerializeField] private Vector3 sensitivity = new Vector3(1, 1, 60);
        [SerializeField] private float scrollSpeed;
        [SerializeField] private Vector2 minMaxScrollSpeed;
        [SerializeField] private float wantedDistance;
        public float currentDistance;
        [SerializeField] private float minPadding;
        [SerializeField] private Vector2 minMaxDistance;
        [SerializeField] private LayerMask pullLayerMask;
        [SerializeField] private float rotationSharpness = 18;
        [SerializeField] private float zoomSmoothTime = 0.06f;
        [SerializeField] private float collisionRadius = 0.5f;
        [SerializeField] private float collisionPadding = 0.35f;
        [SerializeField] private float afkDelay = 6;
        [SerializeField] private float afkOrbitSpeed = 10;
        [SerializeField] private float afkReturnSpeed = 4;
        //[SerializeField] private float lookCenterScale = 0.15f;
        //[SerializeField] private float lookCenterSharpness = 20;
        [SerializeField] private float rollSmoothTime = 0.12f;
        [SerializeField] private float blurDecay = 2.5f;
        [SerializeField] private float blurMaxInterpolation = 0.9f;
        [SerializeField] private float cinematicFlyInTime = 0.75f;
        [SerializeField] private float cinematicOrbitRadius = 18f;
        [SerializeField] private float cinematicOrbitHeight = 4f;
        [SerializeField] private float cinematicOrbitSpeed = 18f;
        [SerializeField] private float cinematicLookHeight = 1.5f;

        private Transform lastTarget;
        private BlurEffect blur;
        private Quaternion wantedRotation;
        private Quaternion afkRotation;
        private float zoomVelocity;
        private float smoothedRollSpeed;
        private float rollVelocity;
        private float blurValue;
        private float lastDistance;
        private float lastActivityTime;
        private float afkYaw;
        private float afkBlend;
        private Vector3 lookCenter;
        private bool afkActive;
        private bool initialized;
        private bool cinematicActive;
        private Transform cinematicTarget;
        private Transform savedLastTarget;
        private float savedWantedDistance;
        private float savedCurrentDistance;
        private Quaternion savedWantedRotation;
        private Quaternion savedAfkRotation;
        private float savedZoomVelocity;
        private float savedSmoothedRollSpeed;
        private float savedRollVelocity;
        private float savedBlurValue;
        private float savedLastDistance;
        private float savedLastActivityTime;
        private float savedAfkYaw;
        private float savedAfkBlend;
        private Vector3 savedLookCenter;
        private bool savedAfkActive;
        private bool savedInitialized;
        private Vector3 savedPosition;
        private Quaternion savedRotation;
        private bool cinematicArriving;
        private bool cinematicReturning;
        private float cinematicFlyStartTime;
        private float cinematicReturnStartTime;
        private Vector3 cinematicStartPosition;
        private Quaternion cinematicStartRotation;
        private Vector3 cinematicReturnStartPosition;
        private Quaternion cinematicReturnStartRotation;

        public bool CinematicTransitioning { get { return cinematicActive && cinematicArriving && cinematicTarget != null; } }
        public bool CinematicReturning { get { return cinematicActive && cinematicReturning; } }

        private void Awake()
        {
            blur = GetComponentInChildren<BlurEffect>(true);
            if (blur)
            {
                blur.interpolation = 0;
                blur.enabled = false;
            }
        }

        private void Update()
        {
            Vector3 wantedPosition;

            if (cinematicActive)
            {
                if (cinematicReturning)
                {
                    float flyTime = Mathf.Max(0.0001f, cinematicFlyInTime);
                    float t = Mathf.Clamp01((Time.unscaledTime - cinematicReturnStartTime) / flyTime);
                    transform.position = Vector3.Lerp(cinematicReturnStartPosition, savedPosition, t);
                    transform.rotation = Quaternion.Slerp(cinematicReturnStartRotation, savedRotation, t);
                    if (t >= 1f)
                    {
                        cinematicActive = false;
                        cinematicReturning = false;
                        cinematicTarget = null;
                        lastTarget = savedLastTarget;
                        wantedDistance = savedWantedDistance;
                        currentDistance = savedCurrentDistance;
                        wantedRotation = savedWantedRotation;
                        afkRotation = savedAfkRotation;
                        zoomVelocity = savedZoomVelocity;
                        smoothedRollSpeed = savedSmoothedRollSpeed;
                        rollVelocity = savedRollVelocity;
                        blurValue = savedBlurValue;
                        lastDistance = savedLastDistance;
                        lastActivityTime = Time.unscaledTime;
                        afkYaw = 0f;
                        afkBlend = 0f;
                        lookCenter = Vector3.zero;
                        afkActive = false;
                        initialized = savedInitialized;
                        transform.position = savedPosition;
                        transform.rotation = savedRotation;

                        if (blur)
                        {
                            blur.interpolation = blurValue;
                            blur.enabled = blurValue > 0.001f;
                        }
                    }
                    return;
                }

                if (cinematicTarget == null)
                {
                    return;
                }

                Vector3 orbit;
                Vector3 center = cinematicTarget.position;
                Vector3 axis = Vector3.up;

                if (cinematicArriving)
                {
                    orbit = Quaternion.AngleAxis(0f, axis) * (Vector3.back * cinematicOrbitRadius);
                    wantedPosition = center + orbit + (axis * cinematicOrbitHeight);
                    float flyTime = Mathf.Max(0.0001f, cinematicFlyInTime);
                    float t = Mathf.Clamp01((Time.unscaledTime - cinematicFlyStartTime) / flyTime);
                    transform.position = Vector3.Lerp(cinematicStartPosition, wantedPosition, t);
                    transform.rotation = Quaternion.Slerp(cinematicStartRotation, Quaternion.LookRotation((center + (axis * cinematicLookHeight)) - wantedPosition, axis), t);
                    if (t >= 1f)
                    {
                        cinematicArriving = false;
                        lastActivityTime = Time.unscaledTime;
                        transform.position = wantedPosition;
                        transform.rotation = Quaternion.LookRotation((center + (axis * cinematicLookHeight)) - transform.position, axis);
                    }
                    return;
                }

                float angle = (Time.unscaledTime - lastActivityTime) * cinematicOrbitSpeed;
                orbit = Quaternion.AngleAxis(angle, axis) * (Vector3.back * cinematicOrbitRadius);
                wantedPosition = center + orbit + (axis * cinematicOrbitHeight);
                transform.position = wantedPosition;
                transform.rotation = Quaternion.LookRotation((center + (axis * cinematicLookHeight)) - transform.position, axis);
                return;
            }

            if (target == null)
            {
                lastTarget = null;
                afkActive = false;
                afkBlend = 0;
                lookCenter = Vector3.zero;
                blurValue = 0;
                if (blur)
                {
                    blur.interpolation = 0;
                    blur.enabled = false;
                }
                return;
            }

            if (!initialized || lastTarget != target)
            {
                initialized = true;
                wantedDistance = Mathf.Clamp(wantedDistance > 0 ? wantedDistance : Mathf.Max(minPadding, minMaxDistance.x), minMaxDistance.x, minMaxDistance.y);
                currentDistance = wantedDistance;
                wantedRotation = transform.rotation;
                afkRotation = wantedRotation;
                zoomVelocity = 0;
                smoothedRollSpeed = 0;
                rollVelocity = 0;
                afkYaw = 0;
                afkBlend = 0;
                afkActive = false;
                lookCenter = Vector3.zero;
                blurValue = 0;
                lastActivityTime = Time.unscaledTime;
                Vector3 resetPosition = target.position + transform.TransformVector(offset) + (transform.rotation * new Vector3(0, 0, -currentDistance));
                transform.position = resetPosition;
                lastDistance = currentDistance;
                if (blur)
                {
                    blur.interpolation = 0;
                    blur.enabled = false;
                }
            }

            float dt = Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
            float lookX = Input.GetAxisRaw("Mouse X");
            float lookY = Input.GetAxisRaw("Mouse Y");
            float rollInput = Input.GetAxisRaw("Rotate Z");
            float scrollInput = Input.GetKey(KeyCode.LeftAlt) ? 0 : Input.GetAxis("Mouse ScrollWheel");
            bool hasCameraInput = Mathf.Abs(lookX) > 0.0001f || Mathf.Abs(lookY) > 0.0001f || Mathf.Abs(rollInput) > 0.0001f || Mathf.Abs(scrollInput) > 0.0001f;

            if (hasCameraInput)
            {
                lastActivityTime = Time.unscaledTime;
                afkActive = false;
            }
            else if (!afkActive && Time.unscaledTime - lastActivityTime >= afkDelay)
            {
                afkActive = true;
                afkYaw = 0;
                afkRotation = wantedRotation;
            }

            smoothedRollSpeed = Mathf.SmoothDamp(smoothedRollSpeed, rollInput * sensitivity.z, ref rollVelocity, rollSmoothTime, Mathf.Infinity, dt);
            wantedRotation *= Quaternion.Euler(lookY * sensitivity.y, lookX * sensitivity.x, smoothedRollSpeed * dt);

            if (afkActive)
            {
                afkYaw += afkOrbitSpeed * dt;
                afkRotation = Quaternion.AngleAxis(afkYaw, wantedRotation * target.up) * wantedRotation;
                afkBlend = Mathf.MoveTowards(afkBlend, 1, dt);
            }
            else
            {
                afkBlend = Mathf.MoveTowards(afkBlend, 0, dt * afkReturnSpeed);
            }

            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                afkBlend > 0 ? Quaternion.Slerp(wantedRotation, afkRotation, afkBlend) : wantedRotation,
                1 - Mathf.Exp(-rotationSharpness * dt));

            scrollSpeed = Mathf.Clamp(currentDistance - minMaxDistance.x + minMaxScrollSpeed.x, minMaxScrollSpeed.x, minMaxScrollSpeed.y);
            wantedDistance = Mathf.Clamp(wantedDistance - (scrollInput * scrollSpeed), minMaxDistance.x, minMaxDistance.y);
            currentDistance = Mathf.SmoothDamp(currentDistance, wantedDistance, ref zoomVelocity, zoomSmoothTime, Mathf.Infinity, dt);

            Vector3 cameraCenter = target.position + transform.TransformVector(offset);
            wantedPosition = cameraCenter + (transform.rotation * new Vector3(0, 0, -currentDistance));
            Vector3 pull = wantedPosition - cameraCenter;
            float wantedPullDistance = pull.magnitude;
            Vector3 pullDirection = wantedPullDistance > 0.0001f ? pull / wantedPullDistance : -transform.forward;
            float resolvedDistance = wantedPullDistance;
            RaycastHit hit;

            if (wantedPullDistance > 0.0001f && Physics.SphereCast(cameraCenter, collisionRadius, pullDirection, out hit, wantedPullDistance, pullLayerMask, QueryTriggerInteraction.Ignore))
            {
                resolvedDistance = Mathf.Max(collisionRadius, hit.distance - collisionPadding);
            }

            transform.position = cameraCenter + (pullDirection * resolvedDistance);

            float zoomDelta = Mathf.Abs(currentDistance - wantedDistance);
            float zoomSpeed = Mathf.Abs(currentDistance - lastDistance) / dt;
            float blurTarget = Mathf.Clamp01(Mathf.Max(zoomDelta / Mathf.Max(1f, minMaxDistance.y - minMaxDistance.x), zoomSpeed / Mathf.Max(1f, scrollSpeed * 12f))) * blurMaxInterpolation;
            blurValue = Mathf.MoveTowards(blurValue, blurTarget, blurDecay * dt);
            lastDistance = currentDistance;

            if (blur)
            {
                blur.interpolation = blurValue;
                blur.enabled = blurValue > 0.001f;
            }

            lastTarget = target;
        }

        public void BeginCinematic(Transform focus, float radius, float height, float speed)
        {
            if (focus == null)
            {
                return;
            }

            if (!cinematicActive)
            {
                savedLastTarget = lastTarget;
                savedWantedDistance = wantedDistance;
                savedCurrentDistance = currentDistance;
                savedWantedRotation = wantedRotation;
                savedAfkRotation = afkRotation;
                savedZoomVelocity = zoomVelocity;
                savedSmoothedRollSpeed = smoothedRollSpeed;
                savedRollVelocity = rollVelocity;
                savedBlurValue = blurValue;
                savedLastDistance = lastDistance;
                savedLastActivityTime = lastActivityTime;
                savedAfkYaw = afkYaw;
                savedAfkBlend = afkBlend;
                savedLookCenter = lookCenter;
                savedAfkActive = afkActive;
                savedInitialized = initialized;
                savedPosition = transform.position;
                savedRotation = transform.rotation;
            }

            cinematicActive = true;
            cinematicArriving = true;
            cinematicReturning = false;
            cinematicTarget = focus;
            cinematicOrbitRadius = radius;
            cinematicOrbitHeight = height;
            cinematicOrbitSpeed = speed;
            cinematicLookHeight = height * 0.35f;
            cinematicFlyStartTime = Time.unscaledTime;
            cinematicStartPosition = transform.position;
            cinematicStartRotation = transform.rotation;
            lastActivityTime = Time.unscaledTime;
        }

        public void EndCinematic()
        {
            if (!cinematicActive)
            {
                return;
            }

            if (cinematicReturning)
            {
                return;
            }

            cinematicArriving = false;
            cinematicReturning = true;
            cinematicTarget = null;
            cinematicReturnStartTime = Time.unscaledTime;
            cinematicReturnStartPosition = transform.position;
            cinematicReturnStartRotation = transform.rotation;
        }
    }
}
