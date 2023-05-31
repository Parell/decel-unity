using UnityEngine;
using UnityEngine.Rendering;

public class Stars : MonoBehaviour
{
    [SerializeField] private Camera farCamera;
    private Transform mainCamera;
    private ParticleSystemRenderer[] starRenderers;

    private void Start()
    {
        mainCamera = Camera.main.transform;
        starRenderers = GetComponents<ParticleSystemRenderer>();

            var scale = transform.localScale * farCamera.farClipPlane * 0.09f;
            transform.localScale = scale;
        for (int i = 0; i < starRenderers.Length; i++)
        {
            starRenderers[i].material.renderQueue = (int)RenderQueue.Background;
        }
    }

    private void Update()
    {
        transform.position = mainCamera.position;
    }
}
