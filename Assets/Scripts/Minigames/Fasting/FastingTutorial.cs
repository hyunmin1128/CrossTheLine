using TMPro;
using UnityEngine;

namespace CrossTheLine.Minigames
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class FastingTutorial : UnityEngine.UI.MaskableGraphic
    {
        [SerializeField] RectTransform waterskin, prayerGauge;
        [SerializeField] TextMeshProUGUI instructions;
        [SerializeField, TextArea] string movementText = "Use WASD to move.";
        [SerializeField, TextArea] string waterText = "Press E to drink water and restore health.\nRefill your waterskin at an oasis.";
        [SerializeField, TextArea] string prayerText = "Hold the Space bar to pray.\nPrayer is more effective during Fever Time.";
        [SerializeField] Color outline = new Color32(255, 226, 152, 255);

        const int StepCount = 3;
        const float BorderWidth = 2f;
        FastingTopDownGame game;
        Rect hole;
        Rect layoutArea;
        float radius;
        bool shown, layoutDirty;
        int step;

        public bool TryOpen(FastingTopDownGame owner)
        {
            if (shown || !waterskin || !prayerGauge || !instructions || !owner.heading || !owner.gameCamera || !owner.playerBody)
                return false;

            shown = true;
            step = 0;
            game = owner;
            instructions.font = owner.heading.font;
            instructions.fontSharedMaterial = owner.heading.fontSharedMaterial;
            instructions.fontSize = owner.heading.fontSize;
            instructions.fontStyle = owner.heading.fontStyle;
            gameObject.SetActive(true);
            UpdateStep();
            return true;
        }

        public bool AdvanceStep()
        {
            if (++step < StepCount)
            {
                UpdateStep();
                return false;
            }
            gameObject.SetActive(false);
            return true;
        }

        void UpdateStep()
        {
            string text = step == 0 ? movementText : step == 1 ? waterText : prayerText;
            instructions.text = text + "\n<color=#FFE298>Press E, Space, or Enter to continue</color>";
            layoutDirty = true;
            UpdateLayout();
        }

        void LateUpdate()
        {
            if (game) UpdateLayout();
        }

        void UpdateLayout()
        {
            Rect area = rectTransform.rect;
            if (area.width < 40 || area.height < 40) return;
            Rect target = TargetBounds();
            Vector2 extents = target.size * .5f;
            if (step < 2) extents = Vector2.one * (extents.magnitude + 8f);
            else extents += new Vector2(9f, 8f);
            Rect updated = new Rect(target.center - extents, extents * 2f);
            if (!layoutDirty && layoutArea == area && hole == updated) return;
            layoutDirty = false;
            layoutArea = area;
            hole = updated;
            radius = step < 2 ? extents.x : Mathf.Min(extents.y, 10f);
            SetVerticesDirty();

            const float margin = 12f;
            float width = Mathf.Min(460f, area.width - 2f * margin);
            float height = instructions.GetPreferredValues(instructions.text, width, Mathf.Infinity).y + 2f;
            float x = Mathf.Clamp(hole.center.x, area.xMin + width * .5f + margin, area.xMax - width * .5f - margin);
            float y = Mathf.Min(hole.yMax + 14f, area.yMax - height - margin);
            var label = instructions.rectTransform;
            label.sizeDelta = new Vector2(width, height);
            label.localPosition = new Vector3(x, y, 0);
        }

        Rect TargetBounds()
        {
            if (step == 0)
            {
                Bounds body = game.playerBody.bounds;
                return ToLocalRect(game.gameCamera.WorldToScreenPoint(body.min), game.gameCamera.WorldToScreenPoint(body.max));
            }

            var target = step == 1 ? waterskin : prayerGauge;
            return ToLocalRect(RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(target.rect.min)),
                RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(target.rect.max)));
        }

        Rect ToLocalRect(Vector2 min, Vector2 max)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, min, null, out Vector2 lower);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, max, null, out Vector2 upper);
            return Rect.MinMaxRect(lower.x, lower.y, upper.x, upper.y);
        }

        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear();
            if (radius <= 0) return;

            Rect area = rectTransform.rect;
            Rect outer = new Rect(hole.position - Vector2.one * BorderWidth, hole.size + Vector2.one * (2f * BorderWidth));
            float bottom = Mathf.Clamp(outer.yMin, area.yMin, area.yMax);
            float top = Mathf.Clamp(outer.yMax, area.yMin, area.yMax);
            AddBand(mesh, area.yMin, bottom, area.xMin, area.xMin, area.xMax, area.xMax, color);
            AddBand(mesh, top, area.yMax, area.xMin, area.xMin, area.xMax, area.xMax, color);

            DrawOutside(mesh, area, outer, radius + BorderWidth, bottom, top);
            DrawOutline(mesh);
        }

        void DrawOutside(UnityEngine.UI.VertexHelper mesh, Rect area, Rect outer, float outerRadius, float bottom, float top)
        {
            const int strips = 48;
            for (int i = 0; i < strips; i++)
            {
                float low = Mathf.Lerp(bottom, top, i / (float)strips);
                float high = Mathf.Lerp(bottom, top, (i + 1f) / strips);
                float lowWidth = EdgeHalfWidth(outer, outerRadius, low);
                float highWidth = EdgeHalfWidth(outer, outerRadius, high);
                float x = outer.center.x;
                AddBand(mesh, low, high, area.xMin, area.xMin,
                    Mathf.Clamp(x - lowWidth, area.xMin, area.xMax), Mathf.Clamp(x - highWidth, area.xMin, area.xMax), color);
                AddBand(mesh, low, high, Mathf.Clamp(x + lowWidth, area.xMin, area.xMax),
                    Mathf.Clamp(x + highWidth, area.xMin, area.xMax), area.xMax, area.xMax, color);
            }
        }

        static float EdgeHalfWidth(Rect bounds, float corner, float y)
        {
            float curveY = Mathf.Max(0f, Mathf.Abs(y - bounds.center.y) - bounds.height * .5f + corner);
            return bounds.width * .5f - corner + Mathf.Sqrt(Mathf.Max(0f, corner * corner - curveY * curveY));
        }

        void DrawOutline(UnityEngine.UI.VertexHelper mesh)
        {
            const int cornerSegments = 12;
            const int pointCount = 4 * (cornerSegments + 1);
            int start = mesh.currentVertCount;
            Vector2 innerExtents = hole.size * .5f - Vector2.one * radius;
            for (int i = 0; i < pointCount; i++)
            {
                int quadrant = i / (cornerSegments + 1);
                float angle = (quadrant + i % (cornerSegments + 1) / (float)cornerSegments) * (Mathf.PI * .5f);
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 corner = hole.center + Vector2.Scale(innerExtents,
                    new Vector2(quadrant == 0 || quadrant == 3 ? 1 : -1, quadrant < 2 ? 1 : -1));
                mesh.AddVert(corner + direction * radius, outline, Vector2.zero);
                mesh.AddVert(corner + direction * (radius + BorderWidth), outline, Vector2.zero);
            }
            for (int i = 0; i < pointCount; i++)
            {
                int a = start + i * 2;
                int b = start + ((i + 1) % pointCount) * 2;
                mesh.AddTriangle(a, b, b + 1);
                mesh.AddTriangle(a, b + 1, a + 1);
            }
        }

        static void AddBand(UnityEngine.UI.VertexHelper mesh, float low, float high,
            float lowLeft, float highLeft, float lowRight, float highRight, Color tint)
        {
            if (high <= low) return;
            int i = mesh.currentVertCount;
            mesh.AddVert(new Vector2(lowLeft, low), tint, Vector2.zero);
            mesh.AddVert(new Vector2(highLeft, high), tint, Vector2.zero);
            mesh.AddVert(new Vector2(highRight, high), tint, Vector2.zero);
            mesh.AddVert(new Vector2(lowRight, low), tint, Vector2.zero);
            mesh.AddTriangle(i, i + 1, i + 2);
            mesh.AddTriangle(i, i + 2, i + 3);
        }
    }
}
