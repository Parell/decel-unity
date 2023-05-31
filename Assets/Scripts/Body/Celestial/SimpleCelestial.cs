using UnityEngine;

[RequireComponent(typeof(Body))]
public class SimpleCelestial : MonoBehaviour
{
    public string celestialName;
    private enum VisualTypes { Model, LOD }
    [SerializeField] private VisualTypes visualMode;
    [SerializeField] private bool sphericalMassCalculation;
    [SerializeField] private float surfaceGravity = 1;
    [SerializeField] private float radius = 1;
    [SerializeField] private bool generateScaledVisual;
    [SerializeField] private GameObject model;
    [SerializeField] private Material material;

    private void Start()
    {
        if (sphericalMassCalculation)
        {
            CalculateSphereMass();
        }
    }

    [ContextMenu("CalculateMass")]
    private void CalculateSphereMass()
    {
        GetComponent<Body>().bodyData.mass = surfaceGravity * (radius * radius) / Constant.G;
    }

    [ContextMenu("UpdateVisuals")]
    private void UpdateVisuals()
    {
        if (model == null)
        {
            if (transform.childCount >= 1)
            {
                model = transform.GetChild(0).gameObject;
            }
            else
            {
                Debug.Log("No model found");
                return;
            }
        }
        model.layer = 0;
        model.transform.localScale = Vector3.one;
        var body = GetComponent<Body>();

        if (generateScaledVisual)
        {
            body.CreateScaledObject();
        }
    }
}
