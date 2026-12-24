using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public sealed class PixelAlignedDialoguePanel : BaseMeshEffect
{
    Vector2 lastViewportSize;

    void LateUpdate()
    {
        var canvas = graphic.canvas;
        if (!canvas) return;
        Vector2 size = canvas.rootCanvas.pixelRect.size;
        if (size == lastViewportSize) return;
        lastViewportSize = size;
        graphic.SetVerticesDirty();
    }

    public static Rect GetAspectRect(Image image)
    {
        Rect rect = image.GetPixelAdjustedRect();
        Vector2 source = image.sprite.rect.size;
        if (!image.preserveAspect) return rect;

        Vector2 size = source * Mathf.Min(rect.width / source.x, rect.height / source.y);
        return new Rect(rect.min + (rect.size - size) * image.rectTransform.pivot, size);
    }

    public Rect GetArtworkRect()
    {
        var image = (Image)graphic;
        Rect art = GetAspectRect(image);
        var canvas = image.canvas;
        if (!canvas || canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay) return art;

        Transform panel = image.rectTransform;
        Vector2 screenMin = RectTransformUtility.WorldToScreenPoint(null, panel.TransformPoint(art.min));
        Vector2 screenMax = RectTransformUtility.WorldToScreenPoint(null, panel.TransformPoint(art.max));
        Vector2 source = image.sprite.rect.size;
        Vector2 size = screenMax - screenMin;
        if (size.x <= 0 || size.y <= 0) return art;

        Rect viewport = canvas.rootCanvas.pixelRect;
        int maxScale = Mathf.FloorToInt(Mathf.Min(viewport.width / source.x, viewport.height / source.y));
        if (maxScale < 1) return art;

        int scale = Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(size.x / source.x, size.y / source.y)), 1, maxScale);
        Vector2 snappedSize = source * scale;
        Vector2 anchor = screenMin + size * image.rectTransform.pivot;
        Vector2 min = anchor - snappedSize * image.rectTransform.pivot;
        min.x = Mathf.Clamp(Mathf.Round(min.x), viewport.xMin, viewport.xMax - snappedSize.x);
        min.y = Mathf.Clamp(Mathf.Round(min.y), viewport.yMin, viewport.yMax - snappedSize.y);

        RectTransformUtility.ScreenPointToLocalPointInRectangle(image.rectTransform, min, null, out Vector2 localMin);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(image.rectTransform, min + snappedSize, null, out Vector2 localMax);
        return Rect.MinMaxRect(localMin.x, localMin.y, localMax.x, localMax.y);
    }

    public override void ModifyMesh(VertexHelper vertices)
    {
        var image = (Image)graphic;
        if (!IsActive() || !image.sprite || image.type != Image.Type.Simple || vertices.currentVertCount == 0) return;
        Rect before = GetAspectRect(image);
        if (before.width <= 0 || before.height <= 0) return;
        Rect after = GetArtworkRect();
        var vertex = new UIVertex();
        for (int i = 0; i < vertices.currentVertCount; i++)
        {
            vertices.PopulateUIVertex(ref vertex, i);
            vertex.position.x = after.xMin + (vertex.position.x - before.xMin) * after.width / before.width;
            vertex.position.y = after.yMin + (vertex.position.y - before.yMin) * after.height / before.height;
            vertices.SetUIVertex(vertex, i);
        }
    }
}
