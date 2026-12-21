using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrossTheLine.Minigames
{
    public sealed partial class FastingTopDownGame
    {
        readonly List<(SortingGroup group, float y, int sequence)> depthOrder = new();
        SortingGroup playerDepth;
        [Header("Pixel artwork")]
        [SerializeField] bool snapWorldSpriteScale = true;
        readonly List<SpriteRenderer> pixelRenderers = new();
        readonly List<(Transform transform, Vector3 scale, Vector3 position)> pixelRestore = new();
        readonly HashSet<Transform> pixelProcessed = new();

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += SnapArtworkForCamera;
            RenderPipelineManager.endCameraRendering += RestoreArtworkAfterCamera;
        }

        void UnsubscribeArtworkRendering()
        {
            RenderPipelineManager.beginCameraRendering -= SnapArtworkForCamera;
            RenderPipelineManager.endCameraRendering -= RestoreArtworkAfterCamera;
            RestoreArtwork();
        }

        void SnapArtworkForCamera(ScriptableRenderContext context, Camera camera)
        {
            if (!snapWorldSpriteScale || camera != gameCamera || !player) return;
            RestoreArtwork();
            pixelProcessed.Clear();
            var pixelCamera = camera.GetComponent<UnityEngine.Rendering.Universal.PixelPerfectCamera>();
            float pixelsPerUnit = pixelCamera && pixelCamera.enabled ? pixelCamera.assetsPPU : 10f;
            SnapArtworkRoot(player, pixelsPerUnit);
            if (entities != null)
                foreach (var entity in entities)
                    if (entity && entity.gameObject.activeInHierarchy) SnapArtworkRoot(entity.transform, pixelsPerUnit);
            foreach (var hazard in hazards)
                if (hazard && hazard.gameObject.activeInHierarchy && !hazard.IsAuthoredMazeWall)
                    SnapArtworkRoot(hazard.transform, pixelsPerUnit);
        }

        void SnapArtworkRoot(Transform root, float pixelsPerUnit)
        {
            root.GetComponentsInChildren(false, pixelRenderers);
            foreach (var renderer in pixelRenderers)
            {
                if (!renderer || !renderer.enabled || !renderer.sprite) continue;
                var sprite = renderer.sprite;
                if (sprite.rect.width <= 1 || sprite.rect.height <= 1) continue;
                // Water droplets deliberately use half-size artwork.
                if (renderer.name.StartsWith("IllustratedWaterTrail", System.StringComparison.Ordinal)) continue;
                var at = renderer.transform;
                if (!pixelProcessed.Add(at)) continue;
                var scale = at.localScale;
                var worldScale = at.lossyScale;
                // Match the active camera pixel grid.
                float x = Mathf.Abs(worldScale.x) * pixelsPerUnit / sprite.pixelsPerUnit;
                float y = Mathf.Abs(worldScale.y) * pixelsPerUnit / sprite.pixelsPerUnit;
                if (x < .001f || y < .001f) continue;
                float sx = Mathf.Max(1, Mathf.Round(x)) / x;
                float sy = Mathf.Max(1, Mathf.Round(y)) / y;
                if (Mathf.Abs(sx-1) < .001f && Mathf.Abs(sy-1) < .001f) continue;
                pixelRestore.Add((at, scale, at.localPosition));
                Vector3 center = renderer.bounds.center;
                at.localScale = new Vector3(scale.x*sx, scale.y*sy, scale.z);
                at.position += center-renderer.bounds.center;
            }
        }

        void RestoreArtworkAfterCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera == gameCamera) RestoreArtwork();
        }

        void RestoreArtwork()
        {
            for (int i = pixelRestore.Count-1; i >= 0; i--)
            {
                var saved = pixelRestore[i];
                if (!saved.transform) continue;
                saved.transform.localScale = saved.scale;
                saved.transform.localPosition = saved.position;
            }
            pixelRestore.Clear();
        }

        static SortingGroup DepthGroup(Transform root)
        {
            if (!root.TryGetComponent(out SortingGroup group))
                group = root.gameObject.AddComponent<SortingGroup>();
            return group;
        }

        void LateUpdate()
        {
            SyncPrayerAudio(Time.unscaledDeltaTime);
            SyncStageAudioMix(Time.unscaledDeltaTime);
            if (!player) return;
            if (!playerDepth) playerDepth = DepthGroup(player);

            depthOrder.Clear();
            depthOrder.Add((playerDepth, player.position.y, 0));
            if (entities != null)
                foreach (var entity in entities)
                    if (entity && entity.gameObject.activeInHierarchy)
                    {
                        var group = DepthGroup(entity.transform);
                        if (entity.stage == 0 && entity.kind == FastingTopDownEntity.Kind.Water)
                            group.sortingOrder = -1;
                        else
                            depthOrder.Add((group, entity.transform.position.y, depthOrder.Count));
                    }

            foreach (var hazard in hazards)
                if (hazard && hazard.gameObject.activeInHierarchy)
                    depthOrder.Add((DepthGroup(hazard.transform), hazard.transform.position.y, depthOrder.Count));

            depthOrder.Sort((a, b) =>
            {
                int comparison = b.y.CompareTo(a.y);
                return comparison != 0 ? comparison : b.sequence.CompareTo(a.sequence);
            });

            for (int i = 0; i < depthOrder.Count; i++)
                depthOrder[i].group.sortingOrder = 2 * i;

            if (carryingBat) DepthGroup(carryingBat.transform).sortingOrder = playerDepth.sortingOrder + 1;
        }
    }
}
