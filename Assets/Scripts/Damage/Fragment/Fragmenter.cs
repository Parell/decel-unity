using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Decel
{
    public static class Fragmenter
    {
        public static void Fracture(GameObject sourceObject, FractureOptions options, GameObject fragmentTemplate, Transform parent, bool saveToDisk = false, string saveFolderPath = "")
        {
            FragmentData sourceMesh = new FragmentData(sourceObject.GetComponent<MeshFilter>().sharedMesh);

            var fragments = new Queue<FragmentData>();
            fragments.Enqueue(sourceMesh);

            FragmentData topSlice, bottomSlice;
            while (fragments.Count < options.fragmentCount)
            {
                FragmentData meshData = fragments.Dequeue();
                meshData.CalculateBounds();
                Vector3 normal = new Vector3(options.xAxis ? Random.Range(-1f, 1f) : 0f, options.yAxis ? Random.Range(-1f, 1f) : 0f, options.zAxis ? Random.Range(-1f, 1f) : 0f);
                MeshSlicer.Slice(meshData, normal, meshData.Bounds.center, options.textureScale, options.textureOffset, out topSlice, out bottomSlice);
                fragments.Enqueue(topSlice);
                fragments.Enqueue(bottomSlice);
            }

            int i = 0;
            foreach (FragmentData meshData in fragments)
            {
                CreateFragment(meshData, sourceObject, fragmentTemplate, parent, saveToDisk, saveFolderPath, options.detectFloatingFragments, ref i);
            }
        }

        public static void Slice(GameObject sourceObject, Vector3 sliceNormal, Vector3 sliceOrigin, SliceOptions options, GameObject fragmentTemplate, Transform parent)
        {
            FragmentData sourceMesh = new FragmentData(sourceObject.GetComponent<MeshFilter>().sharedMesh);
            FragmentData topSlice, bottomSlice;

            MeshSlicer.Slice(sourceMesh, sliceNormal, sliceOrigin, options.textureScale, options.textureOffset, out topSlice, out bottomSlice);

            int i = 0;
            CreateFragment(topSlice, sourceObject, fragmentTemplate, parent, false, "", options.detectFloatingFragments, ref i);
            CreateFragment(bottomSlice, sourceObject, fragmentTemplate, parent, false, "", options.detectFloatingFragments, ref i);
        }

        private static void CreateFragment(FragmentData fragmentMeshData, GameObject sourceObject, GameObject fragmentTemplate, Transform parent, bool saveToDisk, string saveFolderPath, bool detectFloatingFragments, ref int i)
        {
            if (fragmentMeshData.Triangles.Length == 0) { return; }

            Mesh[] meshes;
            Mesh fragmentMesh = fragmentMeshData.ToMesh();

            if (detectFloatingFragments) { meshes = MeshUtils.FindDisconnectedMeshes(fragmentMesh); }
            else { meshes = new Mesh[] { fragmentMesh }; }

            var parentSize = sourceObject.GetComponent<MeshFilter>().sharedMesh.bounds.size;
            var parentMass = (float)sourceObject.GetComponentInParent<Body>().bodyData.mass;

            for (int k = 0; k < meshes.Length; k++)
            {
                GameObject fragment = UnityEngine.Object.Instantiate(fragmentTemplate, parent);
                fragment.name = "Fragment" + i;
                fragment.transform.localPosition = Vector3.zero;
                fragment.transform.localRotation = Quaternion.identity;
                fragment.transform.localScale = sourceObject.transform.localScale;

                meshes[k].name = Guid.NewGuid().ToString();

                var meshFilter = fragment.GetComponent<MeshFilter>();
                meshFilter.sharedMesh = meshes[k];

                var collider = fragment.GetComponent<MeshCollider>();

                collider.sharedMesh = meshes[k];
                collider.convex = true;
                collider.sharedMaterial = fragment.GetComponent<Collider>().sharedMaterial;

#if UNITY_EDITOR
                if (saveToDisk)
                {
                    string path = saveFolderPath + "/" + meshes[k].name + ".asset";
                    AssetDatabase.CreateAsset(meshes[k], path);
                }
#endif
                i++;
            }
        }
    }
}