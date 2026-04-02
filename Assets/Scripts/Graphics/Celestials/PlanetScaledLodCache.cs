using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CubeSphereBinaryTree))]
    public class PlanetScaledLodCache : MonoBehaviour
    {
        [SerializeField] private CubeSphereBinaryTree source;
        [SerializeField] private int[] storedDepths = { 0, 2, 4, 6 };
        [SerializeField] private bool rebuildOnEnable = true;

        private readonly Dictionary<int, Mesh> lodMeshes = new Dictionary<int, Mesh>(8);

        private void Awake()
        {
            if (source == null) { source = GetComponent<CubeSphereBinaryTree>(); }
        }

        private void OnEnable()
        {
            if (!Application.isPlaying || !rebuildOnEnable) { return; }
            BuildCache();
        }

        private void OnDisable()
        {
            DisposeCache();
        }

        [ContextMenu("Build LOD Cache")]
        public void BuildCache()
        {
            if (source == null) { source = GetComponent<CubeSphereBinaryTree>(); }
            if (source == null) { return; }

            DisposeCache();
            for (int i = 0; i < storedDepths.Length; i++)
            {
                int depth = Mathf.Max(0, storedDepths[i]);
                if (lodMeshes.ContainsKey(depth)) { continue; }

                Mesh lodMesh = source.BuildLodMeshSnapshot(depth, useCurrentMorph: false);
                if (lodMesh == null) { continue; }
                lodMeshes.Add(depth, lodMesh);
            }
        }

        public bool TryGetLodMesh(int depth, out Mesh lodMesh)
        {
            return lodMeshes.TryGetValue(Mathf.Max(0, depth), out lodMesh);
        }

        public Mesh GetNearestLodMesh(int requestedDepth)
        {
            if (lodMeshes.Count == 0) { return null; }

            Mesh closest = null;
            int closestDelta = int.MaxValue;
            int clampedRequestedDepth = Mathf.Max(0, requestedDepth);
            foreach (KeyValuePair<int, Mesh> kvp in lodMeshes)
            {
                int delta = Mathf.Abs(kvp.Key - clampedRequestedDepth);
                if (delta >= closestDelta) { continue; }
                closest = kvp.Value;
                closestDelta = delta;
            }

            return closest;
        }

        private void DisposeCache()
        {
            foreach (KeyValuePair<int, Mesh> kvp in lodMeshes)
            {
                if (kvp.Value == null) { continue; }
                Destroy(kvp.Value);
            }
            lodMeshes.Clear();
        }
    }
}
