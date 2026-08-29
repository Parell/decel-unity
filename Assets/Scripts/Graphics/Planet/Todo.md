- bake the six-face heightmap as an asset
- generate it using a compute shader


GPU culling is repeated every frame and uses append-buffer atomics

  The compute shader performs six frustum tests plus horizon math per patch:

  Assets/Scripts/Graphics/Planet/PlanetCulling.compute:16.

  This is reasonable, but the append buffer can become a contention point when many patches are visible. Measure it before replacing it. If it becomes significant, consider:

  - hierarchical culling of parent patches before children
  - two-pass visibility flags plus prefix-sum compaction
  - maintaining a GPU quadtree rather than testing every leaf
  - skipping dispatch when camera projection/frustum and planet state are unchanged




LOD rebuilds can cause CPU spikes

  RebuildLod() traverses a quadtree recursively through an explicit stack. Its cost is approximately O(N), where N is the number of visited nodes, and it uses several square roots, normalizations, and patch-
  radius calculations per node.

  See Assets/Scripts/Graphics/Planet/PlanetRenderer.cs:348.

  The test scene allows maxLod: 20, although its error threshold is relatively loose:

  Assets/Test.unity:264.

  Recommended improvements:

  - instrument rebuild duration and patch count
  - rebuild asynchronously or over multiple frames
  - use a persistent quadtree with incremental split/merge updates
  - add hysteresis to prevent rapid split/merge churn
  - use squared error tests where possible

Terrain vertex cost scales with every visible patch

  The reusable mesh has:

  - 153 vertices per patch
  - 192 triangles per patch
  - 576 indices per patch

  See Assets/Scripts/Graphics/Planet/PlanetRenderer.cs:513.

  Each vertex performs cube-to-sphere normalization, distance calculation, heightmap sampling, matrix transforms, and skirt logic in Assets/Scripts/Graphics/Planet/PlanetTerrain.shader:64.

  At high patch counts, this is likely the dominant GPU cost. The next improvements should be:

  - reduce grid resolution for distant LODs, e.g. 5×5 or 3×3 grids
  - use separate mesh variants by LOD band
  - remove skirt vertices once cracks are prevented through neighbor-aware stitching
  - avoid pow() per vertex by precomputing a per-LOD skirt scale table or using exp2()


The patch topology only changes after RebuildLod(), so upload only when:

  - LOD traversal rebuilds
  - buffer capacity changes

  This removes an O(P) CPU→GPU transfer every frame, where P is the number of LOD patches.
- bake the six-face heightmap as an asset
- generate it using a compute shader
