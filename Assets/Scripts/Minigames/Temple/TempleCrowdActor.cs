using System.Collections;
using UnityEngine;

namespace CrossTheLine.Minigames.Temple
{
    public sealed class TempleCrowdActor : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Movement
        {
            public Sprite[] frames;
            public float[] frameSeconds;
        }

        public SpriteRenderer artwork;
        int resistance;
        public int Resistance => resistance;
        public float ExitWaitingY => retreatTarget.y;
        public int StartingResistance { get; private set; }
        [SerializeField, Min(.01f)] float flinchSeconds = .12f;
        float exitSpeed, feedback, flinchDirection;
        Material previousHitMaterial;
        bool showingHitFlash;
        float knockbackRemaining;
        Vector2 knockbackStart, knockbackTarget;
        [SerializeField, Min(.01f)] float knockbackSeconds = .085f;
        [SerializeField, Min(.1f)] float entrySpeed = 2.8f;
        [SerializeField, Min(.1f)] float crowdSplitSpeed = 5f;
        [SerializeField, Min(.1f)] float minimumRetreatSpeed = 2.7f;
        [SerializeField, Min(.1f)] float retreatSpeedMultiplier = 1.5f;
        Vector3 artworkRestLocalPosition;
        bool pixelAligned;
        float pixelSize, flapTime;
        Sprite flightSprite;
        Sprite idleSprite;
        Sprite[] idleFrames;
        float idleFrameSeconds, idleElapsed;
        Movement movement;
        float movementSeconds, movementDuration;
        bool showingMovement;
        int releasedDoveHp;
        Vector2 retreatTarget;
        Vector2 arrivalTarget;
        Vector2? arrivalContinuation;
        bool arriving, splittingCrowd;
        float arrivalStanceDelay, arrivalDelay;
        bool doveReleased, relocating;
        bool flyUpOnRelease;
        Sprite fragmentSprite;
        public TempleClearingGame.Role Role { get; private set; }
        public bool IsLeaving => resistance <= 0;
        public bool IsEntering => arriving;
        public bool IsSplittingCrowd => arriving && splittingCrowd;
        internal float NextAbilityAt { get; set; }
        internal bool HasUsedSpecialAbility { get; set; }
        public bool HasTakenPressure { get; private set; }

        public void HoldPosition() => relocating = false;

        public void Setup(TempleClearingGame.Role role, TempleClearingGame.Appearance appearance, int variant, float pixelSize)
        {
            Role = role;
            artworkRestLocalPosition = artwork.transform.localPosition;
            this.pixelSize = pixelSize;
            resistance = StartingResistance = appearance.resistance;
            exitSpeed = appearance.exitSpeed;
            if (appearance.sprites.Length > 0) artwork.sprite = appearance.sprites[variant % appearance.sprites.Length];
            idleSprite = artwork.sprite;
            FitArtwork();
        }

        public void SetIdle(Sprite[] frames, float frameSeconds, int phaseOffset)
        {
            if (frames == null || frames.Length == 0) return;
            idleFrames = frames;
            idleFrameSeconds = Mathf.Max(.02f, frameSeconds);
            idleElapsed = phaseOffset % frames.Length * idleFrameSeconds;
            UpdateIdle(0);
        }

        void UpdateIdle(float dt)
        {
            if (idleFrames == null) return;
            idleElapsed = Mathf.Repeat(idleElapsed + dt, idleFrameSeconds * idleFrames.Length);
            int frame = Mathf.Min(idleFrames.Length - 1, Mathf.FloorToInt(idleElapsed / idleFrameSeconds));
            var sprite = idleFrames[frame];
            if (!sprite || artwork.sprite == sprite) return;
            artwork.sprite = sprite;
            FitArtwork();
        }

        public void SetMovement(Movement clip)
        {
            if (clip?.frames == null || clip.frameSeconds == null ||
                clip.frames.Length == 0 || clip.frames.Length != clip.frameSeconds.Length) return;
            for (int i = 0; i < clip.frames.Length; i++)
            {
                if (!clip.frames[i] || clip.frameSeconds[i] <= 0) return;
                movementDuration += clip.frameSeconds[i];
            }
            movement = clip;
        }

        public void SetDoveFlight(Sprite sprite, int hp, bool flyUp = false)
        {
            flightSprite = sprite;
            flyUpOnRelease = flyUp;
            releasedDoveHp = Mathf.Max(1, hp);
        }

        void FitArtwork()
        {
            if (artwork.sprite)
            {
                var bounds = artwork.sprite.bounds;
                pixelAligned = pixelSize > 0 && artwork.sprite.rect.width <= 32 && artwork.sprite.rect.height <= 32;
                float scale = pixelAligned ? pixelSize * artwork.sprite.pixelsPerUnit : 1.1f / Mathf.Max(bounds.size.x, bounds.size.y);
                artwork.transform.localScale = Vector3.one * scale;
            }
        }

        public void AlignPixels(Vector3 gridOrigin, float pixelSize, bool showFlinch = true)
        {
            Vector3 flinch = showFlinch ? FlinchOffset(pixelSize) : Vector3.zero;
            float lift = doveReleased && (relocating || IsLeaving) ? .24f + Mathf.Sin(flapTime * 18) * .09f : 0;
            if (pixelAligned && showingMovement)
            {
                var rest = movement.frames[0];
                float scale = rest.pixelsPerUnit * pixelSize;
                float centerX = artwork.flipX ? -rest.bounds.center.x : rest.bounds.center.x;
                float x = transform.position.x - centerX * scale;
                float y = transform.position.y - .55f + lift - rest.bounds.min.y * scale;
                artwork.transform.position = new Vector3(
                    gridOrigin.x + Mathf.Round((x - gridOrigin.x) / pixelSize) * pixelSize,
                    gridOrigin.y + Mathf.Round((y - gridOrigin.y) / pixelSize) * pixelSize,
                    transform.position.z) + flinch;
                return;
            }
            if (pixelAligned)
                TempleClearingGame.AlignArtwork(artwork, transform.position, .55f + lift, gridOrigin, pixelSize);
            else
                artwork.transform.localPosition = artworkRestLocalPosition;
            artwork.transform.position += flinch;
        }

        Vector3 FlinchOffset(float pixelSize)
        {
            int pixels = Mathf.CeilToInt(Mathf.Clamp01(feedback / flinchSeconds) * 3);
            return new Vector3(flinchDirection * pixels, pixels > 1 ? 1 : 0, 0) * pixelSize;
        }

        public void EnterCourtyard(Vector2 destination, float stanceDelay = 0, float delay = 0, Vector2? continuation = null, bool crowdSplit = false)
        {
            arrivalTarget = destination;
            arrivalContinuation = continuation;
            arrivalStanceDelay = stanceDelay;
            arrivalDelay = delay;
            splittingCrowd = crowdSplit;
            arriving = true;
        }

        public bool ApplyPressure(Rect playBounds, Vector2 exit, float attackerX, float retreatScale = 1f, float? exitWaitingY = null, int damage = 1)
        {
            if (IsLeaving) return false;
            int remainingResistance = Mathf.Max(0, resistance - Mathf.Max(1, damage));
            bool keepSplitting = IsSplittingCrowd && remainingResistance > 1;
            bool keepEntering = keepSplitting || (arriving && Role == TempleClearingGame.Role.Dove &&
                !doveReleased && flightSprite && remainingResistance > 0);
            if (!keepEntering)
            {
                arriving = false;
                arrivalContinuation = null;
                arrivalStanceDelay = arrivalDelay = 0;
            }
            HasTakenPressure = true;
            resistance = remainingResistance;
            feedback = flinchSeconds;
            flinchDirection = transform.position.x < attackerX ? -1 : 1;
            if (Role == TempleClearingGame.Role.Dove && !doveReleased && flightSprite)
            {
                if (resistance > 0) return true;
                doveReleased = true;
                resistance = releasedDoveHp;
                StartCoroutine(BreakCage(artwork.bounds.center, artwork.bounds.size.x));
                artwork.sprite = idleSprite = flightSprite;
                FitArtwork();
                if (flyUpOnRelease)
                {
                    retreatTarget = new Vector2(Mathf.Clamp(transform.position.x, playBounds.xMin + .65f, playBounds.xMax - .65f),
                        playBounds.yMax - .45f);
                    relocating = true;
                    return true;
                }
            }
            if (keepSplitting) return true;
            if (IsLeaving) relocating = false;
            else if (resistance == 1) HeadForExit(playBounds, exit, exitWaitingY);
            else StartRetreat(playBounds, retreatScale);
            return true;
        }

        void HeadForExit(Rect bounds, Vector2 exit, float? waitingY)
        {
            float inward = exit.x < bounds.center.x ? 1 : -1;
            retreatTarget = new Vector2(
                Mathf.Clamp(exit.x + inward * Random.Range(1.2f, 1.9f), bounds.xMin + .65f, bounds.xMax - .65f),
                waitingY ?? Mathf.Clamp(exit.y + Random.Range(-.6f, .6f), bounds.yMin + .45f, bounds.yMax - .45f));
            relocating = true;
        }

        void StartRetreat(Rect playBounds, float distanceScale)
        {
            Vector2 start = transform.position;
            retreatTarget = start;
            for (int i = 0; i < 6; i++)
            {
                Vector2 point = start + Random.insideUnitCircle.normalized * (Random.Range(2.8f, 4.6f) * distanceScale);
                point.x = Mathf.Clamp(point.x, playBounds.xMin + .5f, playBounds.xMax - .5f);
                point.y = Mathf.Clamp(point.y, playBounds.yMin + .45f, playBounds.yMax - .45f);
                if ((point - start).sqrMagnitude > (retreatTarget - start).sqrMagnitude) retreatTarget = point;
                if ((retreatTarget - start).sqrMagnitude >= 2.8f * 2.8f * distanceScale * distanceScale) break;
            }
            relocating = (retreatTarget - start).sqrMagnitude > .0025f;
        }

        public void ShowWhipFlash(Material flashMaterial)
        {
            if (!flashMaterial) return;
            if (!showingHitFlash) previousHitMaterial = artwork.sharedMaterial;
            showingHitFlash = true;
            artwork.sharedMaterial = flashMaterial;
            artwork.color = Color.white;
        }

        public void BeginWhipKnockback(Vector2 target)
        {
            knockbackStart = transform.position;
            knockbackTarget = target;
            knockbackRemaining = knockbackSeconds;
        }

        public bool Advance(float dt, Vector3 exit)
        {
            feedback = Mathf.Max(0, feedback - dt);
            if (showingHitFlash && feedback <= 0)
            {
                artwork.sharedMaterial = previousHitMaterial;
                showingHitFlash = false;
            }
            artwork.color = IsLeaving && !showingHitFlash ? new Color(.72f, .9f, 1) : Color.white;
            if (knockbackRemaining > 0)
            {
                float knockbackStep = Mathf.Min(dt, knockbackRemaining);
                knockbackRemaining -= knockbackStep;
                Vector2 at = Vector2.Lerp(knockbackStart, knockbackTarget,
                    Mathf.SmoothStep(0, 1, 1 - knockbackRemaining / knockbackSeconds));
                transform.position = new Vector3(at.x, at.y, transform.position.z);
                artwork.sortingOrder = Mathf.RoundToInt(-at.y * 20);
                dt -= knockbackStep;
                if (dt <= 0) return false;
            }
            if (relocating)
            {
                MoveAway(dt, retreatTarget, Mathf.Max(minimumRetreatSpeed, exitSpeed * retreatSpeedMultiplier));
                relocating = ((Vector2)transform.position - retreatTarget).sqrMagnitude > .0025f;
            }
            else if (IsLeaving)
            {
                MoveAway(dt, exit, exitSpeed * (doveReleased ? 1.7f : 1));
            }
            else if (arriving)
            {
                float previousDelay = arrivalDelay;
                arrivalDelay = Mathf.Max(0, arrivalDelay - dt);
                if (dt > previousDelay) MoveAway(dt - previousDelay, arrivalTarget, splittingCrowd ? crowdSplitSpeed : entrySpeed);
                arriving = ((Vector2)transform.position - arrivalTarget).sqrMagnitude > .0025f;
                if (!arriving && arrivalContinuation.HasValue)
                {
                    arrivalTarget = arrivalContinuation.Value;
                    arrivalContinuation = null;
                    arriving = true;
                }
            }
            else
            {
                if (showingMovement)
                {
                    showingMovement = false;
                    if (Role == TempleClearingGame.Role.MoneyChanger) artwork.flipX = !artwork.flipX;
                    movementSeconds = 0;
                    artwork.sprite = idleSprite;
                    FitArtwork();
                }
                UpdateIdle(dt);
                if (arrivalStanceDelay > 0)
                {
                    arrivalStanceDelay = Mathf.Max(0, arrivalStanceDelay - dt);
                    if (arrivalStanceDelay == 0)
                        artwork.flipX = exit.x < transform.position.x;
                }
            }
            artwork.sortingOrder = Mathf.RoundToInt(-transform.position.y * 20);
            return resistance <= 0 && (transform.position - exit).sqrMagnitude < .02f;
        }

        void MoveAway(float dt, Vector3 target, float speed)
        {
            float horizontal = target.x - transform.position.x;
            // The money changer walk sheet faces the opposite way from its idle artwork.
            bool reverseWalkFacing = movement != null && Role == TempleClearingGame.Role.MoneyChanger;
            if (Mathf.Abs(horizontal) > .02f)
            {
                bool facesLeftByDefault = Role is TempleClearingGame.Role.Cow or TempleClearingGame.Role.Sheep;
                artwork.flipX = (horizontal < 0) != (facesLeftByDefault || reverseWalkFacing);
            }
            else if (reverseWalkFacing && !showingMovement)
                artwork.flipX = !artwork.flipX;
            transform.position = Vector3.MoveTowards(transform.position, target, speed * dt);
            if (doveReleased) flapTime += dt;
            if (movement == null) return;
            showingMovement = true;
            movementSeconds += dt;
            float phase = Mathf.Repeat(movementSeconds, movementDuration);
            int frame = 0;
            while (frame < movement.frames.Length - 1 && phase >= movement.frameSeconds[frame])
                phase -= movement.frameSeconds[frame++];
            if (artwork.sprite == movement.frames[frame]) return;
            artwork.sprite = movement.frames[frame];
            FitArtwork();
        }

        IEnumerator BreakCage(Vector3 center, float width)
        {
            const float duration = .28f;
            var texture = Texture2D.whiteTexture;
            fragmentSprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * .5f, texture.width);
            var fragments = new SpriteRenderer[5];
            for (int i = 0; i < fragments.Length; i++)
            {
                var fragment = new GameObject("Cage Fragment").AddComponent<SpriteRenderer>();
                fragment.transform.SetParent(transform, true);
                fragment.transform.position = center;
                fragment.transform.localScale = new Vector3(width * .11f, width * .23f, 1);
                fragment.sprite = fragmentSprite;
                fragment.sharedMaterial = artwork.sharedMaterial;
                fragment.sortingLayerID = artwork.sortingLayerID;
                fragment.sortingOrder = artwork.sortingOrder + 1;
                fragments[i] = fragment;
            }

            for (float age = 0; age < duration; age += Time.deltaTime)
            {
                for (int i = 0; i < fragments.Length; i++)
                {
                    float spread = i - 2;
                    var piece = fragments[i];
                    piece.transform.position = center + new Vector3(spread * age * width, (1.4f - Mathf.Abs(spread) * .35f) * age - 5 * age * age);
                    piece.transform.rotation = Quaternion.Euler(0, 0, spread * age * 290);
                    piece.color = new Color(.62f, .42f, .23f, 1 - age / duration);
                }
                yield return null;
            }

            foreach (var piece in fragments) Destroy(piece.gameObject);
            Destroy(fragmentSprite);
            fragmentSprite = null;
        }

        void OnDestroy()
        {
            if (fragmentSprite) Destroy(fragmentSprite);
        }
    }
}
