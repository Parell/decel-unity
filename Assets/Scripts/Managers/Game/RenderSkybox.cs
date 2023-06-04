using UnityEngine;

public class RenderSkybox : MonoBehaviour
{
    [SerializeField] Color backgroundColor = Color.black;
    [SerializeField] private RenderTexture renderTexture;
    [SerializeField] private Material material;

    private void LateUpdate()
    {
        UpdateCubemap(63);
    }

    private void UpdateCubemap(int faceMask)
    {
        var go = new GameObject("CubemapCamera");
        go.AddComponent<Camera>();
        go.hideFlags = HideFlags.HideAndDontSave;
        go.transform.position = transform.position;
        go.transform.rotation = Quaternion.identity;
        var camera = go.GetComponent<Camera>();
        camera.farClipPlane = 100;
        camera.clearFlags = CameraClearFlags.Color;
        camera.backgroundColor = backgroundColor;
        camera.enabled = false;

        renderTexture.depth = 16;
        renderTexture.dimension = UnityEngine.Rendering.TextureDimension.Cube;
        renderTexture.hideFlags = HideFlags.HideAndDontSave;
        material.SetTexture("_Tex", renderTexture);

        camera.transform.position = transform.position;
        camera.RenderToCubemap(renderTexture, faceMask);
        Destroy(camera);
        Destroy(gameObject);
    }
}
