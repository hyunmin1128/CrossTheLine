using System;
using System.Globalization;
using TMPro;
using UnityEngine;

namespace CrossTheLine.Cana
{
    public sealed class CanaResultsScreen : MonoBehaviour
    {
        [Serializable]
        public sealed class IdlePortrait
        {
            public RuntimeAnimatorController controller;
            public Sprite[] frames;
            public float[] starts;
            public float duration;
        }

        public TMP_Text heading, values, guestCaption, prompt;
        public UnityEngine.UI.RawImage portrait;
        public UnityEngine.UI.Image goldCoin;
        public IdlePortrait[] idlePortraits;
        [Min(1)] public int portraitPixelScale = 2;
        [Min(.01f)] public float portraitAnimationSpeed = .5f;

        IdlePortrait idle;
        Sprite fallback;
        float animationStarted;
        bool flipX;

        internal void Show(CanaRunStats stats, CanaRunStats.MissedGuest guest, bool preview)
        {
            var time = TimeSpan.FromSeconds(Math.Floor(stats.Seconds));
            string formattedTime = $"{(int)time.TotalHours:00}:{time.Minutes:00}:{time.Seconds:00}";
            heading.text = preview ? "Run Results (Preview)" : "Run Results";
            values.text = $"{stats.GoldEarned.ToString("N0", CultureInfo.InvariantCulture)}\n{stats.Servings:N0}\n{stats.Missed:N0}\n" +
                $"{stats.Dashes:N0}\n{stats.Teleports:N0}\n{stats.GameOvers:N0}\n{formattedTime}";
            guestCaption.text = guest.Count == 0 ? "None" : $"{GuestName(guest.Kind)}\n{guest.Count} missed";
            prompt.text = "Space to continue";
            idle = guest.Idle && idlePortraits != null
                ? Array.Find(idlePortraits, pose => pose != null && pose.controller == guest.Idle)
                : null;
            fallback = guest.Sprite;
            flipX = guest.FlipX;
            animationStarted = Time.unscaledTime;

            gameObject.SetActive(true);
            PositionCoin();
            UpdatePortrait();
        }

        void LateUpdate() => UpdatePortrait();

        void PositionCoin()
        {
            if (!goldCoin) return;
            values.ForceMeshUpdate();
            if (values.textInfo.characterCount == 0) return;
            var firstDigit = values.textInfo.characterInfo[0];
            float x = firstDigit.bottomLeft.x - goldCoin.rectTransform.rect.width * .5f - 3;
            float y = (firstDigit.bottomLeft.y + firstDigit.topRight.y) * .5f;
            goldCoin.rectTransform.localPosition = new Vector3(Mathf.Round(x), Mathf.Round(y), 0);
        }

        void UpdatePortrait()
        {
            var sprite = fallback;
            if (idle != null && idle.duration > 0 && idle.frames.Length > 0)
            {
                float time = Mathf.Repeat((Time.unscaledTime - animationStarted) * portraitAnimationSpeed, idle.duration);
                int frame = 0;
                while (frame + 1 < idle.starts.Length && time >= idle.starts[frame + 1]) frame++;
                sprite = idle.frames[frame];
            }
            portrait.enabled = sprite;
            if (!sprite) return;

            var texture = sprite.texture;
            var rect = sprite.rect;
            portrait.texture = texture;
            portrait.rectTransform.sizeDelta = rect.size * portraitPixelScale;
            portrait.uvRect = new Rect((flipX ? rect.xMax : rect.xMin) / texture.width, rect.yMin / texture.height,
                (flipX ? -rect.width : rect.width) / texture.width, rect.height / texture.height);
        }

        static string GuestName(CanaCustomerKind kind) => kind switch
        {
            CanaCustomerKind.Glutton => "Big Eater",
            CanaCustomerKind.Impatient => "Impatient Guest",
            CanaCustomerKind.Group => "Group Guest",
            CanaCustomerKind.Troublemaker => "Troublemaker",
            _ => "Regular Guest"
        };
    }
}
