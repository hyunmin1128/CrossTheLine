using UnityEngine;

sealed class SpriteDialogueOutline
{
    public static readonly Color32 DefaultColor = new(242, 216, 165, 255);
    static readonly int MainTexture = Shader.PropertyToID("_MainTex");
    static readonly int SpriteUV = Shader.PropertyToID("_SpriteUV");
    static readonly int OutlineColor = Shader.PropertyToID("_OutlineColor");
    readonly MeshRenderer renderer;
    readonly Mesh mesh;
    readonly Material material;
    readonly Vector3[] vertices = new Vector3[4];
    readonly Vector2[] uvs = new Vector2[4];
    Sprite lastSprite;
    bool lastFlipX, lastFlipY;

    public SpriteDialogueOutline(Transform parent, Color color)
    {
        var shader = Resources.Load<Shader>("Dialogue/SpeakerOutline");
        if (!shader) return;

        var outline = new GameObject("Dialogue Speaker Outline", typeof(MeshFilter), typeof(MeshRenderer));
        outline.transform.SetParent(parent, false);
        material = new Material(shader);
        material.SetColor(OutlineColor, color);
        mesh = new Mesh { name = "One-pixel speaker outline" };
        mesh.MarkDynamic();
        outline.GetComponent<MeshFilter>().sharedMesh = mesh;
        renderer = outline.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.enabled = false;
    }

    public void Hide()
    {
        if (renderer) renderer.enabled = false;
    }

    public void Show(SpriteRenderer actor)
    {
        if (!renderer) return;
        if (!actor || !actor.sprite || !actor.enabled || !actor.gameObject.activeInHierarchy)
        {
            Hide();
            return;
        }

        if (renderer.transform.parent != actor.transform)
            renderer.transform.SetParent(actor.transform, false);
        renderer.sortingLayerID = actor.sortingLayerID;
        renderer.sortingOrder = actor.sortingOrder - 1;
        if (actor.sprite != lastSprite || actor.flipX != lastFlipX || actor.flipY != lastFlipY)
            DrawFrame(actor.sprite, actor.flipX, actor.flipY);
        renderer.enabled = true;
    }

    void DrawFrame(Sprite sprite, bool flipX, bool flipY)
    {
        var texture = sprite.texture;
        Rect rect = sprite.textureRect;
        Vector2 pixel = new(1f / texture.width, 1f / texture.height);
        Vector2 uvMin = Vector2.Scale(rect.min, pixel);
        Vector2 uvMax = Vector2.Scale(rect.max, pixel);
        material.SetTexture(MainTexture, texture);
        material.SetVector(SpriteUV, new Vector4(uvMin.x, uvMin.y, uvMax.x, uvMax.y));

        Vector2 min = (sprite.textureRectOffset - sprite.pivot - Vector2.one) / sprite.pixelsPerUnit;
        Vector2 max = min + (rect.size + Vector2.one * 2) / sprite.pixelsPerUnit;
        float x0 = flipX ? -max.x : min.x;
        float x1 = flipX ? -min.x : max.x;
        float y0 = flipY ? -max.y : min.y;
        float y1 = flipY ? -min.y : max.y;
        float u0 = flipX ? uvMax.x + pixel.x : uvMin.x - pixel.x;
        float u1 = flipX ? uvMin.x - pixel.x : uvMax.x + pixel.x;
        float v0 = flipY ? uvMax.y + pixel.y : uvMin.y - pixel.y;
        float v1 = flipY ? uvMin.y - pixel.y : uvMax.y + pixel.y;
        vertices[0] = new Vector3(x0, y0);
        vertices[1] = new Vector3(x0, y1);
        vertices[2] = new Vector3(x1, y1);
        vertices[3] = new Vector3(x1, y0);
        uvs[0] = new Vector2(u0, v0);
        uvs[1] = new Vector2(u0, v1);
        uvs[2] = new Vector2(u1, v1);
        uvs[3] = new Vector2(u1, v0);
        mesh.vertices = vertices;
        mesh.uv = uvs;
        if (!lastSprite) mesh.SetIndices(new[] { 0, 1, 2, 0, 2, 3 }, MeshTopology.Triangles, 0);
        mesh.RecalculateBounds();
        lastSprite = sprite;
        lastFlipX = flipX;
        lastFlipY = flipY;
    }

    public void Dispose()
    {
        if (renderer) Object.Destroy(renderer.gameObject);
        if (mesh) Object.Destroy(mesh);
        if (material) Object.Destroy(material);
    }
}
