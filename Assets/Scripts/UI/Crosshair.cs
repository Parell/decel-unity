using UnityEngine;
using UnityEngine.UI;

namespace Decel
{
    public class Crosshair : MonoBehaviour
    {
        [SerializeField] private Image image;
        [SerializeField] private float maxDistance;
        private Transform cameraTransform;

        private void OnEnable()
        {
            cameraTransform = Camera.main.transform;
        }

        private void Update()
        {
            if (FadeManager.CurrentScene == 2)
            {
                image.color = new Color(
                    image.color.r,
                    image.color.g,
                    image.color.b,
                    Mathf.MoveTowards(image.color.a, Mathf.Clamp01(maxDistance - (PhysicsManager.mainBody.rb.position - cameraTransform.position).magnitude), Time.deltaTime)
                    );
            }
        }
    }
}
