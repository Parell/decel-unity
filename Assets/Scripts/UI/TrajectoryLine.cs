using UnityEngine;

public class TrajectoryLine : MonoBehaviour
{
    public bool visable;
    private LineRenderer lineRenderer;
    private float updateInterval = 0.1f;
    private float updateTimer;

    private void OnEnable()
    {
        lineRenderer = GetComponent<LineRenderer>();
        updateTimer = updateInterval;
        //Creates a marker with a time of planet, star or vessel
    }

    private void Update()
    {
        updateTimer -= Time.deltaTime;
        if (updateTimer < 0)
        {
            lineRenderer.enabled = visable;
            updateTimer = updateInterval;
        }
    }
}
