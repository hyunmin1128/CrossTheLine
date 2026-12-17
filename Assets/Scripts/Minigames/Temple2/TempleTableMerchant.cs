using UnityEngine;

namespace CrossTheLine.Minigames.Temple2
{
    public sealed class TempleTableMerchant : MonoBehaviour
    {
        public SpriteRenderer artwork;
        public Sprite[] idleFrames, walkFrames;
        public float[] walkFrameSeconds;
        [Min(.02f)] public float idleFrameSeconds = .18f;
        [Min(1)] public float escapeSpeed = 72;
        [Min(0)] public float startledSeconds = .24f;
        [Min(0)] public float startledHop = 5;

        public bool HasExited { get; private set; }
        public bool IsEscaping { get; private set; }

        Vector2 position, destination;
        float animationTime, startledTime;

        public void Initialize(Vector2 start, Vector2 exit)
        {
            position = start;
            destination = exit;
            transform.position = start;
            ShowIdle();
        }

        public void Flee()
        {
            if (IsEscaping || HasExited) return;
            IsEscaping = true;
            animationTime = 0;
            startledTime = startledSeconds;
        }

        public void Advance(float dt)
        {
            if (HasExited) return;
            animationTime += dt;

            if (!IsEscaping)
            {
                ShowIdle();
                return;
            }

            if (startledTime > 0)
            {
                startledTime = Mathf.Max(0, startledTime - dt);
                float progress = Mathf.InverseLerp(startledSeconds, 0, startledTime);
                ShowSprite(idleFrames[0], Mathf.Sin(progress * Mathf.PI) * startledHop);
                if (startledTime <= 0) animationTime = 0;
                return;
            }

            Vector2 direction = destination - position;
            if (Mathf.Abs(direction.x) > .01f) artwork.flipX = direction.x < 0;
            position = Vector2.MoveTowards(position, destination, escapeSpeed * dt);
            transform.position = new Vector3(Mathf.Round(position.x), Mathf.Round(position.y), 0);
            if (walkFrames != null && walkFrames.Length > 0)
            {
                int frame = WalkFrame();
                ShowSprite(walkFrames[frame], 0);
            }
            else ShowIdle();

            if ((destination - position).sqrMagnitude < .01f)
            {
                HasExited = true;
                gameObject.SetActive(false);
            }
        }

        int WalkFrame()
        {
            float total = 0;
            for (int i = 0; i < walkFrames.Length; i++) total += FrameDuration(i);
            float phase = Mathf.Repeat(animationTime, total);
            int frame = 0;
            while (frame < walkFrames.Length - 1 && phase >= FrameDuration(frame))
                phase -= FrameDuration(frame++);
            return frame;
        }

        float FrameDuration(int index) => walkFrameSeconds != null && index < walkFrameSeconds.Length
            ? Mathf.Max(.02f, walkFrameSeconds[index]) : .12f;

        void ShowIdle()
        {
            if (idleFrames == null || idleFrames.Length == 0) return;
            int frame = Mathf.FloorToInt(animationTime / Mathf.Max(.02f, idleFrameSeconds)) % idleFrames.Length;
            ShowSprite(idleFrames[frame], 0);
        }

        void ShowSprite(Sprite sprite, float lift)
        {
            if (!sprite) return;
            artwork.sprite = sprite;
            float scale = sprite.pixelsPerUnit;
            artwork.transform.localScale = Vector3.one * scale;
            Bounds bounds = sprite.bounds;
            float center = artwork.flipX ? -bounds.center.x : bounds.center.x;
            artwork.transform.localPosition = new Vector3(Mathf.Round(-center * scale),
                Mathf.Round(-bounds.min.y * scale + lift), 0);
            artwork.sortingOrder = -Mathf.RoundToInt(position.y) * 4 + 2;
        }
    }
}
