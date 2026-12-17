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
        internal int Kind, Role;
        internal bool AbilityUsed;
        internal GameObject Marker;

        public void SetLift(float progress, bool facingLeft, float maxAngle)
        {
            float angle = Mathf.Clamp01(progress) * maxAngle * (facingLeft ? 1 : -1);
            transform.localRotation = Quaternion.Euler(0, 0, angle);
        }

        public void ResetTable()
        {
            Overturned = false;
            transform.localRotation = Quaternion.identity;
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
            transform.localRotation = Quaternion.identity;
            ShowFrame(flipFrames.Length - 1);
        }
    }
}
