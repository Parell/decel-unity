DONE
- Remove if triangle.active and triangle.visible and continue, This causes branching, instead store visable and active in seperate lists and change on the fly

HIGH
- Fix CubeSphere triangle neighbor updating https://www.osti.gov/servlets/purl/632827
- Have multiple subdivision on a split call so that depth is always correct
- Smoothing group
- Add vertex morphing (bottom of page 6) https://www.osti.gov/servlets/purl/632827
- Remove faces if active has children, you need to find the depth of the tree, then work backwards removing unnesesary memory
- Rework triangle creation and destruction so that there is pooling of memory
- Test moving information to the computationside with compression of data.

- Docking
- Salvaging
- Upgrades

LOW
- Move PID to controls side between 0-1
- Fix guns shooting at spawned missiles / missiles spawned at zero and moved
- Fix missile explosion happening on destruction / explosion spawned at zero and moved
- Laser, explosion on hit
- AI Station keeping, pathfinding, combat
- Text typer utilities
- Quest status UI
- Docking
- Atmosphere
- Placement tools https://www.youtube.com/watch?v=Ww12q6HsmJA&t=1476s
- Shatterer destruction
- Make damaged version of ships
- Multithread Physics.BakeMesh
- Camera based heightmaps add to noise
- Rentry
- Click to zoom out to orbital view
- Gpu line drawing
- Story https://docs.google.com/document/d/18xtt89WwpkpjtPY0LMVQoaDXmvD4gSd8JeQmpYvifHE/edit?tab=t.0

// if (triangle.depth + 1 == triangle.baseNeighbor.depth) {} // Need to split baseNeighbor before or in this case after, should happen before to reduce neighbor searchs
// can be romoved to only use edge1 if the root quad is split into four triangles like a halfedge.

// better normaization for cube sphere.
// Vector2 circle;
//     circle.x = square.x* Mathf.Sqrt(1f - square.y* square.y* 0.5f);
//     circle.y = square.y* Mathf.Sqrt(1f - square.x* square.x* 0.5f);
//                          1 / MathExtensions.FastInverseSqrt(...)

//     float x2 = v.x * v.x;
//     float y2 = v.y * v.y;
//     float z2 = v.z * v.z;
//     Vector3 s;
//     s.x = v.x* Mathf.Sqrt(1f - y2 / 2f - z2 / 2f + y2* z2 / 3f);
//     s.y = v.y* Mathf.Sqrt(1f - x2 / 2f - z2 / 2f + x2* z2 / 3f);
//     s.z = v.z* Mathf.Sqrt(1f - x2 / 2f - y2 / 2f + x2* y2 / 3f);


// Vector3 v1 = WorldToClipSpace(transform.position + triangle.v1);
// Vector3 v2 = WorldToClipSpace(transform.position + triangle.v2);
// Vector3 v3 = WorldToClipSpace(transform.position + triangle.v3);

// float area = 0.5f * Mathf.Abs(v1.x * (v2.y - v3.y) + v2.x * (v3.y - v1.y) + v3.x * (v1.y - v2.y));

// if (triangle.depth < 7 && area > areaThreshold * (1 + thresholdBuffer))
// {
//     triangle.wantedDepth = Mathf.Clamp(triangle.depth + 1, 0, 7); // Go deeper if area is large
// }
// else if (triangle.depth > 0 && area < areaThreshold * (1 - thresholdBuffer))
// {
//     triangle.wantedDepth = Mathf.Clamp(triangle.depth - 1, 0, 7); // Ascend if area is too small
// }
// else
// {
//     triangle.wantedDepth = triangle.depth; // Maintain current depth
// } 

// private void Culling(Triangle triangle, Vector3 cameraPosition, Plane[] frustumPlanes)
// {
// Culling criteria: Only split if inside frustrum, Merge outside as much as possible

//     triangle.visible = false;

//     bool isFrontFacing = Vector3.Dot(triangle.normal, cameraPosition - (transform.position + triangle.center)) > 0;

//     Vector3 center = triangle.bounds.center;
//     triangle.bounds.center += transform.position;
//     bool isInFrustum = GeometryUtility.TestPlanesAABB(frustumPlanes, triangle.bounds);
//     triangle.bounds.center = center;

//     triangle.visible = isFrontFacing && isInFrustum;
// }

// Once bitmasking is implimented, get lower depths to decide culling to reduce face culling cost, use equation in screenshot folder.

//         Vector2[] uvs = new Vector2[vertices.Count];

//         float planetScriptSizeDivide = (1 / planetScript.size);
//         float twoPiDivide = (1 / (2 * Mathf.PI));

//         for (int i = 0; i < uvs.Length; i++)
//         {
//             Vector3 d = vertices[i] * planetScriptSizeDivide;
//             float u = 0.5f + Mathf.Atan2(d.z, d.x) * twoPiDivide;
//             float v = 0.5f - Mathf.Asin(d.y) / Mathf.PI;

//             uvs[i] = new Vector2(u, v);
//         }

// Remove frustrum culling or use bigger bounds on higher levels to do frustrums.

// [System.Serializable]
// public struct Triangle
// {
//     public uint index;
//     public ushort compressed;
//     public Vector3 v1, v2, v3;

//     public Triangle(uint index, ushort compressed, Vector3 v1, Vector3 v2, Vector3 v3)
//     {
//         this.index = index;
//         this.compressed = compressed;
//         this.v1 = v1;
//         this.v2 = v2;
//         this.v3 = v3;
//     }

//     public (Vector3, Vector3) GetEdge(int edge)
//     {
//         if (edge == 0)
//         {
//             return (v1, v2);
//         }
//         else if (edge == 1)
//         {
//             return (v2, v3);
//         }
//         else
//         {
//             return (v3, v1);
//         }
//     }

//     public static ushort Pack(byte depth, bool active, bool visible)
//     {
//         ushort packedData = depth; // Store the byte
//         if (active) packedData |= 1 << 8; // Set bit 8 if active is true
//         if (visible) packedData |= 1 << 9; // Set bit 9 if visible is true
//         return packedData;
//     }

//     public static ushort PackDepth(byte depth, ushort packedData)
//     {
//         bool active = (packedData & (1 << 8)) != 0;
//         bool visible = (packedData & (1 << 9)) != 0;

//         return Pack(depth, active, visible);
//     }

//     public static ushort PackActive(bool active, ushort packedData)
//     {
//         byte depth = (byte)(packedData & 0xFF);
//         bool visible = (packedData & (1 << 9)) != 0;

//         return Pack(depth, active, visible);
//     }

//     public static ushort PackVisible(bool visible, ushort packedData)
//     {
//         byte depth = (byte)(packedData & 0xFF);
//         bool active = (packedData & (1 << 8)) != 0;

//         return Pack(depth, active, visible);
//     }

//     public static (byte depth, bool active, bool visible) Unpack(ushort packedData)
//     {
//         byte depth = (byte)(packedData & 0xFF); // Extract bits 0-7
//         bool active = (packedData & (1 << 8)) != 0; // Check bit 8
//         bool visible = (packedData & (1 << 9)) != 0; // Check bit 9
//         return (depth, active, visible);
//     }

//     public static byte UnpackDepth(ushort packedData)
//     {
//         return (byte)(packedData & 0xFF); // Extract bits 0-7
//     }

//     public static bool UnpackActive(ushort packedData)
//     {
//         return (packedData & (1 << 8)) != 0; // Check bit 8
//     }

//     public static bool UnpackVisible(ushort packedData)
//     {
//         return (packedData & (1 << 9)) != 0; // Check bit 9
//     }
// }

//     float b = Vector3.Distance(planetScript.transform.TransformDirection(normalizedPos * planetScript.size) +
//     planetScript.transform.position, planetScript.player.position);

// if (Mathf.Acos(((planetScript.size * planetScript.size) + (b * b) -
//     planetScript.distanceToPlayerPow2) / (2 * planetScript.size * b)) > planetScript.cullingMinAngle)
// {
//     terrainFace.visibleChildren.Add(this);
// }

// https://www.gamedev.net/tutorials/programming/graphics/binary-triangle-trees-and-terrain-tessellation-r806/
// https://arxiv.org/html/2407.02215v1#S2.F4