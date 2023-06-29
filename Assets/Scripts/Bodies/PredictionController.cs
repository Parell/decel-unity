using UnityEngine;

[ExecuteAlways]
public class PredictionController : MonoBehaviour
{
    public static PredictionController instance;
    [SerializeField] private float plotTime;
    [SerializeField] private float stepSize;
    [SerializeField] private int steps;
    public Body referenceFrame;
    [SerializeField] private BodyData[] plotBodyData;

    private void Start()
    {
        instance = this;
    }

    private void CopyBodyData()
    {
        var length = PhysicsManager.BodyData.Length;
        plotBodyData = new BodyData[length];

        for (int i = 0; i < length; i++)
        {
            var data = PhysicsManager.BodyData[i];

            plotBodyData[i] = new BodyData(data.index, data.mass, data.position, data.velocity, data.masconData);
        }
    }

    private void Update()
    {
        if (plotTime <= 0 || stepSize <= 0)
        {
            steps = 0;
            return;
        }
        steps = Mathf.RoundToInt(plotTime / stepSize);
    }

    private void UpdatePlot()
    {
        Vector3[][] plotPoints = new Vector3[plotBodyData.Length][];

        for (int i = 0; i < plotBodyData.Length; i++)
        {
            plotPoints[i] = new Vector3[steps];
        }

        for (int step = 0; step < steps; step++)
        {
            for (int i = 0; i < plotBodyData.Length; i++)
            {
                var integrationData = PhysicsManager.Integrate(i, plotBodyData, stepSize);
                plotBodyData[i].position += integrationData.position;
                plotBodyData[i].velocity += integrationData.velocity;

                var nextPosition = plotBodyData[i].position;

                plotPoints[i][step] = (Vector3)nextPosition - (Vector3)OriginManager.LocalOrigin;
            }
        }

        for (int i = 0; i < plotBodyData.Length; i++)
        {
            LineRenderer lineRenderer;
            lineRenderer = PhysicsManager.Bodies[i].GetComponent<LineRenderer>();

            if (lineRenderer)
            {
                var newPlotPoints = plotPoints[i];

                lineRenderer.positionCount = newPlotPoints.Length;
                lineRenderer.SetPositions(newPlotPoints);
            }
        }
    }
}
