// FilmGrainerBuiltin.cs
using UnityEngine;

[ExecuteInEditMode]
[RequireComponent(typeof(Camera))]
[ImageEffectAllowedInSceneView]
[AddComponentMenu("Image Effects/FilmGrainer Builtin")]
public sealed class FilmGrainerBuiltin : MonoBehaviour
{

    [SerializeField] private Shader shader;

    [Range(0f, 2f)]
    public float noiseAmount = 0.7f;

    [Range(0f, 1f)]
    public float noiseSaturation = 0.5f;

    [Range(0f, 1f)]
    public float shadowGrain = 0.2f;

    [Range(0f, 1f)]
    public float highlightGrain = 0.2f;

    [Range(0.5f, 4f)]
    public float grainScale = 1f;

    [Header("Animation")]
    public bool animate = true;
    public int seed = 1;

    private Material _material;

    private Material Material
    {
        get
        {
            if (_material == null)
            {
                if (shader == null)
                    shader = Shader.Find("Hidden/FilmGrainer/Builtin2020");

                if (shader != null)
                {
                    _material = new Material(shader)
                    {
                        hideFlags = HideFlags.HideAndDontSave
                    };
                }
            }

            return _material;
        }
    }

    private void OnDisable()
    {
        if (_material != null)
        {
            if (Application.isPlaying)
                Destroy(_material);
            else
                DestroyImmediate(_material);

            _material = null;
        }
    }

    private void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        var mat = Material;
        if (mat == null)
        {
            Graphics.Blit(src, dst);
            return;
        }

        if (!mat.shader.isSupported)
        {
            Graphics.Blit(src, dst);
            return;
        }

        mat.SetFloat("_NoiseAmount", noiseAmount);
        mat.SetFloat("_NoiseSaturation", noiseSaturation);
        mat.SetFloat("_Shadows", shadowGrain);
        mat.SetFloat("_Highlights", highlightGrain);
        mat.SetFloat("_GrainScale", grainScale);
        mat.SetFloat("_Seed", seed);
        mat.SetFloat("_FrameIndex", animate ? Time.frameCount : 0f);

        Graphics.Blit(src, dst, mat, 0);
    }
}