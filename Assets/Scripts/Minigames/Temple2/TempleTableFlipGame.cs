using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CrossTheLine.Minigames.Temple2
{
    public sealed class TempleTableFlipGame : MonoBehaviour
    {
        [Header("Scene references")]
        public Transform player;
        public SpriteRenderer playerArtwork;
        public Sprite[] playerFlipFrames;
        public TempleFlipTable tablePrefab;
        public Transform tableRoot;
        [Header("Merchants and exit")]
        public TempleTableMerchant[] merchantPrefabs;
        public Transform merchantExit;
        public Vector2 merchantOffset = new Vector2(0, 12);
        public Vector2[] tablePositions;
        public TMP_Text status, message;

        [Header("Movement and interaction (pixels)")]
        public Rect playBounds = new Rect(-125, -49, 250, 51);
        [Min(1)] public float moveSpeed = 70;
        [Min(1)] public float interactionRange = 34;
        [Min(1)] public float standingDistance = 17;
        [Min(0)] public float attackCooldown = .15f;
        public Sprite[] walkFrames;
        [Min(1)] public float walkFramesPerSecond = 8;

        [Header("Waves")]
        public int[] tablesPerWave = { 2, 3, 4, 5, 6 };
        [Min(1)] public float waveTimeLimit = 120;
        [Min(0)] public float waveTransitionSeconds = .8f;

        [Header("Flip animation")]
        public float[] frameSeconds = { .14f, .12f, .09f, .065f, .07f, .10f, .18f };

        [Header("Scattered money")]
        public Sprite goldCoin, silverCoin, goldPouch;
        [Range(0, 6)] public int coinCount = 4;
        [Range(0, 1)] public float goldCoinChance = .5f;
        [Range(0, 1)] public float pouchChance = .8f;
        [Min(1)] public float coinSize = 5, pouchSize = 8;
        [Min(.1f)] public float scatterSeconds = .55f;
        [Min(0)] public float scatterHeight = 17;
        [Min(0)] public float scatterDistance = 28;
        [Min(0)] public float scatterLandingVariation = .10f;

        [Header("Money landing audio")]
        public AudioClip coinDropSound, goldPouchDropSound;
        [Range(0, 1)] public float coinDropVolume = .65f, goldPouchDropVolume = .65f;
        MinigameAudio audioPlayback;

        struct ScatteredMoney
        {
            public SpriteRenderer art;
            public Vector2 start, target;
            public float age, duration;
        }

        readonly List<ScatteredMoney> scatteredMoney = new();
        bool moneyReleased;
        readonly List<TempleFlipTable> tables = new();
        readonly List<TempleTableMerchant> merchants = new();
        TempleFlipTable activeTable;
        int wave, remaining;
        float elapsed, flipElapsed, cooldown, waveTransition, walkTime;
        bool finished, failed, facingLeft;
        Vector2 position;
        Vector2 startPosition;

        void Start()
        {
            startPosition = player.position;
            Restart();
        }

        public void Restart()
        {
            wave = 0;
            position = startPosition;
            player.position = position;
            facingLeft = false;
            finished = failed = false;
            StartWave();
        }

        void StartWave()
        {
            foreach (var table in tables)
                if (table) { table.gameObject.SetActive(false); Destroy(table.gameObject); }
            tables.Clear();
            foreach (var merchant in merchants)
                if (merchant) { merchant.gameObject.SetActive(false); Destroy(merchant.gameObject); }
            merchants.Clear();
            foreach (var drop in scatteredMoney)
                if (drop.art) { drop.art.gameObject.SetActive(false); Destroy(drop.art.gameObject); }
            scatteredMoney.Clear();
            activeTable = null;
            elapsed = flipElapsed = cooldown = waveTransition = walkTime = 0;
            remaining = Mathf.Clamp(tablesPerWave[wave], 1, tablePositions.Length);
            for (int i = 0; i < remaining; i++)
            {
                int index = (i + wave * 3) % tablePositions.Length;
                var table = Instantiate(tablePrefab, (Vector3)tablePositions[index], Quaternion.identity, tableRoot);
                table.ResetTable();
                PopulateTableMoney(table);
                SpawnMerchant(table);
                tables.Add(table);
            }
            ShowPlayerIdle();
            Refresh();
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.rKey.wasPressedThisFrame) { Restart(); return; }
            Vector2 direction = new Vector2(
                (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1 : 0) -
                (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1 : 0),
                (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1 : 0) -
                (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1 : 0));
            Tick(Time.deltaTime, direction, keyboard.spaceKey.wasPressedThisFrame);
        }

        public void Tick(float dt, Vector2 direction, bool flip)
        {
            AdvanceScatteredMoney(dt);
            foreach (var merchant in merchants)
                if (merchant) merchant.Advance(dt);
            if (finished || failed) return;
            if (remaining == 0)
            {
                if (merchants.Exists(merchant => merchant && !merchant.HasExited))
                {
                    message.text = "Merchants are leaving";
                    return;
                }
                waveTransition += dt;
                if (waveTransition >= waveTransitionSeconds)
                {
                    if (++wave == tablesPerWave.Length) { finished = true; message.text = "Temple Cleansed — Press R to restart"; }
                    else StartWave();
                }
                return;
            }

            elapsed += dt;
            cooldown = Mathf.Max(0, cooldown - dt);
            if (elapsed >= waveTimeLimit)
            {
                failed = true;
                message.text = "Time ran out — Press R to retry";
                return;
            }
            if (activeTable)
                AdvanceFlip(dt);
            else
            {
                direction = Vector2.ClampMagnitude(direction, 1);
                Vector2 motion = direction * (moveSpeed * dt);
                if (Mathf.Abs(direction.x) > .01f) facingLeft = direction.x < 0;
                Move(new Vector2(position.x + motion.x, position.y));
                Move(new Vector2(position.x, position.y + motion.y));
                player.position = new Vector3(Mathf.Round(position.x), Mathf.Round(position.y), 0);
                playerArtwork.flipX = facingLeft;
                if (direction.sqrMagnitude > .001f && walkFrames != null && walkFrames.Length > 0)
                {
                    walkTime += dt;
                    playerArtwork.sprite = walkFrames[Mathf.FloorToInt(walkTime * walkFramesPerSecond) % walkFrames.Length];
                }
                else ShowPlayerIdle();
                if (flip && cooldown <= 0) TryFlip();
            }
            playerArtwork.sortingOrder = -Mathf.RoundToInt(player.position.y) * 4 + 2;
            foreach (var table in tables)
                if (table)
                {
                    table.artwork.sortingOrder = -Mathf.RoundToInt(table.transform.position.y) * 4 + 1;
                    foreach (var money in table.Money)
                        if (money) money.sortingOrder = table.artwork.sortingOrder + 2;
                }
            Refresh();
        }

        void Move(Vector2 target)
        {
            target.x = Mathf.Clamp(target.x, playBounds.xMin, playBounds.xMax);
            target.y = Mathf.Clamp(target.y, playBounds.yMin, playBounds.yMax);
            foreach (var table in tables)
            {
                if (!table || table.Overturned) continue;
                Vector2 delta = target - (Vector2)table.transform.position;
                if (Mathf.Abs(delta.x) < 13 && Mathf.Abs(delta.y) < 8) return;
            }
            position = target;
        }

        void TryFlip()
        {
            TempleFlipTable nearest = null;
            float distance = interactionRange * interactionRange;
            foreach (var table in tables)
            {
                if (!table || table.Overturned) continue;
                Vector2 delta = (Vector2)table.transform.position - position;
                if (Mathf.Abs(delta.y) > 14 || delta.sqrMagnitude >= distance) continue;
                nearest = table;
                distance = delta.sqrMagnitude;
            }
            if (!nearest) return;
            activeTable = nearest;
            facingLeft = position.x > nearest.transform.position.x;
            float side = facingLeft ? 1 : -1;
            position = (Vector2)nearest.transform.position + Vector2.right * side * standingDistance;
            if (position.x < playBounds.xMin || position.x > playBounds.xMax)
            {
                facingLeft = !facingLeft;
                position.x = nearest.transform.position.x - side * standingDistance;
            }
            player.position = position;
            playerArtwork.flipX = facingLeft;
            nearest.artwork.flipX = facingLeft;
            flipElapsed = 0;
            moneyReleased = false;
            AdvanceFlip(0);
        }

        void AdvanceFlip(float dt)
        {
            flipElapsed += dt;
            int frame = 0;
            float remainingTime = flipElapsed;
            while (frame < playerFlipFrames.Length)
            {
                float duration = frameSeconds != null && frame < frameSeconds.Length
                    ? Mathf.Max(.01f, frameSeconds[frame]) : .1f;
                if (remainingTime < duration) break;
                remainingTime -= duration;
                frame++;
            }
            if (!moneyReleased && frame >= 2)
            {
                moneyReleased = true;
                ScatterMoney(activeTable);
                if (activeTable.Merchant) activeTable.Merchant.Flee();
            }
            if (frame == playerFlipFrames.Length)
            {
                activeTable.FinishFlip();
                activeTable = null;
                remaining--;
                cooldown = attackCooldown;
                ShowPlayerIdle();
            }
            else
            {
                playerArtwork.sprite = playerFlipFrames[frame];
                activeTable.ShowFrame(frame);
            }
        }

        void SpawnMerchant(TempleFlipTable table)
        {
            if (!merchantExit || merchantPrefabs == null || merchantPrefabs.Length == 0) return;
            var prefab = merchantPrefabs[Random.Range(0, merchantPrefabs.Length)];
            if (!prefab) return;
            var merchant = Instantiate(prefab, tableRoot);
            Vector2 start = (Vector2)table.transform.position + merchantOffset;
            merchant.Initialize(start, merchantExit.position);
            table.Merchant = merchant;
            merchants.Add(merchant);
        }

        void PopulateTableMoney(TempleFlipTable table)
        {
            // Staggered positions on the top face keep the original pixel artwork readable.
            var slots = new List<Vector2>
            {
                new Vector2(-10,19), new Vector2(-3,20), new Vector2(5,20),
                new Vector2(11,19), new Vector2(-7,16), new Vector2(3,16)
            };

            if (goldPouch && Random.value < pouchChance)
            {
                Vector2 pouchSlot = TakeSlot(slots);
                CreateTableMoney(table, goldPouch, pouchSize, pouchSlot);
                slots.RemoveAll(slot => Vector2.Distance(slot, pouchSlot) < 5.5f);
            }

            int count = Mathf.Min(coinCount, slots.Count);
            for (int i = 0; i < count; i++)
            {
                Sprite sprite = Random.value < goldCoinChance ? goldCoin : silverCoin;
                if (!sprite) sprite = goldCoin ? goldCoin : silverCoin;
                if (sprite) CreateTableMoney(table, sprite, coinSize, TakeSlot(slots));
            }
        }

        static Vector2 TakeSlot(List<Vector2> slots)
        {
            int index = Random.Range(0, slots.Count);
            Vector2 point = slots[index];
            slots.RemoveAt(index);
            return point;
        }

        void CreateTableMoney(TempleFlipTable table, Sprite sprite, float size, Vector2 localPosition)
        {
            var drop = new GameObject(sprite.name, typeof(SpriteRenderer));
            drop.transform.SetParent(table.transform, false);
            drop.transform.localPosition = localPosition;
            var art = drop.GetComponent<SpriteRenderer>();
            art.sprite = sprite;
            float scale = size / Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
            drop.transform.localScale = Vector3.one * scale;
            art.sortingOrder = table.artwork.sortingOrder + 2;
            table.Money.Add(art);
        }

        void ScatterMoney(TempleFlipTable table)
        {
            foreach (var art in table.Money)
            {
                if (!art) continue;
                Vector2 start = art.transform.position;
                art.transform.SetParent(tableRoot, true);
                ScatterMoneyObject(art, start, table.transform.position);
            }
            table.Money.Clear();
        }

        void ScatterMoneyObject(SpriteRenderer art, Vector2 start, Vector2 tablePosition)
        {
            var drop = art.gameObject;
            Vector2 direction = Random.insideUnitCircle.normalized;
            float side = facingLeft ? -1 : 1;
            Vector2 target = tablePosition + direction * Random.Range(scatterDistance * .45f, scatterDistance)
                + Vector2.right * side * 9;
            target.x = Mathf.Clamp(target.x, playBounds.xMin + 3, playBounds.xMax - 3);
            target.y = Mathf.Clamp(target.y, playBounds.yMin + 3, playBounds.yMax - 3);
            drop.transform.position = start;
            art.sortingOrder = -Mathf.RoundToInt(target.y) * 4 + 3;
            scatteredMoney.Add(new ScatteredMoney
            {
                art = art,
                start = start,
                target = target,
                duration = Mathf.Max(.1f, scatterSeconds + Random.Range(-scatterLandingVariation, scatterLandingVariation))
            });
        }

        void AdvanceScatteredMoney(float dt)
        {
            bool coinLanded = false, pouchLanded = false;
            for (int i = 0; i < scatteredMoney.Count; i++)
            {
                var drop = scatteredMoney[i];
                if (!drop.art || drop.age >= drop.duration) continue;
                drop.age = Mathf.Min(drop.duration, drop.age + dt);
                float t = Mathf.Clamp01(drop.age / drop.duration);
                Vector2 position = Vector2.Lerp(drop.start, drop.target, t);
                position.y += scatterHeight * 4 * t * (1 - t);
                drop.art.transform.position = new Vector3(Mathf.Round(position.x), Mathf.Round(position.y), 0);
                drop.art.transform.localRotation = Quaternion.Euler(0, 0,
                    t < 1 ? Mathf.Floor(t * 5) * 90 : 0);
                if (drop.age >= drop.duration)
                {
                    if (drop.art.sprite == goldPouch) pouchLanded = true;
                    else coinLanded = true;
                }
                scatteredMoney[i] = drop;
            }

            if (coinLanded || pouchLanded)
            {
                audioPlayback ??= new MinigameAudio(gameObject);
                if (coinLanded) audioPlayback.PlayResponsiveEffect(coinDropSound, coinDropVolume);
                if (pouchLanded) audioPlayback.PlayResponsiveEffect(goldPouchDropSound, goldPouchDropVolume);
            }
        }

        void ShowPlayerIdle()
        {
            playerArtwork.sprite = playerFlipFrames[0];
            playerArtwork.flipX = facingLeft;
        }

        void Refresh()
        {
            status.text = $"Wave {wave + 1} / {tablesPerWave.Length}     Tables remaining: {remaining}     Time: {Mathf.CeilToInt(Mathf.Max(0, waveTimeLimit - elapsed))}s";
            message.text = remaining == 0 ? "Wave cleared" : "WASD / Arrows  Move     Space  Overturn table     R  Restart";
        }
    }
}
