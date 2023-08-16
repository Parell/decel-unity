using UnityEngine;

namespace Decel
{
    //[ExecuteAlways]
    public class PredictionManager : MonoBehaviour
    {
        public static PredictionManager instance;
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
            int length = PhysicsManager.BodyData.Length;
            plotBodyData = new BodyData[length];

            for (int i = 0; i < length; i++)
            {
                BodyData data = PhysicsManager.BodyData[i];

                plotBodyData[i] = new BodyData(data.index, data.mass, data.position, data.velocity, data.masconData);
            }
        }

        private void FixedUpdate()
        {
            if (plotTime <= 0 || stepSize <= 0)
            {
                steps = 0;
                return;
            }
            steps = Mathf.RoundToInt(plotTime / stepSize);
            UpdatePlot();
        }

        private void UpdatePlot()
        {
            int length = PhysicsManager.BodyData.Length;
            plotBodyData = new BodyData[length];
            Vector3[][] plotPoints = new Vector3[length][];

            //Initalize
            for (int i = 0; i < length; i++)
            {
                BodyData data = PhysicsManager.BodyData[i];
                plotBodyData[i] = new BodyData(data.index, data.mass, data.position, data.velocity, data.masconData);
                plotPoints[i] = new Vector3[steps];
            }

            //Calculate
            for (int step = 0; step < steps; step++)
            {
                for (int i = 0; i < length; i++)
                {
                    PhysicsManager.IntegrationData integrationData = PhysicsManager.Integrate(i, plotBodyData, stepSize);
                    plotBodyData[i].position += integrationData.position;
                    plotBodyData[i].velocity += integrationData.velocity;

                    Vector3d nextPosition = plotBodyData[i].position;

                    plotPoints[i][step] = (Vector3)(nextPosition + OriginManager.LocalOrigin) * Constant.SCALE;
                }
            }

            //Plot
            for (int i = 0; i < length; i++)
            {
                LineRenderer lineRenderer;
                lineRenderer = PhysicsManager.Bodies[i].scaledTransform.GetComponent<LineRenderer>();

                if (lineRenderer)
                {
                    Vector3[] newPlotPoints = plotPoints[i];

                    lineRenderer.positionCount = newPlotPoints.Length;
                    lineRenderer.SetPositions(newPlotPoints);
                }
            }
        }
    }
}
