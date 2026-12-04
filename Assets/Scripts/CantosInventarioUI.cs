using UnityEngine;
using UnityEngine.UI;

public class CantosInventarioUI : MaskableGraphic
{
    protected override void OnRectTransformDimensionsChange()
    {
        base.OnRectTransformDimensionsChange();
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = rectTransform.rect;
        Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Vector2 min = RectTransformUtility.WorldToScreenPoint(cam, rectTransform.TransformPoint(rect.min));
        Vector2 max = RectTransformUtility.WorldToScreenPoint(cam, rectTransform.TransformPoint(rect.max));
        float scale = canvas.scaleFactor;
        int inset = Mathf.Max(1, Mathf.RoundToInt(4 * scale));
        int length = Mathf.Max(2, Mathf.RoundToInt(12 * scale));
        int stroke = Mathf.Clamp(Mathf.RoundToInt(3 * scale), 1, length - 1);

        for (int x = 0; x < 2; x++)
        for (int y = 0; y < 2; y++)
        {
            int dx = 1 - 2 * x;
            int dy = 1 - 2 * y;
            int px = Mathf.RoundToInt(x == 0 ? min.x : max.x) + dx * inset;
            int py = Mathf.RoundToInt(y == 0 ? min.y : max.y) + dy * inset;
            Bar(mesh, cam, px, py, px + dx * length, py + dy * stroke);
            Bar(mesh, cam, px, py + dy * stroke, px + dx * stroke, py + dy * length);
        }
    }

    private void Bar(VertexHelper mesh, Camera cam, int x1, int y1, int x2, int y2)
    {
        Vector2 min = new Vector2(Mathf.Min(x1, x2), Mathf.Min(y1, y2));
        Vector2 max = new Vector2(Mathf.Max(x1, x2), Mathf.Max(y1, y2));
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, min, cam, out Vector2 a);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, max, cam, out Vector2 b);
        int i = mesh.currentVertCount;
        mesh.AddVert(a, color, Vector2.zero);
        mesh.AddVert(new Vector2(a.x, b.y), color, Vector2.zero);
        mesh.AddVert(b, color, Vector2.zero);
        mesh.AddVert(new Vector2(b.x, a.y), color, Vector2.zero);
        mesh.AddTriangle(i, i + 1, i + 2);
        mesh.AddTriangle(i, i + 2, i + 3);
    }
}
