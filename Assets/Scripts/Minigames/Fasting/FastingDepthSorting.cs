using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrossTheLine.Minigames
{
    public sealed partial class FastingTopDownGame
    {
        readonly List<(SortingGroup group, float y, int sequence)> depthOrder = new();
        SortingGroup playerDepth;

        static SortingGroup DepthGroup(Transform root)
        {
            if (!root.TryGetComponent(out SortingGroup group))
                group = root.gameObject.AddComponent<SortingGroup>();
            return group;
        }

        void LateUpdate()
        {
            SyncPrayerAudio(Time.unscaledDeltaTime);
            if (!player) return;
            if (!playerDepth) playerDepth = DepthGroup(player);

            depthOrder.Clear();
            depthOrder.Add((playerDepth, player.position.y, 0));
            if (entities != null)
                foreach (var entity in entities)
                    if (entity && entity.gameObject.activeInHierarchy)
                        depthOrder.Add((DepthGroup(entity.transform), entity.transform.position.y, depthOrder.Count));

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
