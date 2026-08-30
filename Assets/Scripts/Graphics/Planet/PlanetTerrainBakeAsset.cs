using UnityEngine;

namespace Decel.Graphics.Planet
{
    /// Metadata and the baked heightmap for a planet terrain cache.
    [CreateAssetMenu(fileName = "PlanetTerrainBake", menuName = "Decel/Planet/Terrain Bake")]
    public sealed class PlanetTerrainBakeAsset : ScriptableObject
    {
        public const int CurrentVersion = 1;
        public const int MinResolution = 32;
        public const int MaxResolution = 512;
        public const int FaceCount = 6;

        [Header("Baked Textures")]
        [SerializeField] private Texture2DArray heightmap;
        [SerializeField] private Texture2DArray minMaxPyramid;

        [Header("Bake Settings")]
        [Tooltip("Resolution of each cube face in the baked heightmap.")]
        [SerializeField] private int resolution = 256;
        [Tooltip("Terrain noise parameters used to produce the baked heightmap: frequency, lacunarity, gain, and reserved value.")]
        [SerializeField] private Vector4 noiseParameters = new Vector4(2.5f, 4f, 0.5f, 1f);
        [SerializeField] private int version = CurrentVersion;

        public Texture2DArray Heightmap
        {
            get { return heightmap; }
        }

        public Texture2DArray MinMaxPyramid
        {
            get { return minMaxPyramid; }
        }

        public int Resolution
        {
            get { return resolution; }
        }

        public Vector4 NoiseParameters
        {
            get { return noiseParameters; }
        }

        public int Version
        {
            get { return version; }
        }

        public void SetBakeData(Texture2DArray bakedHeightmap, Texture2DArray bakedMinMaxPyramid,
            int bakedResolution, Vector4 bakedNoiseParameters)
        {
            heightmap = bakedHeightmap;
            minMaxPyramid = bakedMinMaxPyramid;
            resolution = bakedResolution;
            noiseParameters = bakedNoiseParameters;
            version = CurrentVersion;
        }

        /// Returns true when the asset contains a complete, compatible bake.
        public bool IsValid()
        {
            string error;
            return TryValidate(out error);
        }

        /// Validates the asset and returns a human-readable reason when invalid.
        public bool TryValidate(out string error)
        {
            if (heightmap == null)
            {
                error = "Heightmap is not assigned.";
                return false;
            }

            if (heightmap.format != TextureFormat.RGBAFloat)
            {
                error = "Heightmap must use the RGBAFloat format.";
                return false;
            }

            if (minMaxPyramid == null)
            {
                error = "Min/max pyramid is not assigned.";
                return false;
            }

            if (!IsValidResolution(resolution))
            {
                error = string.Format("Resolution must be a power of two between {0} and {1}.", MinResolution, MaxResolution);
                return false;
            }

            if (!HasExpectedFaceLayout(heightmap, resolution))
            {
                error = "Heightmap must have six slices, with each slice matching the bake resolution.";
                return false;
            }

            if (!HasExpectedFaceLayout(minMaxPyramid, resolution))
            {
                error = "Min/max pyramid must have six slices, with each slice matching the bake resolution.";
                return false;
            }

            if (minMaxPyramid.format != TextureFormat.RGBAFloat)
            {
                error = "Min/max pyramid must use the RGBAFloat format.";
                return false;
            }

            int expectedMipCount = MipCount(resolution);
            if (heightmap.mipmapCount < expectedMipCount)
            {
                error = "Heightmap does not contain the full mip chain for the bake resolution.";
                return false;
            }

            if (minMaxPyramid.mipmapCount < expectedMipCount)
            {
                error = "Min/max pyramid does not contain the full mip chain for the bake resolution.";
                return false;
            }

            if (!IsValidNoiseParameters(noiseParameters))
            {
                error = "Noise parameters must be finite, with positive frequency/lacunarity and gain in the 0..1 range.";
                return false;
            }

            if (version <= 0)
            {
                error = "Version must be greater than zero.";
                return false;
            }

            error = string.Empty;
            return true;
        }

        public static bool IsValidResolution(int value)
        {
            return value >= MinResolution && value <= MaxResolution && Mathf.IsPowerOfTwo(value);
        }

        public static bool IsValidNoiseParameters(Vector4 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z) && IsFinite(value.w) &&
                value.x > 0f && value.y >= 1.5f && value.z >= 0f && value.z <= 1f;
        }

        private static bool HasExpectedFaceLayout(Texture2DArray texture, int expectedResolution)
        {
            return texture.width == expectedResolution && texture.height == expectedResolution &&
                texture.depth == FaceCount;
        }

        private static int MipCount(int size)
        {
            int count = 1;
            while (size > 1)
            {
                size >>= 1;
                count++;
            }

            return count;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private void OnValidate()
        {
            resolution = Mathf.Clamp(resolution, MinResolution, MaxResolution);
            if (!Mathf.IsPowerOfTwo(resolution))
            {
                resolution = Mathf.ClosestPowerOfTwo(resolution);
            }

            noiseParameters.y = Mathf.Max(1.5f, noiseParameters.y);
            noiseParameters.z = Mathf.Clamp01(noiseParameters.z);
            version = Mathf.Max(1, version);
        }
    }
}
