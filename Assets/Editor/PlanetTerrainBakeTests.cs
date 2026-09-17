using NUnit.Framework;
using System.IO;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Decel.Graphics.Planet.Editor.Tests
{
    public sealed class PlanetTerrainBakeTests
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct TileRequest
        {
            public uint face, level, x, y, slot;
        }

        [Test]
        public void SurfaceBakeProducesFiniteHeightGradientGutterAndConsistentMips()
        {
            if (!SystemInfo.supportsComputeShaders)
                Assert.Ignore("Compute shaders are not supported by this test device.");
            const int interior = 32;
            const int padded = interior + 2;
            ComputeShader compute = LoadCompute();
            RenderTexture surface = CreateArray(padded, 1, RenderTextureFormat.ARGBFloat, true);
            ComputeBuffer request = new ComputeBuffer(1, sizeof(uint) * 5);
            try
            {
                request.SetData(new[] { new TileRequest { face = 4, slot = 0 } });
                int bake = compute.FindKernel("BakeSurfaceRows");
                SetCommon(compute, bake, request, interior, padded, padded);
                compute.SetTexture(bake, "_SurfacePool", surface, 0);
                compute.Dispatch(bake, Groups(padded), Groups(padded), 1);

                int reduce = compute.FindKernel("ReduceSurfaceMip");
                for (int mip = 1, output = padded >> 1, source = padded;
                    output > 0; mip++, source = output, output >>= 1)
                {
                    SetCommon(compute, reduce, request, interior, output, output);
                    compute.SetInt("_SourceResolution", source);
                    compute.SetTexture(reduce, "_SurfaceSource", surface, mip - 1);
                    compute.SetTexture(reduce, "_SurfacePool", surface, mip);
                    compute.Dispatch(reduce, Groups(output), Groups(output), 1);
                }

                Color[] basePixels = Read(surface, 0);
                AssertFinite(basePixels);
                for (int y = 1; y <= interior; y++)
                    for (int x = 2; x < interior; x++)
                    {
                        float numerical = (basePixels[y * padded + x + 1].r -
                            basePixels[y * padded + x - 1].r) * (interior - 1) * 0.5f;
                        Assert.That(basePixels[y * padded + x].g,
                            Is.EqualTo(numerical).Within(0.08f));
                    }

                for (int mip = 1, size = padded >> 1; size >= 2; mip++, size >>= 1)
                {
                    Color[] pixels = Read(surface, mip);
                    AssertFinite(pixels);
                    int y = size / 2;
                    for (int x = 1; x < size - 1; x++)
                    {
                        float numerical = (pixels[y * size + x + 1].r -
                            pixels[y * size + x - 1].r) * (size - 1) * 0.5f;
                        Assert.That(pixels[y * size + x].g,
                            Is.EqualTo(numerical).Within(0.08f));
                    }
                }
            }
            finally
            {
                request.Release();
                surface.Release();
                Object.DestroyImmediate(surface);
            }
        }

        [Test]
        public void GeometryPagesMatchOnSiblingBoundary()
        {
            if (!SystemInfo.supportsComputeShaders)
                Assert.Ignore("Compute shaders are not supported by this test device.");
            ComputeShader compute = LoadCompute();
            RenderTexture geometry = CreateArray(33, 2, RenderTextureFormat.RFloat, false);
            ComputeBuffer request = new ComputeBuffer(1, sizeof(uint) * 5);
            try
            {
                int kernel = compute.FindKernel("BakeGeometryRows");
                TileRequest left = new TileRequest { face = 4, level = 1, slot = 0 };
                TileRequest right = new TileRequest
                {
                    face = 4, level = 1, x = 1u << 29, slot = 1
                };
                foreach (TileRequest tile in new[] { left, right })
                {
                    request.SetData(new[] { tile });
                    SetCommon(compute, kernel, request, 32, 33, 33);
                    compute.SetTexture(kernel, "_GeometryPool", geometry);
                    compute.Dispatch(kernel, Groups(33), Groups(33), 1);
                }
                float[] leftPixels = ReadFloat(geometry, 0);
                float[] rightPixels = ReadFloat(geometry, 1);
                for (int y = 0; y < 33; y++)
                    Assert.That(leftPixels[y * 33 + 32],
                        Is.EqualTo(rightPixels[y * 33]).Within(0.00001f));
            }
            finally
            {
                request.Release();
                geometry.Release();
                Object.DestroyImmediate(geometry);
            }
        }

        [Test]
        public void RenderShaderContainsNoProceduralTerrainNoise()
        {
            string shader = File.ReadAllText("Assets/Scripts/Graphics/Planet/PlanetTerrain.shader");
            StringAssert.DoesNotContain("PlanetTerrainNoise", shader);
            StringAssert.DoesNotContain("PlanetTerrainNormalizedHeight", shader);
            StringAssert.DoesNotContain("ValueNoise", shader);
        }

        private static ComputeShader LoadCompute()
        {
            ComputeShader compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(
                "Assets/Scripts/Graphics/Planet/PlanetTerrainBake.compute");
            Assert.IsNotNull(compute);
            return compute;
        }

        private static RenderTexture CreateArray(int size, int depth,
            RenderTextureFormat format, bool mips)
        {
            RenderTexture texture = new RenderTexture(size, size, 0, format,
                RenderTextureReadWrite.Linear)
            {
                dimension = TextureDimension.Tex2DArray,
                volumeDepth = depth,
                useMipMap = mips,
                autoGenerateMips = false,
                enableRandomWrite = true
            };
            texture.Create();
            return texture;
        }

        private static void SetCommon(ComputeShader compute, int kernel,
            ComputeBuffer request, int interior, int output, int rows)
        {
            compute.SetInt("_InteriorResolution", interior);
            compute.SetInt("_OutputResolution", output);
            compute.SetInt("_RowStart", 0);
            compute.SetInt("_RowCount", rows);
            // Low-frequency parameters let the finite-difference check isolate
            // the analytic derivative without undersampling high FBM octaves.
            compute.SetVector("_NoiseParams", new Vector4(0.5f, 1.5f, 0.2f, 1f));
            compute.SetBuffer(kernel, "_TileRequests", request);
        }

        private static Color[] Read(RenderTexture texture, int mip)
        {
            int size = Mathf.Max(1, texture.width >> mip);
            AsyncGPUReadbackRequest request = AsyncGPUReadback.Request(texture, mip,
                0, size, 0, size, 0, 1, TextureFormat.RGBAFloat);
            request.WaitForCompletion();
            Assert.IsFalse(request.hasError);
            return request.GetData<Color>().ToArray();
        }

        private static float[] ReadFloat(RenderTexture texture, int slice)
        {
            AsyncGPUReadbackRequest request = AsyncGPUReadback.Request(texture, 0,
                0, 33, 0, 33, slice, 1, TextureFormat.RFloat);
            request.WaitForCompletion();
            Assert.IsFalse(request.hasError);
            return request.GetData<float>().ToArray();
        }

        private static void AssertFinite(Color[] pixels)
        {
            foreach (Color pixel in pixels)
                Assert.IsFalse(float.IsNaN(pixel.r) || float.IsInfinity(pixel.r) ||
                    float.IsNaN(pixel.g) || float.IsInfinity(pixel.g) ||
                    float.IsNaN(pixel.b) || float.IsInfinity(pixel.b));
        }

        private static int Groups(int value) { return (value + 7) / 8; }
    }
}
