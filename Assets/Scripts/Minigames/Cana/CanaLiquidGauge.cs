using UnityEngine;

namespace CrossTheLine.Cana
{
    [DefaultExecutionOrder(200)]
    public sealed class CanaLiquidGauge : MonoBehaviour
    {
        public CanaPlayer player;
        public SpriteRenderer gauge;
        public Sprite[] water, wine, bigWater, bigWine;
        public int rowsPerUnit = 3;
        [Min(0)] public int heightAbovePlayerPixels = 34;

        private void LateUpdate()
        {
            gauge.enabled = !player.InfiniteWine && player.LiquidAmount > 0;
            if (!gauge.enabled) return;
            bool large = player.bottleTier == BottleTier.BigJar;
            bool converted = player.Contents == DrinkContents.Wine;
            var frames = large ? (converted ? bigWine : bigWater) : (converted ? wine : water);
            int index = Mathf.Clamp(Mathf.FloorToInt(player.LiquidAmount * rowsPerUnit + 0.0001f), 0, frames.Length - 1);
            var frame = frames[index];
            gauge.sprite = frame;
            float ppu = frame.pixelsPerUnit;
            var playerPosition = player.transform.position;
            var body = player.inventory && player.inventory.effects
                ? player.inventory.effects.FootPosition.x
                : playerPosition.x;
            // Snap the body center first. Rounding an odd-width bar's half-pixel edge
            // directly would alternate between skipping and repeating a column.
            int left = Mathf.RoundToInt(body * ppu) - Mathf.FloorToInt(frame.rect.width * .5f);
            int bottom = Mathf.RoundToInt(playerPosition.y * ppu) + heightAbovePlayerPixels;
            Vector2 origin = (new Vector2(left, bottom) + frame.pivot) / ppu;
            transform.position = new Vector3(origin.x, origin.y, playerPosition.z);
        }
    }
}
