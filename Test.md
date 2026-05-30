Implement a lightweight spacecraft structural-destruction system in Unity for a one-person workflow. The input is a final art model split into peices like (antenna, cab, Liquid fuel, Panel, Piston, Sensor, Thruster-1, Thruster-2, Strut), a easy hand-authored structural model. The system must break the craft into believable physical chunks under thrust, spin, impact, and compression. And data should be infered from bounds and a scriptable object of the properties it should also be as minimal as posiable not hundreds of prameters to tune.

Requirements:

Create a preprocessing pipeline that takes a ship mesh and produces:

1. Chunk segmentation.
2. Chunk classification by person.
3. A structural adjacency graph.
4. Automatically estimated mass, thickness, and strength properties from data in editor before build.
5. Runtime breakable connections.

Chunk segmentation:

* Automatically split the mesh into chunks using practical heuristics.
* Prefer a few meaningful chunks over many tiny ones.
* Chunks should roughly correspond to panels, frames, modules, and appendages.
* Make it easy for person to drag select the chunks and assign a data object.

Chunk classification:
For each chunk, classify it into one of:

* Panel: broad and thin.
* Frame: long and thin structural member.
* Module: compact and bulky.
* Appendage: protruding piece with likely few supports.

Use cheap geometric heuristics from the chunk mesh:

* Bounding box dimensions.
* Estimated volume.
* Aspect ratios.
* Surface area.
* Thickness proxy.
* Connection count / graph degree.

Structural graph:

* Build a graph from chunk adjacency, not a tree.
* Nodes represent chunks.
* Edges represent physical structural connections between touching or near-touching chunks.
* Two chunks should connect if they overlap, intersect, or have a sufficiently large nearby seam/contact region.
* Compute per-edge seam/contact metrics such as seam length, seam area proxy, and effective thickness.

Mass and thickness estimation:

* Estimate volume if possible.
* If the mesh or chunk is open use Bounding box and a precent of volume structure slider.
* Compute thickness proxy using a cheap geometric estimate use the minimum bounding-box dimension.
* Assign mass as density[type] * effectiveVolume.
* Use relative game-style values, not real engineering units.

Automatic strength assignment:
Do not use hand-authored strengths per part.
Assign strengths automatically using:
strength = materialPreset * geometryProxy * roleModifier

Create material presets for:

* Panel
* Frame
* Module
* Appendage

Each preset should contain relative coefficients for:

* Density
* Tension strength
* Shear strength
* Bending strength
* Compression strength
* Buckling sensitivity

Per connection, compute:

* tensionStrength = tensionPreset * seamArea
* shearStrength = shearPreset * seamArea
* bendingStrength = bendingPreset * seamArea * effectiveThickness^2
* bucklingStrength = compressionPreset * seamArea / (1 + slenderness^2 * bucklingFactor)

Where:

* seamArea is a seam/contact proxy.
* slenderness = connectionLength / max(effectiveThickness, epsilon)

Topology modifiers:

* Degree-1 nodes should be treated as cantilever-like appendages and have amplified bending at the root.
* High-degree nodes should carry more load but may have a modest strength multiplier.
* Heavy chunks mounted on weak small seams should be likely to rip off.
* Broad thin chunks should buckle under compression before thick frame chunks do.

Runtime loading:
Support these load types:

1. Thrust loading.
2. Spin loading.
3. Local impact loading.

Thrust:

* Apply inertial force to chunks based on mass and ship acceleration.
* Route load through the structural graph from chunks toward thrust-bearing supports.
* A simplified graph-based accumulation is acceptable.

Spin:

* Compute centrifugal load per chunk from mass, radius to spin axis, and angular velocity squared.
* Apply outward load to the structural graph.
* This should naturally stress central hubs and mounts.

Impact:

* Inject local impulse/damage into the nearest chunk(s).
* Spread some damage to adjacent connections.
* Allow local damage to trigger cascading structural failure.

Failure evaluation:
Track for each connection:

* Tension
* Compression
* Shear
* Bending

Compute a failure ratio:
max(
tension / tensionStrength,
compression / bucklingStrength,
shear / shearStrength,
bending / bendingStrength
)

If the ratio exceeds 1:

* degrade the connection,
* optionally reduce stiffness first,
* then fail it if overload persists or exceeds a hard threshold.

Connected-component breakup:

* When connections fail, recompute connected components of the graph.
* Detached components should become separate rigid bodies.
* Preserve chunk meshes and transforms.
* Support spawning detached pieces into the scene.

Implementation constraints:

* Keep the system game-oriented and lightweight.
* Prefer robust approximations over engineering accuracy.
* Avoid FEM or volumetric stress simulation.
* Use local graph load propagation and relative strength formulas.
* Optimize for believable breakup, not exact physics.

Unity implementation details:

Look into the fragment system and the files there most of the work is done, just needs new structure and many improvments for simplicity. 

Damageable has some basic systems for when simpleDamage == false

Prefracture helps when spliting but want this to be more automatic id possiable






You are working in an existing Unity project.

Goal:
Implement a lightweight, game-oriented spacecraft structural destruction system that turns a final art spacecraft model, split into named pieces, into believable physical chunks that can fail under thrust, spin, impact, and compression.

Important:
Before writing code, inspect the existing repo and identify the current fragment/destruction-related systems. Pay special attention to:
- The existing fragment system.
- Damageable, especially behavior when simpleDamage == false.
- Prefracture and any editor splitting/preprocessing tools.

Do not replace working systems unnecessarily. Refactor and extend what already exists where practical.

Target workflow:
This must support a one-person Unity workflow. The artist/designer should be able to:
1. Import or select a final art model already split into coarse pieces such as antenna, cab, liquid fuel, panel, piston, sensor, thruster, strut, etc.
2. Run an editor preprocessing step.
3. Review detected chunks in the editor.
4. Drag-select or multi-select chunks.
5. Assign a small number of ScriptableObject presets.
6. Build and run without hand-authoring per-part strength values.

Keep the system simple. Avoid hundreds of tunable parameters.

Core feature requirements:

1. Editor preprocessing pipeline

Create or update an editor pipeline that takes a ship root object or mesh hierarchy and produces:

- Chunk segmentation.
- Chunk classification.
- A structural adjacency graph.
- Automatically estimated mass, thickness, and strength data.
- Runtime breakable connections.

The preprocessing data should be computed in the editor before build and serialized into a lightweight asset or component data structure.

2. Chunk segmentation

Use practical heuristics, not expensive simulation.

If the art model is already split into child meshes, treat those child meshes as initial chunks.

If additional splitting is supported, prefer fewer meaningful chunks over many tiny fragments.

Chunks should roughly correspond to:
- Panels.
- Frames.
- Modules.
- Appendages.

Add editor tooling that makes chunks easy to view, select, and assign presets to.

3. Chunk classification

Classify each chunk into one of:

- Panel: broad and thin.
- Frame: long and thin structural member.
- Module: compact and bulky.
- Appendage: protruding part with few supports.

Use cheap geometric heuristics:
- Bounds dimensions.
- Estimated volume.
- Aspect ratios.
- Surface area proxy.
- Thickness proxy.
- Structural graph degree / connection count.

Allow manual override in the editor, but automatic classification should work well enough by default.

4. Structural graph

Build a graph, not a tree.

- Nodes = chunks.
- Edges = physical connections between chunks.
- Connect chunks if their bounds overlap, meshes intersect, or they have a sufficiently large nearby seam/contact region.
- Store per-edge seam/contact metrics:
  - seam area proxy
  - seam length proxy
  - effective thickness
  - connection length
  - local direction data if useful

Use robust approximations. Do not use FEM or volumetric stress simulation.

5. Mass and thickness estimation

Estimate each chunk’s physical/gameplay data automatically:

- Estimate volume from mesh if available.
- If the mesh is open or volume cannot be reliably computed, fall back to bounds volume multiplied by a structural fill percentage.
- Estimate thickness using a cheap proxy, usually the minimum bounds dimension or a clamped derived value.
- Assign mass as:

  mass = densityByRole * effectiveVolume

Use relative game-style units, not real engineering units.

6. Material / role presets

Create ScriptableObject presets for:

- Panel
- Frame
- Module
- Appendage

Each preset should contain only a small number of relative coefficients:

- density
- tension strength
- shear strength
- bending strength
- compression strength
- buckling sensitivity
- optional global toughness/damage damping value

Avoid per-part hand-authored strength values.

7. Automatic connection strength

For each connection, compute strength from role presets and geometry.

Use formulas equivalent to:

tensionStrength = tensionPreset * seamArea

shearStrength = shearPreset * seamArea

bendingStrength = bendingPreset * seamArea * effectiveThickness^2

bucklingStrength = compressionPreset * seamArea / (1 + slenderness^2 * bucklingFactor)

where:

slenderness = connectionLength / max(effectiveThickness, epsilon)

Use averaged, weaker-side, or configurable role blending when two different chunk types connect.

8. Topology modifiers

Apply simple graph-based modifiers:

- Degree-1 nodes behave like cantilever appendages and should experience amplified bending at the root.
- High-degree nodes may receive a modest structural multiplier but should carry more accumulated load.
- Heavy chunks attached through small seams should be likely to rip off.
- Broad thin chunks should buckle under compression before thick frame chunks.

9. Runtime load support

Support these runtime load types:

A. Thrust loading

- Apply inertial force to chunks based on mass and ship acceleration.
- Route load through the structural graph toward thrust-bearing supports.
- A simplified graph accumulation is acceptable.
- Stress should build around mounts, frames, tanks, and thruster supports.

B. Spin loading

- Compute centrifugal load per chunk from:
  - mass
  - radius to spin axis
  - angular velocity squared
- Push load outward through the graph.
- Central hubs and mounts should naturally become stressed.

C. Impact loading

- Inject local impulse/damage into the nearest chunk or chunks.
- Spread a percentage of stress/damage to adjacent connections.
- Allow local damage to trigger cascading structural failure.

10. Failure evaluation

Track per connection:

- tension load
- compression load
- shear load
- bending load
- accumulated damage
- current stiffness / health

Compute failure ratio:

max(
  tension / tensionStrength,
  compression / bucklingStrength,
  shear / shearStrength,
  bending / bendingStrength
)

If ratio exceeds 1:
- degrade the connection
- optionally reduce stiffness first
- fail the connection if overload persists or exceeds a hard threshold

Include a small persistence/damping model so single-frame numerical spikes do not always instantly destroy the ship unless the overload is severe.

11. Connected-component breakup

When one or more connections fail:

- Recompute connected components of the graph.
- Any detached component should become a separate Rigidbody object.
- Preserve chunk meshes, transforms, velocity, angular velocity, and visual state.
- Spawn or activate detached pieces in the scene.
- Keep the original still-connected component stable.

12. Runtime architecture

Implement the system with clear separation between:

- Editor preprocessing.
- Serialized structural data.
- Runtime load evaluation.
- Runtime connection failure.
- Runtime detached-piece spawning.

Prefer simple, readable C# classes over overly generic architecture.

1.  Debugging and editor visualization

Add practical debug views:

- Draw chunk bounds.
- Draw graph edges.
- Color connections by stress ratio.
- Show chunk classification labels.
- Show mass/thickness/volume estimates.
- Show failed connections.
- Add an editor button to rebuild preprocessing data.

14. Performance constraints

Keep this lightweight and game-oriented:

- No FEM.
- No voxel simulation.
- No expensive per-frame mesh analysis.
- Runtime should operate on precomputed graph data.
- Per-frame work should scale mainly with chunks + connections.
- Use approximations that are stable and believable.

15. Compatibility constraints

- Keep the existing project compiling.
- Preserve existing public APIs unless there is a strong reason to change them.
- Do not break existing simpleDamage behavior.
- If current fragment/Damageable/Prefracture systems already solve part of this, reuse them.
- Add comments only where the logic is non-obvious.

Implementation process:

1. Inspect the repo and summarize the relevant existing files/classes.
2. Propose a short implementation plan.
3. Implement the smallest coherent version of the system.
4. Add editor preprocessing and visualization.
5. Add runtime load/failure/breakup logic.
6. Add or update tests if the repo has a test setup.
7. Run available validation:
   - Unity compile check if available.
   - Existing tests if available.
   - Formatting/linting if configured.
8. Provide a final summary of:
   - changed files
   - how to use the system in Unity
   - what was validated
   - any known limitations

Done when:

- A ship made of coarse child mesh parts can be preprocessed into structural chunks.
- Chunks are auto-classified into Panel, Frame, Module, or Appendage.
- A graph of breakable structural connections is generated.
- Mass, thickness, and strength are estimated automatically from geometry and presets.
- Runtime thrust, spin, and impact can stress the graph.
- Connections degrade/fail using tension, compression, shear, and bending ratios.
- Detached connected components become separate Rigidbody pieces.
- The system is usable by one person without tuning per-part strength values.