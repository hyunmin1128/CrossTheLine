using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CrossTheLine
{
    // Subdivide the actual font atlas quads, so fragments retain the chosen font's shape.
    // Every pose depends only on progress: scrubbing and Replay produce the same result.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class NativityNameFragments : UnityEngine.UI.MaskableGraphic
    {
        TMP_Text source;
        float progress, distance;
        Color tint;
        public override Texture mainTexture => source && source.fontSharedMaterial
            ? source.fontSharedMaterial.GetTexture("_MainTex") : Texture2D.whiteTexture;

        public void Show(TMP_Text text, float value, Color color, float spread)
        {
            source = text; progress = value; tint = color; distance = spread;
            raycastTarget = false;
            if (value > 0 && value < 1) source.ForceMeshUpdate();
            SetVerticesDirty();
            SetMaterialDirty();
        }
        static float Noise(int seed)
        {
            uint n = (uint)seed * 747796405u + 2891336453u;
            n = ((n >> (int)((n >> 28) + 4)) ^ n) * 277803737u;
            return ((n >> 22) ^ n) / (float)uint.MaxValue;
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (!source || progress <= 0 || progress >= 1) return;
            var info = source.textInfo;
            var blastCenter = (Vector2)rectTransform.InverseTransformPoint(source.transform.TransformPoint(source.textBounds.center));
            float travel = 1 - Mathf.Pow(1 - progress, 3.5f);
            float flash = 1 - Mathf.Clamp01(progress / .16f);
            Color hot = Color.Lerp(tint, new Color(1f, .96f, .78f), flash);
            const int columns = 9, rows = 12;
            for (int ch = 0; ch < info.characterCount; ch++)
            {
                var character = info.characterInfo[ch];
                if (!character.isVisible) continue;
                var mesh = info.meshInfo[character.materialReferenceIndex];
                int v = character.vertexIndex;
                Vector3 bottomLeft = rectTransform.InverseTransformPoint(source.transform.TransformPoint(mesh.vertices[v]));
                Vector3 topRight = rectTransform.InverseTransformPoint(source.transform.TransformPoint(mesh.vertices[v + 2]));
                Vector2 uvMin = mesh.uvs0[v];
                Vector2 uvMax = mesh.uvs0[v + 2];
                Vector2 cell = (topRight - bottomLeft) / new Vector2(columns, rows);
                for (int y = 0; y < rows; y++) for (int x = 0; x < columns; x++)
                {
                    int seed = 1 + ch * 1000 + y * columns + x;
                    Vector2 start = (Vector2)bottomLeft + Vector2.Scale(new Vector2(x + .5f, y + .5f), cell);
                    float direction = Noise(seed + 71) * Mathf.PI * 2;
                    Vector2 spray = new Vector2(Mathf.Cos(direction), Mathf.Sin(direction));
                    Vector2 outward = ((start - blastCenter).normalized + spray * .95f).normalized;
                    float reach = Mathf.Lerp(.24f, 1.35f, Noise(seed + 173)) * distance;
                    Vector2 center = start + outward * (reach * travel) + Vector2.down * (distance * .35f * progress * progress);
                    float life = Mathf.Lerp(.45f, 1f, Noise(seed + 114));
                    float fade = Mathf.InverseLerp(life * .28f, life, progress);
                    Vector2 half = Vector2.Scale(cell, new Vector2(.5f * Mathf.Lerp(1, 2.4f, flash), .5f)) * Mathf.Lerp(1, .24f, fade);
                    float angle = (Noise(seed + 293) - .5f) * travel * 9;
                    float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
                    Color32 color = new Color(hot.r, hot.g, hot.b, tint.a * (1 - fade));
                    int index = vh.currentVertCount;
                    Add(vh, center, new Vector2(-half.x, -half.y), cos, sin, color, uvMin, uvMax, x / (float)columns, y / (float)rows);
                    Add(vh, center, new Vector2(-half.x, half.y), cos, sin, color, uvMin, uvMax, x / (float)columns, (y + 1f) / rows);
                    Add(vh, center, new Vector2(half.x, half.y), cos, sin, color, uvMin, uvMax, (x + 1f) / columns, (y + 1f) / rows);
                    Add(vh, center, new Vector2(half.x, -half.y), cos, sin, color, uvMin, uvMax, (x + 1f) / columns, y / (float)rows);
                    vh.AddTriangle(index, index + 1, index + 2);
                    vh.AddTriangle(index, index + 2, index + 3);
                }
            }
        }
        static void Add(VertexHelper vh, Vector2 center, Vector2 offset, float cos, float sin, Color32 color, Vector2 uvMin, Vector2 uvMax, float u, float v)
        {
            Vector2 p = center + new Vector2(offset.x * cos - offset.y * sin, offset.x * sin + offset.y * cos);
            vh.AddVert(p, color, new Vector2(Mathf.Lerp(uvMin.x, uvMax.x, u), Mathf.Lerp(uvMin.y, uvMax.y, v)));
        }
    }
}
