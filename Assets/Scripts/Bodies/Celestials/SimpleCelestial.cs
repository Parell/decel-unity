using UnityEngine;

[RequireComponent(typeof(Body))]
public class SimpleCelestial : MonoBehaviour
{
    private enum VisualTypes { Model, LOD }
    [SerializeField] private VisualTypes visualMode;
    //[SerializeField] private float surfaceGravity = 1;
    //[SerializeField] private float radius = 1;
    [SerializeField] private bool generateScaledVisual = true;
    [SerializeField] private GameObject model;
    //[SerializeField] private Material material;

    //[ContextMenu("CalculateMass")]
    //private void CalculateMass()
    //{
    //    GetComponent<Body>().bodyData.mass = surfaceGravity * (radius * radius) / Constant.G;
    //}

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
        model.transform.localScale = Vector3.one /** radius*/;
        var body = GetComponent<Body>();

        if (generateScaledVisual)
        {
            body.CreateScaledObject();
        }
    }
}
