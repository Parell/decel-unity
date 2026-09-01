using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Decel.Graphics.Planet.Editor.Tests
{
    public sealed class PlanetTerrainCoordinatesTests
    {
        private const float Epsilon = 0.000001f;
        private const float PlanetRadius = 1000f;
        private const float DistanceToCamera = 4000f;
        private const float MipLevels = 8f;

        [Test]
        public void AllCubeEdgesAndCornersCanonicalizeIdenticallyFromEveryFace()
        {
            RequireComputeShaders();
            var inputs = new List<Vector4>();
            var groups = new List<Group>();
            int[] lods = { 0, 3, 7 };
            float[] positions = { -1f, -0.5f, 0f, 0.5f, 1f };

            foreach (int lod in lods)
            {
                for (int axisA = 0; axisA < 3; axisA++)
                    for (int axisB = axisA + 1; axisB < 3; axisB++)
                        for (int signA = -1; signA <= 1; signA += 2)
                            for (int signB = -1; signB <= 1; signB += 2)
                                foreach (float position in positions)
                                {
                                    Vector3 point = EdgePoint(axisA, signA, axisB, signB, position);
                                    AddGroup(inputs, groups, point, lod,
                                        FaceForAxis(axisA, signA), FaceForAxis(axisB, signB));
                                }
            }

            foreach (int lod in lods)
                for (int x = -1; x <= 1; x += 2)
                    for (int y = -1; y <= 1; y += 2)
                        for (int z = -1; z <= 1; z += 2)
                        {
                            Vector3 point = new Vector3(x, y, z);
                            AddGroup(inputs, groups, point, lod,
                                FaceForAxis(0, x), FaceForAxis(1, y), FaceForAxis(2, z));
                        }

            Vector4[] outputs = Canonicalize(inputs);
            foreach (Group group in groups)
            {
                Vector2 expectedUv = CubeToFaceUv(group.expectedFace, group.point);
                for (int i = group.start; i < group.end; i++)
                {
                    Assert.That(outputs[i].x, Is.EqualTo(group.expectedFace).Within(Epsilon));
                    Assert.That(outputs[i].y, Is.EqualTo(expectedUv.x).Within(Epsilon));
                    Assert.That(outputs[i].z, Is.EqualTo(expectedUv.y).Within(Epsilon));
                    AssertSameCacheSample(outputs[group.start], outputs[i]);
                }
            }
        }

        [Test]
        public void EqualAndOneLevelDifferentEdgesUseSameCoordinatesAndMipInputs()
        {
            RequireComputeShaders();
            var inputs = new List<Vector4>();
            var groups = new List<Group>();
            int[] coarseLods = { 0, 2, 5 };
            float[] positions = { -0.5f, 0f, 0.5f };

            for (int axisA = 0; axisA < 3; axisA++)
                for (int axisB = axisA + 1; axisB < 3; axisB++)
                    for (int signA = -1; signA <= 1; signA += 2)
                        for (int signB = -1; signB <= 1; signB += 2)
                            foreach (int coarseLod in coarseLods)
                                foreach (float position in positions)
                                {
                                    Vector3 point = EdgePoint(axisA, signA, axisB, signB, position);
                                    int faceA = FaceForAxis(axisA, signA);
                                    int faceB = FaceForAxis(axisB, signB);

                                    // Equal-LOD current-grid samples.
                                    AddGroup(inputs, groups, point, coarseLod, faceA, faceB);

                                    // Parent-triangle vertices use the same parent LOD and canonical
                                    // cache coordinate as the coarse neighbor's current vertex.
                                    Vector2 fineUv = CubeToFaceUv(faceA, point);
                                    int start = inputs.Count;
                                    inputs.Add(new Vector4(faceA, fineUv.x, fineUv.y, coarseLod));
                                    Vector2 coarseUv = CubeToFaceUv(faceB, point);
                                    inputs.Add(new Vector4(faceB, coarseUv.x, coarseUv.y, coarseLod));
                                    groups.Add(new Group(start, inputs.Count, point));
                                }

            Vector4[] outputs = Canonicalize(inputs);
            foreach (Group group in groups)
                for (int i = group.start + 1; i < group.end; i++)
                    AssertSameCacheSample(outputs[group.start], outputs[i]);
        }

        [Test]
        public void InteriorCoordinatesRetainTheirLocalFaceAndUv()
        {
            RequireComputeShaders();
            var inputs = new List<Vector4>
            {
                new Vector4(0, 0.25f, 0.75f, 4),
                new Vector4(3, 0.125f, 0.625f, 4),
                new Vector4(5, 0.875f, 0.375f, 4)
            };
            Vector4[] outputs = Canonicalize(inputs);
            for (int i = 0; i < inputs.Count; i++)
            {
                Assert.That(outputs[i].x, Is.EqualTo(inputs[i].x).Within(Epsilon));
                Assert.That(outputs[i].y, Is.EqualTo(inputs[i].y).Within(Epsilon));
                Assert.That(outputs[i].z, Is.EqualTo(inputs[i].z).Within(Epsilon));
            }
        }

        [Test]
        public void ParentCellAndTriangleSelectionMatchesReusableGridDiagonal()
        {
            RequireComputeShaders();
            var inputs = new List<Vector4>();
            int[] parentLods = { 0, 2, 5 };
            foreach (int parentLod in parentLods)
            {
                float grid = Mathf.Pow(2f, parentLod) * 8f;
                float cell = Mathf.Min(3f, grid - 1f);
                inputs.Add(new Vector4(0, (cell + 0.25f) / grid,
                    (cell + 0.25f) / grid, parentLod));
                inputs.Add(new Vector4(0, (cell + 0.75f) / grid,
                    (cell + 0.75f) / grid, parentLod));
                inputs.Add(new Vector4(0, 1f, 1f, parentLod));
            }

            ProjectionResult result = ProjectParent(inputs);
            for (int i = 0; i < inputs.Count; i += 3)
            {
                Assert.That(result.triangles[i].w, Is.EqualTo(0f).Within(Epsilon));
                AssertVector3(result.triangles[i], new Vector3(0.5f, 0.25f, 0.25f), Epsilon);
                Assert.That(result.triangles[i + 1].w, Is.EqualTo(1f).Within(Epsilon));
                AssertVector3(result.triangles[i + 1], new Vector3(0.25f, 0.5f, 0.25f), Epsilon);
                Assert.That(result.triangles[i + 2].w, Is.EqualTo(1f).Within(Epsilon));
                AssertVector3(result.triangles[i + 2], new Vector3(0f, 1f, 0f), Epsilon);
            }
            for (int i = 0; i < inputs.Count; i++)
                AssertVector3(result.positions[i], ExpectedParentProjection(inputs[i]), 0.0002f);
        }

        [Test]
        public void ProjectedFineVerticesRemainDistinctAndOutwardFacing()
        {
            RequireComputeShaders();
            int[] parentLods = { 0, 2, 5 };
            foreach (int face in new[] { 0, 1, 2, 3, 4, 5 })
                foreach (int parentLod in parentLods)
                {
                    float grid = Mathf.Pow(2f, parentLod) * 8f;
                    int cellX = Mathf.Min(2, (int)grid - 1);
                    int cellY = Mathf.Min(3, (int)grid - 1);
                    var inputs = new List<Vector4>();
                    for (int y = 0; y < 3; y++)
                        for (int x = 0; x < 3; x++)
                            inputs.Add(new Vector4(face, (cellX + x * 0.5f) / grid,
                                (cellY + y * 0.5f) / grid, parentLod));

                    Vector4[] positions = ProjectParent(inputs).positions;
                    for (int y = 0; y < 2; y++)
                        for (int x = 0; x < 2; x++)
                        {
                            int bottomLeft = y * 3 + x;
                            AssertOutwardTriangle(positions, bottomLeft, bottomLeft + 1,
                                bottomLeft + 3, face, parentLod);
                            AssertOutwardTriangle(positions, bottomLeft + 1, bottomLeft + 4,
                                bottomLeft + 3, face, parentLod);
                        }
                }
        }

        [Test]
        public void StitchedOddEdgeVerticesAreLinearOnCoarseEdges()
        {
            RequireComputeShaders();
            foreach (int face in new[] { 0, 1, 2, 3, 4, 5 })
                foreach (int parentLod in new[] { 0, 2, 5 })
                    for (int edge = 0; edge < 4; edge++)
                    {
                        float grid = Mathf.Pow(2f, parentLod) * 8f;
                        int segment = Mathf.Min(3, (int)grid - 1);
                        float start = segment / grid;
                        float end = (segment + 1f) / grid;
                        var inputs = new List<Vector4>
                        {
                            ProjectionInput(face, edge, start, parentLod),
                            ProjectionInput(face, edge, (start + end) * 0.5f, parentLod),
                            ProjectionInput(face, edge, end, parentLod)
                        };
                        Vector4[] positions = ProjectParent(inputs).positions;
                        Vector3 expectedMidpoint = (positions[0] + positions[2]) * 0.5f;
                        AssertVector3(positions[1], expectedMidpoint, 0.0002f);
                    }
        }

        [Test]
        public void ParentProjectionMatchesAcrossAllCubeBoundariesAndCorners()
        {
            RequireComputeShaders();
            foreach (int parentLod in new[] { 0, 2, 5 })
            {
                float grid = Mathf.Pow(2f, parentLod) * 8f;
                float edgePosition = -1f + 2f * (3.5f / grid);
                for (int axisA = 0; axisA < 3; axisA++)
                    for (int axisB = axisA + 1; axisB < 3; axisB++)
                        for (int signA = -1; signA <= 1; signA += 2)
                            for (int signB = -1; signB <= 1; signB += 2)
                            {
                                Vector3 point = EdgePoint(axisA, signA, axisB, signB, edgePosition);
                                int faceA = FaceForAxis(axisA, signA);
                                int faceB = FaceForAxis(axisB, signB);
                                Vector2 uvA = CubeToFaceUv(faceA, point);
                                Vector2 uvB = CubeToFaceUv(faceB, point);
                                Vector4[] positions = ProjectParent(new List<Vector4>
                                {
                                    new Vector4(faceA, uvA.x, uvA.y, parentLod),
                                    new Vector4(faceB, uvB.x, uvB.y, parentLod)
                                }).positions;
                                AssertVector3(positions[0], positions[1], 0.0002f);
                            }

                for (int x = -1; x <= 1; x += 2)
                    for (int y = -1; y <= 1; y += 2)
                        for (int z = -1; z <= 1; z += 2)
                        {
                            Vector3 point = new Vector3(x, y, z);
                            var inputs = new List<Vector4>();
                            for (int axis = 0; axis < 3; axis++)
                            {
                                int face = FaceForAxis(axis, point[axis] < 0f ? -1 : 1);
                                Vector2 uv = CubeToFaceUv(face, point);
                                inputs.Add(new Vector4(face, uv.x, uv.y, parentLod));
                            }
                            Vector4[] positions = ProjectParent(inputs).positions;
                            AssertVector3(positions[0], positions[1], 0.0002f);
                            AssertVector3(positions[0], positions[2], 0.0002f);
                        }
            }
        }

        [Test]
        public void SharedAnalyticHeightMatchesAcrossEveryCubeFaceEdgeAndCorner()
        {
            RequireComputeShaders();
            var inputs = new List<Vector4>();
            var groups = new List<Group>();
            float[] positions = { -1f, -0.5f, 0f, 0.5f, 1f };

            for (int axisA = 0; axisA < 3; axisA++)
                for (int axisB = axisA + 1; axisB < 3; axisB++)
                    for (int signA = -1; signA <= 1; signA += 2)
                        for (int signB = -1; signB <= 1; signB += 2)
                            foreach (float position in positions)
                            {
                                Vector3 point = EdgePoint(axisA, signA, axisB, signB, position);
                                AddGroup(inputs, groups, point, 0,
                                    FaceForAxis(axisA, signA), FaceForAxis(axisB, signB));
                            }

            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                    {
                        Vector3 point = new Vector3(x, y, z);
                        AddGroup(inputs, groups, point, 0,
                            FaceForAxis(0, x), FaceForAxis(1, y), FaceForAxis(2, z));
                    }

            float[] heights = EvaluateNormalizedHeights(inputs);
            AssertGroupsHaveMatchingHeights(heights, groups);
        }

        [Test]
        public void SharedAnalyticHeightMatchesAtSameFaceTileBoundariesAtSeveralLevels()
        {
            RequireComputeShaders();
            var inputs = new List<Vector4>();
            var pairs = new List<Vector2Int>();
            foreach (int level in new[] { 1, 3, 6 })
            {
                int tileCount = 1 << level;
                float tileSize = 1f / tileCount;
                foreach (int boundaryTile in new[] { 1, tileCount / 2, tileCount - 1 })
                    foreach (int alongTile in new[] { 0, tileCount / 2, tileCount })
                    {
                        float leftBoundary = (boundaryTile - 1) * tileSize + tileSize;
                        float rightBoundary = boundaryTile * tileSize;
                        float along = alongTile * tileSize;
                        AddHeightPair(inputs, pairs, 0, leftBoundary, along, level,
                            0, rightBoundary, along, level);

                        float bottomBoundary = (boundaryTile - 1) * tileSize + tileSize;
                        float topBoundary = boundaryTile * tileSize;
                        AddHeightPair(inputs, pairs, 0, along, bottomBoundary, level,
                            0, along, topBoundary, level);
                    }
            }

            AssertHeightPairsMatch(EvaluateNormalizedHeights(inputs), pairs);
        }

        [Test]
        public void SharedAnalyticHeightMatchesAcrossFineAndCoarseLodBoundaries()
        {
            RequireComputeShaders();
            const int coarseLevel = 2;
            const int fineLevel = coarseLevel + 1;
            float coarseSize = 1f / (1 << coarseLevel);
            float fineSize = 1f / (1 << fineLevel);
            var inputs = new List<Vector4>();
            var pairs = new List<Vector2Int>();

            // Coarse tile (1, 1) meets two fine tiles (1, 2) and (1, 3) on
            // its left edge. The different expressions model their local tile
            // coordinates, rather than comparing a duplicated UV literal.
            for (int vertex = 0; vertex <= 16; vertex++)
            {
                float coarseU = coarseSize;
                float coarseV = coarseSize + vertex * coarseSize / 16f;
                float fineU = fineSize + fineSize;
                float fineV = 2f * fineSize + vertex * fineSize / 8f;
                foreach (int face in new[] { 0, 1, 2, 3, 4, 5 })
                    AddHeightPair(inputs, pairs, face, coarseU, coarseV, coarseLevel,
                        face, fineU, fineV, fineLevel);
            }

            AssertHeightPairsMatch(EvaluateNormalizedHeights(inputs), pairs);
        }

        [Test]
        public void ReusableMeshHasOnlyNineByNineGridTopology()
        {
            var gameObject = new GameObject("Planet grid topology test");
            gameObject.SetActive(false);
            Mesh mesh = null;
            try
            {
                PlanetRenderer renderer = gameObject.AddComponent<PlanetRenderer>();
                MethodInfo buildGridMesh = typeof(PlanetRenderer).GetMethod("BuildGridMesh",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(buildGridMesh);
                mesh = (Mesh)buildGridMesh.Invoke(renderer, null);
                Assert.That(mesh.vertexCount, Is.EqualTo(81));
                Assert.That(mesh.GetIndexCount(0), Is.EqualTo(384));
                foreach (int index in mesh.GetIndices(0))
                    Assert.That(index, Is.InRange(0, 80));
            }
            finally
            {
                if (mesh != null) Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(gameObject);
            }
        }

        private static Vector4[] Canonicalize(List<Vector4> inputs)
        {
            ComputeShader compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(
                "Assets/Editor/PlanetTerrainCoordinatesTest.compute");
            Assert.IsNotNull(compute);
            int kernel = compute.FindKernel("Canonicalize");
            var inputBuffer = new ComputeBuffer(inputs.Count, 16);
            var outputBuffer = new ComputeBuffer(inputs.Count, 16);
            try
            {
                inputBuffer.SetData(inputs);
                compute.SetInt("_CoordinateCount", inputs.Count);
                compute.SetFloat("_DistanceToCamera", DistanceToCamera);
                compute.SetFloat("_PlanetRadius", PlanetRadius);
                compute.SetFloat("_MipLevels", MipLevels);
                compute.SetBuffer(kernel, "_CoordinateInputs", inputBuffer);
                compute.SetBuffer(kernel, "_CoordinateOutputs", outputBuffer);
                compute.Dispatch(kernel, Mathf.CeilToInt(inputs.Count / 64f), 1, 1);
                var outputs = new Vector4[inputs.Count];
                outputBuffer.GetData(outputs);
                return outputs;
            }
            finally
            {
                inputBuffer.Release();
                outputBuffer.Release();
            }
        }

        private static float[] EvaluateNormalizedHeights(List<Vector4> inputs)
        {
            ComputeShader compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(
                "Assets/Editor/PlanetTerrainCoordinatesTest.compute");
            Assert.IsNotNull(compute);
            int kernel = compute.FindKernel("EvaluateNormalizedHeights");
            var inputBuffer = new ComputeBuffer(inputs.Count, 16);
            var outputBuffer = new ComputeBuffer(inputs.Count, sizeof(float));
            try
            {
                inputBuffer.SetData(inputs);
                compute.SetInt("_CoordinateCount", inputs.Count);
                compute.SetVector("_NoiseParams", new Vector4(2.5f, 4f, 0.5f, 1f));
                compute.SetBuffer(kernel, "_CoordinateInputs", inputBuffer);
                compute.SetBuffer(kernel, "_HeightOutputs", outputBuffer);
                compute.Dispatch(kernel, Mathf.CeilToInt(inputs.Count / 64f), 1, 1);
                var heights = new float[inputs.Count];
                outputBuffer.GetData(heights);
                return heights;
            }
            finally
            {
                inputBuffer.Release();
                outputBuffer.Release();
            }
        }

        private static ProjectionResult ProjectParent(List<Vector4> inputs)
        {
            ComputeShader compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(
                "Assets/Editor/PlanetTerrainCoordinatesTest.compute");
            Assert.IsNotNull(compute);
            int kernel = compute.FindKernel("ProjectParent");
            var inputBuffer = new ComputeBuffer(inputs.Count, 16);
            var positionBuffer = new ComputeBuffer(inputs.Count, 16);
            var triangleBuffer = new ComputeBuffer(inputs.Count, 16);
            try
            {
                inputBuffer.SetData(inputs);
                compute.SetInt("_CoordinateCount", inputs.Count);
                compute.SetFloat("_PlanetRadius", PlanetRadius);
                compute.SetBuffer(kernel, "_CoordinateInputs", inputBuffer);
                compute.SetBuffer(kernel, "_ProjectionOutputs", positionBuffer);
                compute.SetBuffer(kernel, "_TriangleOutputs", triangleBuffer);
                compute.Dispatch(kernel, Mathf.CeilToInt(inputs.Count / 64f), 1, 1);
                var result = new ProjectionResult
                {
                    positions = new Vector4[inputs.Count],
                    triangles = new Vector4[inputs.Count]
                };
                positionBuffer.GetData(result.positions);
                triangleBuffer.GetData(result.triangles);
                return result;
            }
            finally
            {
                inputBuffer.Release();
                positionBuffer.Release();
                triangleBuffer.Release();
            }
        }

        private static Vector4 ProjectionInput(int face, int edge, float along, int parentLod)
        {
            if (edge == 0) return new Vector4(face, 0f, along, parentLod);
            if (edge == 1) return new Vector4(face, 1f, along, parentLod);
            if (edge == 2) return new Vector4(face, along, 0f, parentLod);
            return new Vector4(face, along, 1f, parentLod);
        }

        private static Vector3 ExpectedParentProjection(Vector4 input)
        {
            int parentLod = (int)input.w;
            float grid = Mathf.Pow(2f, parentLod) * 8f;
            Vector2 gridPosition = new Vector2(Mathf.Clamp01(input.y),
                Mathf.Clamp01(input.z)) * grid;
            Vector2 cell = new Vector2(Mathf.Min(Mathf.Floor(gridPosition.x), grid - 1f),
                Mathf.Min(Mathf.Floor(gridPosition.y), grid - 1f));
            Vector2 position = gridPosition - cell;
            Vector2 uv0;
            Vector2 uv1;
            Vector2 uv2;
            Vector3 weights;
            if (position.x + position.y <= 1f)
            {
                uv0 = cell / grid;
                uv1 = (cell + Vector2.right) / grid;
                uv2 = (cell + Vector2.up) / grid;
                weights = new Vector3(1f - position.x - position.y, position.x, position.y);
            }
            else
            {
                uv0 = (cell + Vector2.right) / grid;
                uv1 = (cell + Vector2.one) / grid;
                uv2 = (cell + Vector2.up) / grid;
                weights = new Vector3(1f - position.y,
                    position.x + position.y - 1f, 1f - position.x);
            }
            int face = (int)input.x;
            return TestSurfaceVertex(face, uv0) * weights.x +
                TestSurfaceVertex(face, uv1) * weights.y +
                TestSurfaceVertex(face, uv2) * weights.z;
        }

        private static Vector3 TestSurfaceVertex(int face, Vector2 uv)
        {
            Vector2 p = uv * 2f - Vector2.one;
            Vector3 normal;
            switch (face)
            {
                case 0: normal = new Vector3(1f, p.y, -p.x); break;
                case 1: normal = new Vector3(-1f, p.y, p.x); break;
                case 2: normal = new Vector3(p.x, 1f, -p.y); break;
                case 3: normal = new Vector3(p.x, -1f, p.y); break;
                case 4: normal = new Vector3(p.x, p.y, 1f); break;
                default: normal = new Vector3(-p.x, p.y, -1f); break;
            }
            normal.Normalize();
            float height = Vector3.Dot(normal, new Vector3(7f, -11f, 5f));
            return normal * (PlanetRadius + height);
        }

        private static void AssertOutwardTriangle(Vector4[] positions, int i0, int i1, int i2,
            int face, int parentLod)
        {
            Vector3 a = positions[i0];
            Vector3 b = positions[i1];
            Vector3 c = positions[i2];
            Assert.That((a - b).sqrMagnitude, Is.GreaterThan(0.000001f),
                "collapsed edge on face " + face + " LOD " + parentLod);
            Assert.That((a - c).sqrMagnitude, Is.GreaterThan(0.000001f),
                "collapsed edge on face " + face + " LOD " + parentLod);
            Vector3 cross = Vector3.Cross(b - a, c - a);
            Vector3 outward = (a + b + c).normalized;
            Assert.That(Vector3.Dot(cross, outward), Is.GreaterThan(0f),
                "folded triangle on face " + face + " LOD " + parentLod);
        }

        private static void AssertVector3(Vector4 actual, Vector3 expected, float epsilon)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(epsilon));
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(epsilon));
            Assert.That(actual.z, Is.EqualTo(expected.z).Within(epsilon));
        }

        private static void AddGroup(List<Vector4> inputs, List<Group> groups,
            Vector3 point, int lod, params int[] faces)
        {
            int start = inputs.Count;
            foreach (int face in faces)
            {
                Vector2 uv = CubeToFaceUv(face, point);
                inputs.Add(new Vector4(face, uv.x, uv.y, lod));
            }
            groups.Add(new Group(start, inputs.Count, point));
        }

        private static void AssertSameCacheSample(Vector4 expected, Vector4 actual)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(Epsilon), "cache face");
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(Epsilon), "cache U");
            Assert.That(actual.z, Is.EqualTo(expected.z).Within(Epsilon), "cache V");
            Assert.That(actual.w, Is.EqualTo(expected.w).Within(Epsilon), "cache mip");
        }

        private static void AddHeightPair(List<Vector4> inputs, List<Vector2Int> pairs,
            int firstFace, float firstU, float firstV, int firstLevel,
            int secondFace, float secondU, float secondV, int secondLevel)
        {
            int first = inputs.Count;
            inputs.Add(new Vector4(firstFace, firstU, firstV, firstLevel));
            int second = inputs.Count;
            inputs.Add(new Vector4(secondFace, secondU, secondV, secondLevel));
            pairs.Add(new Vector2Int(first, second));
        }

        private static void AssertGroupsHaveMatchingHeights(float[] heights, List<Group> groups)
        {
            foreach (Group group in groups)
                for (int i = group.start + 1; i < group.end; i++)
                    Assert.That(heights[i], Is.EqualTo(heights[group.start]).Within(Epsilon));
        }

        private static void AssertHeightPairsMatch(float[] heights, List<Vector2Int> pairs)
        {
            foreach (Vector2Int pair in pairs)
                Assert.That(heights[pair.y], Is.EqualTo(heights[pair.x]).Within(Epsilon));
        }

        private static void RequireComputeShaders()
        {
            if (!SystemInfo.supportsComputeShaders)
                Assert.Ignore("Compute shaders are not supported by this test device.");
        }

        private static Vector3 EdgePoint(int axisA, int signA, int axisB, int signB,
            float remainingPosition)
        {
            var point = Vector3.zero;
            point[axisA] = signA;
            point[axisB] = signB;
            point[3 - axisA - axisB] = remainingPosition;
            return point;
        }

        private static int FaceForAxis(int axis, int sign)
        {
            return axis * 2 + (sign < 0 ? 1 : 0);
        }

        private static int CanonicalFace(Vector3 point)
        {
            Vector3 magnitude = new Vector3(Mathf.Abs(point.x), Mathf.Abs(point.y), Mathf.Abs(point.z));
            if (magnitude.x >= magnitude.y && magnitude.x >= magnitude.z)
                return FaceForAxis(0, point.x < 0f ? -1 : 1);
            if (magnitude.y >= magnitude.z)
                return FaceForAxis(1, point.y < 0f ? -1 : 1);
            return FaceForAxis(2, point.z < 0f ? -1 : 1);
        }

        private static Vector2 CubeToFaceUv(int face, Vector3 point)
        {
            switch (face)
            {
                case 0: return new Vector2(1f - point.z, point.y + 1f) * 0.5f;
                case 1: return new Vector2(point.z + 1f, point.y + 1f) * 0.5f;
                case 2: return new Vector2(point.x + 1f, 1f - point.z) * 0.5f;
                case 3: return new Vector2(point.x + 1f, point.z + 1f) * 0.5f;
                case 4: return new Vector2(point.x + 1f, point.y + 1f) * 0.5f;
                default: return new Vector2(1f - point.x, point.y + 1f) * 0.5f;
            }
        }

        private struct Group
        {
            public readonly int start;
            public readonly int end;
            public readonly Vector3 point;
            public readonly int expectedFace;

            public Group(int start, int end, Vector3 point)
            {
                this.start = start;
                this.end = end;
                this.point = point;
                expectedFace = CanonicalFace(point);
            }
        }

        private struct ProjectionResult
        {
            public Vector4[] positions;
            public Vector4[] triangles;
        }
    }
}
