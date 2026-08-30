using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Decel.Graphics.Planet.Editor.Tests
{
    public sealed class PlanetTerrainBakeTests
    {
        [Test]
        public void ComputeBakeProducesFiniteSixFaceRgbaFloatPyramids()
        {
            if (!SystemInfo.supportsComputeShaders)
                Assert.Ignore("Compute shaders are not supported by this test device.");

            const int resolution = 32;
            ComputeShader compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(
                "Assets/Scripts/Graphics/Planet/PlanetTerrainBake.compute");
            Assert.IsNotNull(compute);

            RenderTexture generated = new RenderTexture(resolution, resolution, 0,
                RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear)
            {
                dimension = UnityEngine.Rendering.TextureDimension.Tex2DArray,
                volumeDepth = PlanetTerrainBakeAsset.FaceCount,
                useMipMap = true,
                autoGenerateMips = false,
                enableRandomWrite = true
            };
            generated.Create();
            RenderTexture generatedMinMax = new RenderTexture(resolution, resolution, 0,
                RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear)
            {
                dimension = UnityEngine.Rendering.TextureDimension.Tex2DArray,
                volumeDepth = PlanetTerrainBakeAsset.FaceCount,
                useMipMap = true,
                autoGenerateMips = false,
                enableRandomWrite = true
            };
            generatedMinMax.Create();
            Texture2DArray heightmap = null;
            Texture2DArray minMaxPyramid = null;
            try
            {
                int kernel = compute.FindKernel("GenerateHeightmap");
                compute.SetInt("_Resolution", resolution);
                compute.SetVector("_NoiseParams", new Vector4(2.5f, 4f, 0.5f, 1f));
                compute.SetTexture(kernel, "_Heightmap", generated);
                compute.Dispatch(kernel, resolution / 8, resolution / 8,
                    PlanetTerrainBakeAsset.FaceCount);
                generated.GenerateMips();

                heightmap = new Texture2DArray(resolution, resolution,
                    PlanetTerrainBakeAsset.FaceCount, TextureFormat.RGBAFloat, true, true);
                PlanetRendererEditor.ReadbackTextureArray(generated, heightmap, heightmap.mipmapCount);

                int baseKernel = compute.FindKernel("GenerateMinMaxBase");
                compute.SetInt("_Resolution", resolution);
                compute.SetTexture(baseKernel, "_HeightmapSource", generated, 0);
                compute.SetTexture(baseKernel, "_MinMaxPyramid", generatedMinMax, 0);
                compute.Dispatch(baseKernel, resolution / 8, resolution / 8,
                    PlanetTerrainBakeAsset.FaceCount);
                int reduceKernel = compute.FindKernel("ReduceMinMax");
                for (int mip = 1, size = resolution / 2; mip < heightmap.mipmapCount; mip++, size /= 2)
                {
                    compute.SetInt("_Resolution", size);
                    compute.SetTexture(reduceKernel, "_MinMaxSource", generatedMinMax, mip - 1);
                    compute.SetTexture(reduceKernel, "_MinMaxPyramid", generatedMinMax, mip);
                    compute.Dispatch(reduceKernel, Mathf.CeilToInt(size / 8f),
                        Mathf.CeilToInt(size / 8f), PlanetTerrainBakeAsset.FaceCount);
                }
                minMaxPyramid = new Texture2DArray(resolution, resolution,
                    PlanetTerrainBakeAsset.FaceCount, TextureFormat.RGBAFloat, true, true);
                PlanetRendererEditor.ReadbackTextureArray(generatedMinMax, minMaxPyramid,
                    minMaxPyramid.mipmapCount);

                Assert.AreEqual(resolution, heightmap.width);
                Assert.AreEqual(resolution, heightmap.height);
                Assert.AreEqual(PlanetTerrainBakeAsset.FaceCount, heightmap.depth);
                Assert.AreEqual(6, heightmap.mipmapCount);
                Assert.AreEqual(TextureFormat.RGBAFloat, heightmap.format);
                Assert.AreEqual(TextureFormat.RGBAFloat, minMaxPyramid.format);
                for (int face = 0; face < PlanetTerrainBakeAsset.FaceCount; face++)
                {
                    Color[] heights = heightmap.GetPixels(face, 0);
                    float minimumHeight = float.PositiveInfinity;
                    float maximumHeight = float.NegativeInfinity;
                    foreach (Color height in heights)
                    {
                        Assert.IsFalse(float.IsNaN(height.r) || float.IsInfinity(height.r));
                        minimumHeight = Mathf.Min(minimumHeight, height.r);
                        maximumHeight = Mathf.Max(maximumHeight, height.r);
                    }
                    Assert.That(maximumHeight - minimumHeight, Is.GreaterThan(0.001f));

                    for (int mip = 1, size = resolution / 2; mip < minMaxPyramid.mipmapCount; mip++, size /= 2)
                    {
                        Color[] parents = minMaxPyramid.GetPixels(face, mip);
                        Color[] children = minMaxPyramid.GetPixels(face, mip - 1);
                        int childSize = size * 2;
                        for (int y = 0; y < size; y++)
                            for (int x = 0; x < size; x++)
                            {
                                Color parent = parents[y * size + x];
                                int child = (y * 2) * childSize + x * 2;
                                float minimum = Mathf.Min(children[child].r, children[child + 1].r,
                                    children[child + childSize].r, children[child + childSize + 1].r);
                                float maximum = Mathf.Max(children[child].g, children[child + 1].g,
                                    children[child + childSize].g, children[child + childSize + 1].g);
                                Assert.That(parent.r, Is.LessThanOrEqualTo(minimum + 0.001f));
                                Assert.That(parent.g, Is.GreaterThanOrEqualTo(maximum - 0.001f));
                            }
                    }
                }
            }
            finally
            {
                if (heightmap != null) Object.DestroyImmediate(heightmap);
                if (minMaxPyramid != null) Object.DestroyImmediate(minMaxPyramid);
                generated.Release();
                Object.DestroyImmediate(generated);
                generatedMinMax.Release();
                Object.DestroyImmediate(generatedMinMax);
            }
        }
    }
}
