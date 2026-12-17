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
        [Tooltip("Enable when the authored walk frames face left by default.")]
        public bool walkFacesLeft;

        public bool HasExited { get; private set; }
        public bool IsEscaping { get; private set; }
        public bool IsGuarding { get; private set; }

        Vector2 position, destination, rallyTarget;
        bool rallying, facingLeft, walking;
        float idleTime, walkTime, startledTime;
        bool bracing, leaveAfterRally;
        System.Action rallyArrival;
        float braceStrength;
        public Sprite[] braceFrames;

        public void Initialize(Vector2 start, Vector2 exit)
        {
            position = start;
            destination = exit;
            transform.position = start;
            idleTime = idleFrames != null && idleFrames.Length > 0
                ? Random.Range(0, idleFrames.Length) * Mathf.Max(.02f, idleFrameSeconds) : 0;
            walkTime = 0;
            facingLeft = false;
            walking = false;
            ShowIdle(0);
        }

        public void Reposition(Vector2 target, bool guard = false)
        {
            rallyTarget = target;
            rallying = true;
            IsGuarding = guard;
        }

        public void SetBrace(float progress)
        {
            bracing = progress > 0;
            braceStrength = Mathf.Clamp01(progress);
        }

        public void FleeVia(Vector2 target, System.Action onArrival = null)
        {
            if (IsEscaping || HasExited) return;
            Reposition(target);
            leaveAfterRally = true;
            rallyArrival = onArrival;
        }

        public void Flee()
        {
            if (IsEscaping || HasExited) return;
            IsEscaping = true;
            bracing = false;
            leaveAfterRally = false;
            artwork.transform.localRotation = Quaternion.identity;
            IsGuarding = false;
            rallying = false;
            walking = false;
            walkTime = 0;
            startledTime = startledSeconds;
        }

        public void Advance(float dt)
        {
            if (HasExited) return;

            if (!IsEscaping)
            {
                if (!rallying)
                    ShowIdle(dt);
                else
                {
                    MoveAndWalk(rallyTarget, escapeSpeed * .65f, dt);
                    rallying = (rallyTarget - position).sqrMagnitude > .01f;
                    if (!rallying && leaveAfterRally)
                    {
                        var arrival = rallyArrival;
                        rallyArrival = null;
                        arrival?.Invoke();
                        Flee();
                    }
                }
                return;
            }

            if (startledTime > 0)
            {
                float pause = Mathf.Min(dt, startledTime);
                startledTime -= pause;
                ShowIdle(pause);
                dt -= pause;
                if (dt <= 0) return;
            }

            MoveAndWalk(destination, escapeSpeed, dt);

            if ((destination - position).sqrMagnitude < .01f)
            {
                HasExited = true;
                gameObject.SetActive(false);
            }
        }

        void MoveAndWalk(Vector2 target, float speed, float dt)
        {
            Vector2 direction = target - position;
            if (Mathf.Abs(direction.x) > .01f) facingLeft = direction.x < 0;
            position = Vector2.MoveTowards(position, target, speed * dt);
            transform.position = new Vector3(Mathf.Round(position.x), Mathf.Round(position.y), 0);

            if (walkFrames == null || walkFrames.Length == 0)
            {
                ShowIdle(dt);
                return;
            }

            if (!walking) walkTime = 0;
            walking = true;
            artwork.transform.localRotation = Quaternion.identity;
            walkTime += dt;
            artwork.flipX = facingLeft != walkFacesLeft;
            ShowSprite(walkFrames[WalkFrame()], walkFrames[0]);
        }

        int WalkFrame()
        {
            float total = 0;
            for (int i = 0; i < walkFrames.Length; i++) total += FrameDuration(i);
            float phase = Mathf.Repeat(walkTime, total);
            int frame = 0;
            while (frame < walkFrames.Length - 1 && phase >= FrameDuration(frame))
                phase -= FrameDuration(frame++);
            return frame;
        }

        float FrameDuration(int index) => walkFrameSeconds != null && index < walkFrameSeconds.Length
            ? Mathf.Max(.02f, walkFrameSeconds[index]) : .12f;

        void ShowIdle(float dt)
        {
            walking = false;
            if (idleFrames == null || idleFrames.Length == 0) return;
            float duration = Mathf.Max(.02f, idleFrameSeconds);
            idleTime = Mathf.Repeat(idleTime + dt, duration * idleFrames.Length);
            int frame = Mathf.Min(idleFrames.Length - 1, Mathf.FloorToInt(idleTime / duration));
            artwork.flipX = facingLeft;
            if (bracing && braceFrames != null && braceFrames.Length > 0)
            {
                int pose = Mathf.FloorToInt(idleTime / duration) % braceFrames.Length;
                ShowSprite(braceFrames[pose], braceFrames[0]);
            }
            else ShowSprite(idleFrames[frame], idleFrames[0]);
            artwork.transform.localRotation = Quaternion.Euler(0, 0, bracing ? (facingLeft ? -1 : 1) * Mathf.Lerp(3, 9, braceStrength) : 0);
        }

        void ShowSprite(Sprite sprite, Sprite referenceFrame)
        {
            if (!sprite) return;
            artwork.sprite = sprite;
            float scale = sprite.pixelsPerUnit;
            artwork.transform.localScale = Vector3.one * scale;
            // Keep the clip's original canvas anchored; changing the anchor each frame causes jitter.
            Bounds bounds = referenceFrame ? referenceFrame.bounds : sprite.bounds;
            float center = artwork.flipX ? -bounds.center.x : bounds.center.x;
            artwork.transform.localPosition = new Vector3(Mathf.Round(-center * scale),
                Mathf.Round(-bounds.min.y * scale), 0);
            artwork.sortingOrder = -Mathf.RoundToInt(position.y) * 4 + 2;
        }
    }
}