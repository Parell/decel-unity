using UnityEngine;

public class OrbitUI : MonoBehaviour
{
    public bool visable = false;
    [SerializeField] private float width;
    [SerializeField] private Material material;
    [SerializeField] private Color color = Color.white;

    private float scaleFactor;
    private LineRenderer lineRenderer;

    private void Start()
    {
        lineRenderer = GetComponent<LineRenderer>();
        lineRenderer.startColor = color;
        lineRenderer.endColor = color;
        lineRenderer.material = material;
    }

    private void Update()
    {
        lineRenderer.enabled = visable;

        if (!visable) { return; }

        scaleFactor = (transform.position + (Vector3)OriginController.Instance.scaledOriginPosition - (Vector3)OriginController.Instance.scaledPosition).magnitude * 0.001f;

        lineRenderer.widthMultiplier = width * scaleFactor;
    }
}
