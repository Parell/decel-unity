using UnityEngine;

[DefaultExecutionOrder(100)]
public class Pixelate : MonoBehaviour
{
	[Range(1, 1920)]
	public int horizontal = 20;
	[Range(1, 1080)]
	public int vertical = 20;
	public Material material;

	private void OnRenderImage(RenderTexture src, RenderTexture dest)
	{
		if (material == null)
		{
			Graphics.Blit(src, dest);
			return;
		}

		Graphics.Blit(src, dest, material);
	}

	private void Update()
	{
		if (material == null) { return; }

		material.SetInt("_Horizontal", horizontal);
		material.SetInt("_Vertical", vertical);
	}
}
