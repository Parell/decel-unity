using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    [DefaultExecutionOrder(-10)]
    public class ShadowCasterManager : MonoBehaviour
    {
        public static ShadowCasterManager Instance;
        [SerializeField] private Transform starTransform;
        [SerializeField] private List<ShadowCaster> shadowCasters;

        private const int MAX_SHADOWS = 4;

        [SerializeField] private RenderTexture[] renderTextures;
        private Camera silhouetteCamera;


        private void OnEnable()
        {
            Instance = this;
            renderTextures = new RenderTexture[MAX_SHADOWS];
            CreateSilhouetteCamera();
        }

        private void OnDisable()
        {
            if (silhouetteCamera != null) { DestroyImmediate(silhouetteCamera.gameObject); }
            for (int i = 0; i < renderTextures.Length; i++)
            {
                if (renderTextures[i] != null)
                {
                    renderTextures[i].Release();
                    DestroyImmediate(renderTextures[i]);
                    renderTextures[i] = null;
                }
            }
        }

        private void CreateSilhouetteCamera()
        {
            if (silhouetteCamera != null) { return; }
            GameObject cameraObject = new GameObject("SilhouetteCamera", typeof(Camera));
            cameraObject.hideFlags = HideFlags.DontSave;
            silhouetteCamera = cameraObject.GetComponent<Camera>();
            silhouetteCamera.enabled = false;
            silhouetteCamera.orthographic = true;
            silhouetteCamera.clearFlags = CameraClearFlags.SolidColor;
            silhouetteCamera.backgroundColor = Color.white;
            silhouetteCamera.allowHDR = false;
            silhouetteCamera.allowMSAA = false;
            silhouetteCamera.allowDynamicResolution = false;
            silhouetteCamera.useOcclusionCulling = false;
            silhouetteCamera.renderingPath = RenderingPath.Forward;
            silhouetteCamera.cullingMask = 0;
            silhouetteCamera.orthographicSize = 1;
            silhouetteCamera.nearClipPlane = 0.01f;
            silhouetteCamera.farClipPlane = 100;
        }

        public void AddShadowCaster(ShadowCaster shadowCaster)
        {
            if (shadowCasters.Contains(shadowCaster)) { return; }
            shadowCasters.Add(shadowCaster);
        }

        public void RemoveShadowCaster(ShadowCaster shadowCaster)
        {
            shadowCasters.Remove(shadowCaster);
        }

        private void Update()
        {
            if (starTransform == null || silhouetteCamera == null) { return; }

            int count = Mathf.Min(shadowCasters.Count, Mathf.Min(4, MAX_SHADOWS));

            for (int i = 0; i < count; i++)
            {
                var shadowCaster = shadowCasters[i];
                if (renderTextures[i] == null)
                {
                    int size = shadowCaster.shadowTextureSize;
                    renderTextures[i] = new RenderTexture(size, size, 0, RenderTextureFormat.R8);
                    renderTextures[i].wrapMode = TextureWrapMode.Clamp;
                    renderTextures[i].filterMode = FilterMode.Point;
                    renderTextures[i].name = shadowCaster.gameObject.name;
                }

                RenderSilhouetteToRenderTexture(shadowCaster, renderTextures[i]);

                Shader.SetGlobalTexture("_CelestialShadowTexture" + i, renderTextures[i]);
                Matrix4x4 projection = GL.GetGPUProjectionMatrix(silhouetteCamera.projectionMatrix, false) * silhouetteCamera.worldToCameraMatrix;
                Shader.SetGlobalMatrix("_WorldToShadow" + i, projection);
                Shader.SetGlobalVector("_ShadowCasterPosition" + i, shadowCaster.scaledTransform.position);
            }

            for (int i = count; i < MAX_SHADOWS; i++)
            {
                Shader.SetGlobalTexture("_CelestialShadowTexture" + i, Texture2D.whiteTexture);
                Shader.SetGlobalMatrix("_WorldToShadow" + i, Matrix4x4.identity);
                Shader.SetGlobalVector("_ShadowBodyPos" + i, Vector4.zero);
            }
        }

        private void RenderSilhouetteToRenderTexture(ShadowCaster shadowCaster, RenderTexture renderTexture)
        {
            Vector3 starDirection = -starTransform.forward;
            Vector3 position = shadowCaster.scaledTransform.position;
            float radius = shadowCaster.radius * shadowCaster.scaledTransform.lossyScale.x;

            silhouetteCamera.transform.SetPositionAndRotation(position - (starDirection * (radius * 1.1f)), Quaternion.LookRotation(starDirection, Vector3.up));
            silhouetteCamera.orthographicSize = radius * 1.1f;
            silhouetteCamera.farClipPlane = radius * 2;
            int layer = shadowCaster.scaledTransform.gameObject.layer;
            silhouetteCamera.cullingMask = 1 << layer;
            silhouetteCamera.targetTexture = renderTexture;
            silhouetteCamera.Render();

            var material = shadowCaster.silhouetteMaterial;
            if (material == null) { material = new Material(Shader.Find("Hidden/Shadow")); }

            // // Clear and draw
            // RenderTexture previous = RenderTexture.active;
            // RenderTexture.active = renderTexture;
            // //Graphics.SetRenderTarget(renderTexture);
            // GL.Clear(true, true, Color.white);
            // // Graphics.DrawMesh for correct projection
            Graphics.DrawMesh(shadowCaster.scaledMesh, shadowCaster.scaledTransform.localToWorldMatrix, material, layer, silhouetteCamera, 0);
            // RenderTexture.active = previous;
            // //Graphics.SetRenderTarget(previous);


            silhouetteCamera.targetTexture = null;
        }
    }
}
