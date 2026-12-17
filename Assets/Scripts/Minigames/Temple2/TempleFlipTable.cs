using System.Collections.Generic;
using UnityEngine;

namespace CrossTheLine.Minigames.Temple2
{
    public sealed class TempleFlipTable : MonoBehaviour
    {
        public SpriteRenderer artwork;
        public Sprite[] flipFrames;
        public bool Overturned { get; private set; }
        internal readonly List<SpriteRenderer> Money = new();
        internal TempleTableMerchant Merchant;

        public void ResetTable()
        {
            Overturned = false;
            artwork.flipX = false;
            ShowFrame(0);
        }

        public void ShowFrame(int frame)
        {
            if (flipFrames != null && flipFrames.Length > 0)
                artwork.sprite = flipFrames[Mathf.Clamp(frame, 0, flipFrames.Length - 1)];
        }

        public void FinishFlip()
        {
            Overturned = true;
            ShowFrame(flipFrames.Length - 1);
        }
    }
}
