using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Decel.Graphics.Planet;

namespace Decel.Graphics.Planet.Editor
{
    [CustomEditor(typeof(PlanetRenderer))]
    public sealed class PlanetRendererEditor : UnityEditor.Editor
    {
        public const string TerrainBakeOutputFolder = "Assets/Generated/PlanetTerrainBakes";

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawDefaultInspector();
            serializedObject.ApplyModifiedProperties();

            PlanetRenderer renderer = (PlanetRenderer)target;
            string outputPath = GetDeterministicBakePath(renderer);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Terrain Bake", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Generates a six-face, mipmapped RHalf heightmap with the terrain bake compute shader.", MessageType.Info);
            EditorGUILayout.SelectableLabel(outputPath, EditorStyles.textField, GUILayout.Height(EditorGUIUtility.singleLineHeight));

            if (GUILayout.Button("Bake Terrain", GUILayout.Height(28f)))
            {
                EnsureOutputFolder();
                BakeTerrain(renderer, outputPath);
            }
        }

        private static void BakeTerrain(PlanetRenderer renderer, string outputPath)
        {
            ComputeShader compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(
                "Assets/Scripts/Graphics/Planet/PlanetTerrainBake.compute");
            if (compute == null)
            {
                Debug.LogError("PlanetTerrainBake.compute could not be loaded.", renderer);
                return;
            }

            SerializedObject serializedRenderer = new SerializedObject(renderer);
            int resolution = Mathf.ClosestPowerOfTwo(Mathf.Clamp(
                serializedRenderer.FindProperty("terrainHeightmapResolution").intValue, 32, 512));
            Vector4 noise = serializedRenderer.FindProperty("terrainNoise").vector4Value;
            int mipCount = 1 + Mathf.FloorToInt(Mathf.Log(resolution, 2f));
            RenderTexture generated = new RenderTexture(resolution, resolution, 0,
                RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear)
            {
                name = "Planet Terrain Heightmap (GPU)",
                dimension = UnityEngine.Rendering.TextureDimension.Tex2DArray,
                volumeDepth = PlanetTerrainBakeAsset.FaceCount,
                useMipMap = true,
                autoGenerateMips = false,
                enableRandomWrite = true,
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            generated.Create();

            int kernel = compute.FindKernel("GenerateHeightmap");
            compute.SetInt("_Resolution", resolution);
            compute.SetVector("_NoiseParams", noise);
            compute.SetTexture(kernel, "_Heightmap", generated);
            compute.Dispatch(kernel, Mathf.CeilToInt(resolution / 8f),
                Mathf.CeilToInt(resolution / 8f), PlanetTerrainBakeAsset.FaceCount);
            generated.GenerateMips();

            RenderTexture generatedMinMax = new RenderTexture(resolution, resolution, 0,
                RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear)
            {
                name = "Planet Terrain Min Max (GPU)",
                dimension = UnityEngine.Rendering.TextureDimension.Tex2DArray,
                volumeDepth = PlanetTerrainBakeAsset.FaceCount,
                useMipMap = true,
                autoGenerateMips = false,
                enableRandomWrite = true,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            generatedMinMax.Create();
            int minMaxBaseKernel = compute.FindKernel("GenerateMinMaxBase");
            compute.SetInt("_Resolution", resolution);
            compute.SetTexture(minMaxBaseKernel, "_HeightmapSource", generated, 0);
            compute.SetTexture(minMaxBaseKernel, "_MinMaxPyramid", generatedMinMax, 0);
            compute.Dispatch(minMaxBaseKernel, Mathf.CeilToInt(resolution / 8f),
                Mathf.CeilToInt(resolution / 8f), PlanetTerrainBakeAsset.FaceCount);

            int reduceKernel = compute.FindKernel("ReduceMinMax");
            for (int mip = 1, size = resolution >> 1; mip < mipCount; mip++, size >>= 1)
            {
                compute.SetInt("_Resolution", size);
                compute.SetTexture(reduceKernel, "_MinMaxSource", generatedMinMax, mip - 1);
                compute.SetTexture(reduceKernel, "_MinMaxPyramid", generatedMinMax, mip);
                compute.Dispatch(reduceKernel, Mathf.CeilToInt(size / 8f),
                    Mathf.CeilToInt(size / 8f), PlanetTerrainBakeAsset.FaceCount);
            }

            Texture2DArray heightmap = new Texture2DArray(resolution, resolution,
                PlanetTerrainBakeAsset.FaceCount, TextureFormat.RGBAFloat, true, true)
            {
                name = "Planet Terrain Heightmap",
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 0
            };
            ReadbackTextureArray(generated, heightmap, mipCount);
            Texture2DArray minMaxPyramid = new Texture2DArray(resolution, resolution,
                PlanetTerrainBakeAsset.FaceCount, TextureFormat.RGBAFloat, true, true)
            {
                name = "Planet Terrain Min Max",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 0
            };
            ReadbackTextureArray(generatedMinMax, minMaxPyramid, mipCount);
            generated.Release();
            Object.DestroyImmediate(generated);
            generatedMinMax.Release();
            Object.DestroyImmediate(generatedMinMax);

            PlanetTerrainBakeAsset bake = AssetDatabase.LoadAssetAtPath<PlanetTerrainBakeAsset>(outputPath);
            if (bake == null)
            {
                bake = ScriptableObject.CreateInstance<PlanetTerrainBakeAsset>();
                AssetDatabase.CreateAsset(bake, outputPath);
            }
            else
            {
                SerializedObject oldAsset = new SerializedObject(bake);
                Object oldHeightmap = oldAsset.FindProperty("heightmap").objectReferenceValue;
                if (oldHeightmap != null)
                    Object.DestroyImmediate(oldHeightmap, true);
                Object oldMinMax = oldAsset.FindProperty("minMaxPyramid").objectReferenceValue;
                if (oldMinMax != null)
                    Object.DestroyImmediate(oldMinMax, true);
            }

            AssetDatabase.AddObjectToAsset(heightmap, bake);
            AssetDatabase.AddObjectToAsset(minMaxPyramid, bake);
            bake.SetBakeData(heightmap, minMaxPyramid, resolution, noise);
            EditorUtility.SetDirty(heightmap);
            EditorUtility.SetDirty(minMaxPyramid);
            EditorUtility.SetDirty(bake);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Baked planet terrain heightmap: " + outputPath, bake);
        }

        internal static void ReadbackTextureArray(RenderTexture source, Texture2DArray destination,
            int mipCount)
        {
            for (int mip = 0; mip < mipCount; mip++)
            {
                int size = Mathf.Max(1, source.width >> mip);
                for (int face = 0; face < PlanetTerrainBakeAsset.FaceCount; face++)
                {
                    AsyncGPUReadbackRequest request = AsyncGPUReadback.Request(source, mip,
                        0, size, 0, size, face, 1, TextureFormat.RGBAFloat);
                    request.WaitForCompletion();
                    if (request.hasError)
                    {
                        throw new System.InvalidOperationException(string.Format(
                            "GPU readback failed for '{0}', face {1}, mip {2}.",
                            source.name, face, mip));
                    }

                    destination.SetPixelData(request.GetData<Color>(), mip, face);
                }
            }

            // SetPixelData updates the CPU-side storage which Unity serializes.
            // Upload it without rebuilding the mip chain that was generated on the GPU.
            destination.Apply(false, false);
        }

        public static string GetDeterministicBakePath(PlanetRenderer renderer)
        {
            if (renderer == null)
            {
                return TerrainBakeOutputFolder + "/PlanetTerrainBake.asset";
            }

            string sceneName = renderer.gameObject.scene.IsValid()
                ? renderer.gameObject.scene.name
                : "UnsavedScene";
            string hierarchyPath = GetHierarchyPath(renderer.transform);
            string fileName = SanitizePathPart(sceneName) + "_" + SanitizePathPart(hierarchyPath) + ".asset";
            return TerrainBakeOutputFolder + "/" + fileName;
        }

        private static void EnsureOutputFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Generated"))
            {
                AssetDatabase.CreateFolder("Assets", "Generated");
            }

            if (!AssetDatabase.IsValidFolder(TerrainBakeOutputFolder))
            {
                AssetDatabase.CreateFolder("Assets/Generated", "PlanetTerrainBakes");
            }
        }

        private static string GetHierarchyPath(Transform transform)
        {
            var path = new StringBuilder(transform.name);
            while (transform.parent != null)
            {
                transform = transform.parent;
                path.Insert(0, transform.name + "/");
            }

            return path.ToString();
        }

        private static string SanitizePathPart(string value)
        {
            var sanitized = new StringBuilder(value.Length);
            foreach (char character in value)
            {
                sanitized.Append(char.IsLetterOrDigit(character) || character == '_' || character == '-'
                    ? character
                    : '_');
            }

            return sanitized.Length == 0 ? "Planet" : sanitized.ToString();
        }
    }
}
