using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Decel.Graphics.Planet
{
    /// Owns GPU storage for terrain tiles. The initial pool has one tile per
    /// cube face, while keeping storage independent from height sampling.
    internal sealed class PlanetTerrainTilePool : IDisposable
    {
        public const int CubeFaceTileCount = 6;
        public RenderTexture Texture { get; private set; }

        public void Create(int resolution, int tileCount, FilterMode filterMode, string name)
        {
            Release();
            Texture = new RenderTexture(resolution, resolution, 0,
                RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear)
            {
                name = name,
                dimension = TextureDimension.Tex2DArray,
                volumeDepth = tileCount,
                useMipMap = true,
                autoGenerateMips = false,
                enableRandomWrite = true,
                filterMode = filterMode,
                wrapMode = TextureWrapMode.Clamp
            };
            Texture.Create();
        }

        public void Dispose() { Release(); }

        public void Release()
        {
            if (Texture == null) return;
            Texture.Release();
            UnityEngine.Object.DestroyImmediate(Texture);
            Texture = null;
        }
    }
}
