using System.Collections;
using UnityEngine;

namespace CrossTheLine.Minigames.Temple
{
    public sealed class TempleCrowdActor : MonoBehaviour
    {
        public SpriteRenderer artwork;
        int resistance;
        float exitSpeed, feedback;
        bool pixelAligned;
        float pixelSize, flapTime;
        Sprite flightSprite;
        Vector2 flightTarget;
        bool doveReleased, relocating;
        Sprite fragmentSprite;
        public TempleClearingGame.Role Role { get; private set; }
        public bool IsLeaving => resistance <= 0;

        public void Setup(TempleClearingGame.Role role, TempleClearingGame.Appearance appearance, int variant, float pixelSize)
        {
            Role = role;
            this.pixelSize = pixelSize;
            resistance = appearance.resistance;
            exitSpeed = appearance.exitSpeed;
            if (appearance.sprites.Length > 0) artwork.sprite = appearance.sprites[variant % appearance.sprites.Length];
            FitArtwork();
        }

        public void SetDoveFlight(Sprite sprite) => flightSprite = sprite;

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

        public void AlignPixels(Vector3 gridOrigin, float pixelSize)
        {
            float lift = doveReleased && (relocating || IsLeaving) ? .24f + Mathf.Sin(flapTime * 18) * .09f : 0;
            if (pixelAligned) TempleClearingGame.AlignArtwork(artwork, transform.position, .55f + lift, gridOrigin, pixelSize);
        }

        public bool ApplyPressure(Rect playBounds)
        {
            if (IsLeaving || relocating) return false;
            if (Role == TempleClearingGame.Role.Dove && !doveReleased && flightSprite)
            {
                doveReleased = true;
                relocating = true;
                resistance = 1;
                float x = Random.Range(playBounds.xMin + .6f, playBounds.xMax - .6f);
                if (Mathf.Abs(x - transform.position.x) < 2)
                    x = transform.position.x < playBounds.center.x ? playBounds.xMax - .6f : playBounds.xMin + .6f;
                flightTarget = new Vector2(x, Random.Range(playBounds.yMin + .45f, playBounds.yMax - .45f));
                StartCoroutine(BreakCage(artwork.bounds.center, artwork.bounds.size.x));
                artwork.sprite = flightSprite;
                FitArtwork();
                return true;
            }
            resistance--;
            feedback = .18f;
            return true;
        }

        public bool Advance(float dt, Vector3 exit)
        {
            feedback = Mathf.Max(0, feedback - dt);
            artwork.color = resistance <= 0 ? new Color(.72f,.9f,1) : feedback > 0 ? new Color(1,.8f,.54f) : Color.white;
            if (relocating)
            {
                MoveBird(dt, flightTarget, exitSpeed * 1.5f);
                relocating = ((Vector2)transform.position - flightTarget).sqrMagnitude > .0025f;
            }
            else if (IsLeaving && doveReleased)
            {
                MoveBird(dt, exit, exitSpeed * 1.7f);
            }
            else if (IsLeaving)
            {
                artwork.flipX = exit.x < transform.position.x;
                transform.position = Vector3.MoveTowards(transform.position, exit, exitSpeed * dt);
            }
            artwork.sortingOrder = Mathf.RoundToInt(-transform.position.y * 20);
            return resistance <= 0 && (transform.position - exit).sqrMagnitude < .02f;
        }

        void MoveBird(float dt, Vector3 target, float speed)
        {
            artwork.flipX = target.x < transform.position.x;
            transform.position = Vector3.MoveTowards(transform.position, target, speed * dt);
            flapTime += dt;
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
