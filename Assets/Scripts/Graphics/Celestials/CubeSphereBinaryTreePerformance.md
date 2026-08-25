# Cube-sphere CBT variants

`CubeSphereBinaryTree` is the CPU variant and remains the component used by the existing scene. It supports depth 40 with sparse 64-bit CBT storage.

`CubeSphereBinaryTreeGpu` is the migration seam for a future compute-shader implementation. It inherits the current behavior for now so it can be attached without changing the scene contract; its CBT storage and leaf processing are intentionally left ready to replace with GPU buffers and kernels.

## CPU performance changes

- Active CBT bits are kept in a sorted sparse set, so leaf iteration walks only active leaves instead of recursively traversing the full theoretical depth tree.
- Heap and bit indices use `long`, allowing depth-40 addressing without allocating a `2^D` array.
- Reduction counts remain sparse and are updated only along the split/merge path.
- Actual geometry remains camera-driven; depth 40 is an addressable maximum, not a request to materialize all possible leaves.

## Remaining CPU costs

- Triangle paths are still decoded from their root and heap index.
- Conformity closure can revisit active leaves after refinement.
- Mesh generation and upload remain CPU-side and currently use the existing `NativeArray` upload path.

## GPU path

The eventual GPU variant should use:

1. A structured buffer for the CBT bitfield/reduction tree or paged sparse nodes.
2. Atomic split/merge operations.
3. Parallel reduction kernels.
4. One thread per active leaf for triangle decoding and visibility tests.
5. Indirect mesh/vertex dispatch, avoiding CPU leaf enumeration and mesh readback.

The paper's CBT speedups come primarily from this parallel processing model; simply using 64-bit indices on the CPU does not provide the same benefit.
