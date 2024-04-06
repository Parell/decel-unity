using UnityEngine;

namespace Decel
{
    //[ExecuteAlways]
    public class PredictionManager : MonoBehaviour
    {
        public static PredictionManager Instance;
        [SerializeField] private float plotTime;
        [SerializeField] private float stepSize;
        [SerializeField] private int steps;
        public Body referenceFrameBody;
        [SerializeField] private BodyData[] plotBodyData;

        private void Start()
        {
            Instance = this;
        }

        private void FixedUpdate()
        {
            if (plotTime <= 0 || stepSize <= 0)
            {
                steps = 0;
                return;
            }
            steps = Mathf.RoundToInt(plotTime / stepSize);
            //UpdatePlot();
        }

        private void UpdatePlot()
        {
            int length = PhysicsManager.bodyData.Count;
            plotBodyData = new BodyData[length];
            Vector3[][] plotPoints = new Vector3[length][];

            //Initalize
            for (int i = 0; i < length; i++)
            {
                if (PhysicsManager.bodyData[i].type != BodyType.Vessel) { continue; }

                BodyData data = PhysicsManager.bodyData[i];
                plotBodyData[i] = new BodyData(data.index, data.mass, data.position, data.velocity, Vector3.zero, false);
                plotPoints[i] = new Vector3[steps];
            }

            //Calculate
            for (int step = 0; step < steps; step++)
            {
                for (int i = 0; i < length; i++)
                {
                    var (position, velocity) = PhysicsManager.Instance.Integrate(i, plotBodyData[i].acceleration, stepSize);
                    plotBodyData[i].velocity += velocity - PhysicsManager.mainBody.bodyData.acceleration * stepSize; // affected by accuracy 
                    plotBodyData[i].position += position;

                    Vector3d nextPosition = plotBodyData[i].position;

                    plotPoints[i][step] = (Vector3)(nextPosition);
                }
            }

            //Plot
            for (int i = 0; i < length; i++)
            {
                if (PhysicsManager.bodies[i].TryGetComponent(out LineRenderer lineRenderer))
                {
                    Vector3[] newPlotPoints = plotPoints[i];

                    lineRenderer.positionCount = newPlotPoints.Length;
                    lineRenderer.SetPositions(newPlotPoints);
                }
            }
        }
    }
}