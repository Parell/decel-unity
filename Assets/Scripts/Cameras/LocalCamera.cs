using System.Collections;
using UnityEngine;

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
        [SerializeField] private float currentDistance;
        [SerializeField] private float minPadding;
        [SerializeField] private Vector2 minMaxDistance;
        [SerializeField] private LayerMask pullLayerMask;
        private Transform lastTarget;

        [SerializeField] private bool cameraZooming;
        [SerializeField] private Transform zoomTarget;
        [SerializeField] private float fullTimer = 10;
        [SerializeField] private float timer = 10;

        [SerializeField] private bool zoomIn;
        private bool zoomOut;
        [SerializeField] private Coroutine enumerator;
        private float zoomSpeed;

        private void Update()
        {
            if (target != null)
            {
                // if (Input.GetKeyDown(KeyCode.Space)) { cameraZooming = true; }

                // if (cameraZooming)
                // {
                //     if (enumerator == null)
                //     {
                //         enumerator = StartCoroutine(PlayCameraZoomInOut());
                //     }

                //     if (zoomIn)
                //     {
                //         UpdateCameraZoomEffect(FadeDirection.In);
                //     }
                //     else if (zoomOut)
                //     {
                //         UpdateCameraZoomEffect(FadeDirection.Out);
                //     }
                //     else
                //     {
                //         currentDistance = Mathf.MoveTowards(currentDistance, 100, Time.unscaledDeltaTime * 10 * 2);
                //         transform.position = zoomTarget.position + (transform.rotation * new Vector3(0, 0, -currentDistance));
                //     }

                //     return;
                // }

                UpdateCamera();
            }

            if (lastTarget != target)
            {
                //MathExtentions.FastMagnitude(Body.FindBounds(target).extents);
                float diameter = 0;
                minMaxDistance.x = diameter;
                wantedDistance = diameter + minPadding;
                currentDistance = wantedDistance;
            }

            lastTarget = target;
        }

        private void UpdateCameraZoomEffect(FadeDirection fadeDirection)
        {
            transform.localRotation = Quaternion.LookRotation(zoomTarget.position);


            if (fadeDirection == FadeDirection.In)
            {
                if (timer == fullTimer)
                {
                    currentDistance = MathExtentions.FastMagnitude(transform.position - zoomTarget.position);
                    zoomSpeed = currentDistance / fullTimer;
                }
                currentDistance = Mathf.MoveTowards(currentDistance, 100, Time.unscaledDeltaTime * zoomSpeed);
                transform.position = transform.rotation * new Vector3(0.0f, 0.0f, -currentDistance) + zoomTarget.position;
            }
            else if (fadeDirection == FadeDirection.Out)
            {
                if (timer == fullTimer)
                {
                    currentDistance = -MathExtentions.FastMagnitude(transform.position - target.position);
                    zoomSpeed = currentDistance / fullTimer;
                }
                currentDistance = Mathf.MoveTowards(currentDistance, 100, Time.unscaledDeltaTime * -zoomSpeed);
                transform.position = transform.rotation * new Vector3(0.0f, 0.0f, -currentDistance) + target.position;
            }

            timer = timer - Time.unscaledDeltaTime;
        }

        private void UpdateCamera()
        {
            Vector3 targetLookInput = new Vector3(
            Input.GetAxisRaw("Mouse Y") * sensitivity.y,
            Input.GetAxisRaw("Mouse X") * sensitivity.x,
            Input.GetAxisRaw("Rotate Z") * sensitivity.z * Time.unscaledDeltaTime);
            float scrollInput = Input.GetKey(KeyCode.LeftAlt) ? 0 : Input.GetAxis("Mouse ScrollWheel");

            transform.Rotate(targetLookInput);
            scrollSpeed = Mathf.Clamp(currentDistance - minMaxDistance.x + minMaxScrollSpeed.x, minMaxScrollSpeed.x, minMaxScrollSpeed.y);
            wantedDistance = Mathf.Clamp(wantedDistance - (scrollInput * scrollSpeed), minMaxDistance.x, minMaxDistance.y);
            currentDistance = Mathf.MoveTowards(currentDistance, wantedDistance, Time.unscaledDeltaTime * scrollSpeed * 2);
            Vector3 position = target.position + transform.TransformVector(offset) + (transform.rotation * new Vector3(0, 0, -currentDistance));

            // RaycastHit hit;
            // if (Physics.Linecast(target.position, position, out hit, pullLayerMask))
            // {
            //     position = new Vector3(hit.point.x + hit.normal.x * 0.5f, hit.point.y + hit.normal.y * 0.5f, hit.point.z + hit.normal.z * 0.5f);
            // }

            transform.position = position;
        }

        // private IEnumerator PlayCameraZoomInOut()
        // {
        //     Debug.Log("Start");

        //     zoomIn = true;
        //     fullTimer = 3;
        //     timer = fullTimer;
        //     yield return new WaitWhile(() => timer > 0);
        //     zoomIn = false;

        //     yield return FadeManager.Fade(FadeManager.Instance.fightScreen, FadeDirection.In, 0.1f);

        //     //Do thing
        //     yield return new WaitForSeconds(6);

        //     yield return FadeManager.Fade(FadeManager.Instance.fightScreen, FadeDirection.Out, 0.1f);

        //     zoomOut = true;
        //     fullTimer = 1f;
        //     timer = fullTimer;
        //     yield return new WaitWhile(() => timer > 0);
        //     zoomOut = false;

        //     Debug.Log("End");
        //     enumerator = null;
        //     cameraZooming = false;
        // }
    }
}