# About Decel

**Defeat the enemies to win.** N-body orbital mechanics "no patched conics". Combat will be similar to Children of a dead earth but more reliant on skill and piloting. Technical but a small scope; a world, weapons, and a way to get around.

## Todo
### Planets
- GPU planets with CPU collisions
- seamless planet LOD switching
- planetary GPU atmosphere, using LUTs
- GPU base cloud layers, using image billboards
---
### Simulator
- add Continuous Dynamic Like prediction to main body position so that it does not miss bodies on frame sweep. The resulting system is essentially a event-driven CCD layer on top of Unity, with PhysX handling ordinary-speed dynamics and a solver taking over when the discrete timestep stops being physically useful.
- test relitivistic movement and corrections.
- remove keplerian functions use pure computation for AI and editor
- without downloading burst/jobs implement SIMD and parallel computation for main simulation
- display trajectories with the predictionManager use a editor tool for design of planets
- display lines with a gpu shader
- add atmospheric drag/lift, and solar radiation pressure
---
### Standardize into API
- make a common projectile spawner to spawn any body at some state
- extract gun visuals and use spawner
- use spawner for particles etc.
- improve reference frame definition for measurments
- use single or multiple shooting method for AI movement
- see is you can make vessel and mover more distinct in their functions, possibly renaming them.
---
### Destruction
- part health and deletion and spawning of destroyed variants
- structural integrity model, spin, linear, collsions
- damage types, thermal, physical, spread values
- dialouge system for vessels based on triggers, mostly just pointless monolouge
---
### Feeling
- spawn vessels that leave/flee stations/combat
- render image through main vessel and zoom in for railgun aiming and targeting
- missile interceptor vs kill missile, missile approch pattern based on scoring
- Hollow Six (aggressive, flawless maneuvering) and Saint Vector (high-G suicide burns)
- Sound blips / audio feedback
---
### General
- Design game as a sandbox, all features unlocked from the beginning but your play style is the fun
- Design around a high score system, based on time, and execution(damage, fuel, collateral damage)
- Game boss is the decel frame around sun, generally AI will deside if they want to transfer and intercept you
  - Either you rush the boss or kill your way around for maximum score

- Get codex to trigger complilation reliably



using UnityEngine;

public class PlanetCollisionPatch : MonoBehaviour
{
    public Transform planet;
    public Rigidbody target;

    public float planetRadius = 1000f;
    public float terrainHeight = 20f;

    public int resolution = 16;
    public float patchSize = 50f;

    public float rebuildDistance = 5f;

    private MeshCollider meshCollider;
    private Mesh mesh;

    private Vector3 lastBuildPosition;

    void Awake()
    {
        mesh = new Mesh();
        mesh.name = "Planet Collision Patch";

        meshCollider = gameObject.AddComponent<MeshCollider>();
        meshCollider.sharedMesh = mesh;
    }

    void FixedUpdate()
    {
        if (!target)
            return;

        if (Vector3.Distance(
                target.position,
                lastBuildPosition) > rebuildDistance)
        {
            BuildPatch();
            lastBuildPosition = target.position;
        }
    }

    void BuildPatch()
    {
        Vector3 planetCenter = planet.position;

        // Direction from planet center toward rigidbody
        Vector3 up =
            (target.position - planetCenter).normalized;

        // Build tangent axes
        Vector3 tangent =
            Vector3.Cross(up, Vector3.up);

        // Avoid degeneracy near poles
        if (tangent.sqrMagnitude < 0.001f)
            tangent = Vector3.Cross(up, Vector3.right);

        tangent.Normalize();

        Vector3 bitangent =
            Vector3.Cross(up, tangent).normalized;

        int vertsPerSide = resolution + 1;

        Vector3[] vertices =
            new Vector3[vertsPerSide * vertsPerSide];

        int[] triangles =
            new int[resolution * resolution * 6];

        // Point directly underneath rigidbody
        Vector3 surfaceCenter =
            planetCenter + up * planetRadius;

        for (int y = 0; y <= resolution; y++)
        {
            for (int x = 0; x <= resolution; x++)
            {
                float fx =
                    ((float)x / resolution - 0.5f) * patchSize;

                float fy =
                    ((float)y / resolution - 0.5f) * patchSize;

                // Start with tangent-plane position
                Vector3 sample =
                    surfaceCenter +
                    tangent * fx +
                    bitangent * fy;

                // Project back onto sphere
                Vector3 direction =
                    (sample - planetCenter).normalized;

                float height =
                    GetTerrainHeight(direction);

                Vector3 worldVertex =
                    planetCenter +
                    direction * (planetRadius + height);

                // Mesh vertices are local to patch object
                vertices[y * vertsPerSide + x] =
                    transform.InverseTransformPoint(worldVertex);
            }
        }

        int tri = 0;

        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                int i =
                    y * vertsPerSide + x;

                triangles[tri++] = i;
                triangles[tri++] = i + vertsPerSide;
                triangles[tri++] = i + 1;

                triangles[tri++] = i + 1;
                triangles[tri++] = i + vertsPerSide;
                triangles[tri++] = i + vertsPerSide + 1;
            }
        }

        // Remove collider while modifying mesh
        meshCollider.sharedMesh = null;

        mesh.Clear();
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        meshCollider.sharedMesh = mesh;
    }

    float GetTerrainHeight(Vector3 direction)
    {
        // Replace this with the same terrain function
        // your GPU planet uses.

        float scale = 3f;

        Vector3 p = direction * scale;

        float noise =
            Mathf.PerlinNoise(p.x + p.z, p.y + p.z);

        return (noise - 0.5f) * 2f * terrainHeight;
    }
}