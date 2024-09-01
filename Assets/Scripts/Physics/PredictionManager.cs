using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Decel
{
    [ExecuteAlways]
    public class PredictionManager : MonoBehaviour
    {
        public static PredictionManager Instance;
        public Body referenceFrameBody;
        // [SerializeField] private float plotTime;
        // [SerializeField] private float stepSize;
        // [SerializeField] private int steps;
        // [SerializeField] private BodyData[] copiedBodyData;
        //         private Task currentTask;
        //         private CancellationTokenSource cancellationTokenSource;

        //         private LineRenderer[] lineRenderers;
        //         private Vector3[][] plotData;
        // #if UNITY_EDITOR
        //         private bool inEditor => Application.isEditor && !Application.isPlaying;
        // #endif

        private void Start()
        {
            Instance = this;
        }

        // private void OnDestroy()
        // {
        //     cancellationTokenSource?.Cancel();
        // }

        // private async void Update()
        // {
        //     // #if UNITY_EDITOR
        //     if (inEditor == false && currentTask == null)
        //     {
        //         if (plotTime <= 0 || stepSize == 0)
        //         {
        //             steps = 0;
        //         }
        //         else
        //         {
        //             steps = Mathf.RoundToInt(Mathf.Abs(plotTime / stepSize));
        //         }

        //         await UpdatePlotAsync();
        //     }
        //     // #endif
        // }

        // private async Task UpdatePlotAsync()
        // {
        //     var bodyData = PhysicsManager.bodyData;
        //     copiedBodyData = new BodyData[bodyData.Count];
        //     plotData = new Vector3[bodyData.Count][];

        //     for (int i = 0; i < bodyData.Count; i++)
        //     {
        //         if (PhysicsManager.bodies[i].lineRenderer != null || bodyData[i].type == BodyType.Celestial)
        //         {
        //             copiedBodyData[i] = new BodyData(bodyData[i].index, bodyData[i].type, bodyData[i].mass, bodyData[i].position, bodyData[i].velocity, bodyData[i].angularVelocity, bodyData[i].forceKinematic);
        //             plotData[i] = new Vector3[steps];
        //         }
        //     }

        //     cancellationTokenSource = new CancellationTokenSource();
        //     currentTask = Task.Run(() => SimulatePlot(), cancellationTokenSource.Token);
        //     await currentTask;

        //     for (int i = 0; i < copiedBodyData.Length; i++)
        //     {
        //         int index = copiedBodyData[i].index;

        //         var lineRenderer = PhysicsManager.bodies[index].lineRenderer;

        //         //if (lineRenderer == null) { continue; }

        //         lineRenderer.positionCount = steps;
        //         lineRenderer.SetPositions(plotData[index]);
        //     }

        //     currentTask = null;
        // }

        // private void SimulatePlot()
        // {
        //     for (int i = 0; i < copiedBodyData.Length; i++)
        //     {
        //         int index = copiedBodyData[i].index;

        //         for (int step = 0; step < steps; step++)
        //         {
        //             copiedBodyData[index].acceleration = PhysicsManager.Instance.Acceleration(index, copiedBodyData[index].position);

        //             copiedBodyData[index].velocity += copiedBodyData[index].acceleration * stepSize;
        //             copiedBodyData[index].position += copiedBodyData[index].velocity * stepSize;

        //             Debug.Log(copiedBodyData[index].position);

        //             plotData[index][step] = (Vector3)copiedBodyData[index].position;
        //         }
        //     }
        // }
    }
}

// lineRenderers = new LineRenderer[plotBodyData.Count];

// for (int i = 0; i < plotBodyData.Count; i++)
// {
//     if (PhysicsManager.bodies[plotBodyData[i].index].TryGetComponent(out LineRenderer lineRenderer))
//     {
//         lineRenderers[i] = lineRenderer;
//     }

//     if (lineRenderers[i] == null) { continue; }

//     Vector3[] plotPositions = plotData[i];

//     lineRenderers[i].positionCount = plotData.Length;
//     lineRenderers[i].SetPositions(plotPositions);
// }

// updatePlot = false;