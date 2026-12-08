using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RawImage))]
public class ScanlineOverlay : MonoBehaviour
{
    public int lineSpacing = 4;
    [Range(0f, 1f)] public float lineDarkness = 0.25f;

    void Start()
    {
        RawImage img = GetComponent<RawImage>();
        img.raycastTarget = false; // so buttons still work

        Texture2D tex = new Texture2D(1, lineSpacing, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Repeat;

        for (int y = 0; y < lineSpacing; y++)
        {
            float a = (y == 0) ? lineDarkness : 0f;
            tex.SetPixel(0, y, new Color(0f, 0f, 0f, a));
        }
        tex.Apply();

        img.texture = tex;
        img.color = Color.white;

        RectTransform rt = (RectTransform)transform;
        img.uvRect = new Rect(0f, 0f, 1f, rt.rect.height / lineSpacing);
    }
}