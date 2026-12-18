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
        [Header("Start menu")]
        public GameObject startMenu;
        public TMP_Text heavyInstruction, resistedInstruction, largeInstruction, priestInstruction;
        public UnityEngine.UI.Button beginButton;
        bool awaitingStart;

        [Header("Ending menu")]
        public GameObject endingMenu;
        public TMP_Text endingElapsed;
        public TMP_Text[] endingTableCounts;
        public UnityEngine.UI.Button replayButton;
        readonly int[] overturnedByKind = new int[5];
        float runElapsed;

        [Header("Movement and interaction (pixels)")]
        public Rect playBounds = new Rect(-125, -49, 250, 51);
        [Min(1)] public float moveSpeed = 70;
        [Min(1)] public float interactionRange = 34;
        [Min(1)] public float standingDistance = 17;
        [Min(0)] public float attackCooldown = .15f;
        public Sprite[] walkFrames;
        [Min(1)] public float walkFramesPerSecond = 8;

        [Header("Waves")]
        public int[] tablesPerWave = { 6, 8, 10, 12, 14 };
        public int tablesPerGroup = 3;
        public bool randomizeTableLayout = true;
        [Min(0)] public float tableSpacing = 35;
        [Header("Table effort")]
        [Range(0, 25)] public float heavyLiftAngle = 12, largeLiftAngle = 19, resistedLiftAngle = 9;
        [Min(0)] public int heavyExtraCoins = 1, largeExtraCoins = 2;
        public Sprite[] effortPlayerFrames;
        public float[] waveLimits = { 120, 150, 180, 240, 270 };
        public float heavyHoldSeconds = 10, largeHoldSeconds = 14;
        [Range(.5f, 1f)] public float finalWaveHoldMultiplier = .75f;
        public float RequiredHoldSeconds(int kind) => (kind == 1 ? heavyHoldSeconds : largeHoldSeconds)
            * (wave == tablesPerWave.Length - 1 ? finalWaveHoldMultiplier : 1);
        public int resistedPresses = 24;
        public TempleTableMerchant[] specialMerchantPrefabs;
        public Sprite[] tableTypeIcons;
        public Sprite[] heavyTableFrames, resistedTableFrames, largeTableFrames, priestTableFrames;
        [System.Serializable]
        public sealed class TableMix
        {
            [Min(0)] public float normal, heavy, resisted, large, priest;
            public TableMix(float n, float h, float r, float l, float p)
            { normal = n; heavy = h; resisted = r; large = l; priest = p; }
            public float GetWeight(int kind) => kind == 0 ? normal : kind == 1 ? heavy : kind == 2 ? resisted : kind == 3 ? large : priest;
        }
        [Header("Representative table weights")]
        public TableMix[] waveTableMixes =
        {
            new TableMix(60, 40, 0, 0, 0),
            new TableMix(20, 20, 60, 0, 0),
            new TableMix(10, 60, 30, 0, 0),
            new TableMix(10, 15, 15, 60, 0),
            new TableMix(5, 10, 10, 15, 60)
        };
        [Header("High priest table timing")]
        [Min(1)] public int priestTimingHits = 7;
        [Min(.5f)] public float priestTimingCycle = 1.3f;
        [Range(.1f, .8f)] public float priestTimingWindow = .35f;
        readonly List<int> waveKinds = new();
        float timingPhase;
        int timingHits;
        bool timingStarted;
        public bool PriestTimingOpen => timingPhase >= (1 - priestTimingWindow) * .5f && timingPhase <= (1 + priestTimingWindow) * .5f;
        bool timingPressedThisCycle;
        int unspawned, groupIndex;
        TempleFlipTable preparedTable;
        float holdProgress;
        int pressProgress;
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
            if (endingMenu) endingMenu.SetActive(false);
            if (replayButton) replayButton.onClick.AddListener(Restart);
            if (startMenu)
            {
                awaitingStart = true;
                if (heavyInstruction) heavyInstruction.text = $"Hold Space for {heavyHoldSeconds:0.#}s";
                if (resistedInstruction) resistedInstruction.text = $"Tap Space {resistedPresses} times";
                if (largeInstruction) largeInstruction.text = $"Hold Space for {largeHoldSeconds:0.#}s";
                if (priestInstruction) priestInstruction.text = $"Press Space on green ({priestTimingHits}x)";
                startMenu.SetActive(true);
                status.transform.parent.gameObject.SetActive(false);
                message.transform.parent.gameObject.SetActive(false);
                if (beginButton) beginButton.onClick.AddListener(BeginGame);
            }
            else Restart();
        }

        public void BeginGame()
        {
            if (!awaitingStart) return;
            awaitingStart = false;
            if (startMenu) startMenu.SetActive(false);
            Restart();
        }

        public void Restart()
        {
            awaitingStart = false;
            if (startMenu) startMenu.SetActive(false);
            if (endingMenu) endingMenu.SetActive(false);
            System.Array.Clear(overturnedByKind, 0, overturnedByKind.Length);
            runElapsed = 0;
            status.transform.parent.gameObject.SetActive(true);
            message.transform.parent.gameObject.SetActive(true);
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
            remaining = Mathf.Max(1, tablesPerWave[wave]);
            unspawned = remaining;
            BuildWaveKinds(remaining);
            groupIndex = 0;
            preparedTable = null;
            SpawnGroup();
            ShowPlayerIdle();
            Refresh();
        }

        void SpawnGroup()
        {
            int count = Mathf.Min(unspawned, Mathf.Clamp(tablesPerGroup, 1, tablePositions.Length));
            var positions = PickTablePositions(count);
            var kinds = TakeGroupKinds(count);
            int specialIndex = wave == 1 ? kinds.IndexOf(2) : wave == 4 ? kinds.IndexOf(4) : count - 1;
            for (int i = 0; i < count; i++)
            {
                var table = Instantiate(tablePrefab, (Vector3)positions[i], Quaternion.identity, tableRoot);
                table.Kind = kinds[i];
                table.Role = wave > 0 && i == specialIndex ? wave : 0;
                Sprite[] variant = table.Kind == 1 ? heavyTableFrames : table.Kind == 2 ? resistedTableFrames : table.Kind == 3 ? largeTableFrames : table.Kind == 4 ? priestTableFrames : null;
                if (variant != null && variant.Length == table.flipFrames.Length) table.flipFrames = variant;
                table.ResetTable();
                AddTableMarker(table);
                PopulateTableMoney(table);
                SpawnMerchant(table);
                tables.Add(table);
            }
            unspawned -= count;
            groupIndex++;
        }

        void BuildWaveKinds(int count)
        {
            waveKinds.Clear();
            if (waveTableMixes == null || wave >= waveTableMixes.Length || waveTableMixes[wave] == null)
            {
                for (int i = 0; i < count; i++) waveKinds.Add(0);
                return;
            }
            var mix = waveTableMixes[wave];
            float sum = 0;
            for (int i = 0; i < 5; i++) sum += Mathf.Max(0, mix.GetWeight(i));
            if (sum <= 0)
            {
                for (int i = 0; i < count; i++) waveKinds.Add(0);
                return;
            }
            var fractions = new float[5];
            for (int kind = 0; kind < 5; kind++)
            {
                float exact = count * Mathf.Max(0, mix.GetWeight(kind)) / sum;
                int quota = Mathf.FloorToInt(exact);
                fractions[kind] = exact - quota;
                for (int i = 0; i < quota; i++) waveKinds.Add(kind);
            }
            while (waveKinds.Count < count)
            {
                int best = 0;
                for (int i = 1; i < fractions.Length; i++) if (fractions[i] > fractions[best]) best = i;
                waveKinds.Add(best);
                fractions[best] = -1;
            }
            for (int i = waveKinds.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (waveKinds[i], waveKinds[j]) = (waveKinds[j], waveKinds[i]);
            }
        }

        List<int> TakeGroupKinds(int count)
        {
            var group = waveKinds.GetRange(0, count);
            waveKinds.RemoveRange(0, count);
            int required = wave == 1 ? 2 : wave == 4 ? 4 : -1;
            if (required >= 0 && !group.Contains(required))
            {
                int next = waveKinds.IndexOf(required);
                if (next >= 0)
                {
                    waveKinds[next] = group[count - 1];
                    group[count - 1] = required;
                }
            }
            return group;
        }

        List<Vector2> PickTablePositions(int count)
        {
            var available = new List<Vector2>(tablePositions);
            var chosen = new List<Vector2>(count);
            for (int i = 0; i < count; i++)
            {
                var candidates = available.FindAll(p => !chosen.Exists(q => Vector2.Distance(p, q) < tableSpacing));
                if (candidates.Count == 0) candidates = available;
                Vector2 pick = randomizeTableLayout && (wave > 0 || groupIndex > 0)
                    ? candidates[Random.Range(0, candidates.Count)] : candidates[0];
                chosen.Add(pick);
                available.Remove(pick);
            }
            return chosen;
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (awaitingStart)
            {
                if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) BeginGame();
                return;
            }
            if (keyboard.rKey.wasPressedThisFrame) { Restart(); return; }
            Vector2 direction = new Vector2(
                (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1 : 0) -
                (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1 : 0),
                (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1 : 0) -
                (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1 : 0));
            Tick(Time.deltaTime, direction, keyboard.spaceKey.wasPressedThisFrame, keyboard.spaceKey.isPressed);
        }

        public void Tick(float dt, Vector2 direction, bool flip, bool holding = false)
        {
            if (awaitingStart) return;
            AdvanceScatteredMoney(dt);
            int merchantCount = merchants.Count;
            for (int i = 0; i < merchantCount; i++)
                if (merchants[i]) merchants[i].Advance(dt);
            if (finished || failed) return;
            runElapsed += dt;
            if (unspawned > 0 && !tables.Exists(t => t && !t.Overturned) && !merchants.Exists(m => m && !m.HasExited))
            {
                foreach (var table in tables) if (table) { table.gameObject.SetActive(false); Destroy(table.gameObject); }
                tables.Clear();
                foreach (var merchant in merchants) if (merchant) Destroy(merchant.gameObject);
                merchants.Clear();
                SpawnGroup();
            }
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
                    if (++wave == tablesPerWave.Length) { finished = true; ShowEnding(); }
                    else StartWave();
                }
                return;
            }

            elapsed += dt;
            cooldown = Mathf.Max(0, cooldown - dt);
            if (elapsed >= CurrentLimit)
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
                if (timingStarted && direction.sqrMagnitude > .001f && !flip)
                {
                    ClearEffort(preparedTable);
                    timingStarted = false;
                    timingPhase = 0;
                    timingHits = 0;
                    timingPressedThisCycle = false;
                }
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
                if (cooldown <= 0) PrepareFlip(dt, flip, holding);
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
            foreach (var merchant in merchants)
            {
                if (!merchant || !merchant.IsGuarding) continue;
                Vector2 blocker = merchant.transform.position;
                if (Vector2.Distance(target, blocker) < 9 &&
                    Vector2.Distance(target, blocker) < Vector2.Distance(position, blocker)) return;
            }
            position = target;
        }

        float CurrentLimit => waveLimits != null && wave < waveLimits.Length ? waveLimits[wave] : waveTimeLimit;

        void PrepareFlip(float dt, bool pressed, bool holding)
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
            if (nearest != preparedTable)
            {
                ClearEffort(preparedTable);
                preparedTable = nearest;
                holdProgress = 0;
                pressProgress = 0;
                timingPhase = 0;
                timingHits = 0;
                timingStarted = false;
                timingPressedThisCycle = false;
            }
            if (!nearest) return;
            if (nearest.Role == 2 && pressed && !nearest.AbilityUsed)
            {
                nearest.AbilityUsed = true;
                int groupSide = -1;
                foreach (var table in tables)
                    if (table != nearest && !table.Overturned && table.Merchant)
                    {
                        table.Merchant.Reposition((Vector2)nearest.transform.position + new Vector2(groupSide * 22, 16));
                        groupSide *= -1;
                    }
            }
            if (nearest.Role == 2 && tables.Exists(t => t && t != nearest && !t.Overturned && Vector2.Distance(t.transform.position, nearest.transform.position) < 160))
            {
                message.text = "Scribe: clear nearby merchants first";
                return;
            }
            if (nearest.Role == 3 && !nearest.AbilityUsed && pressed)
            {
                nearest.AbilityUsed = true;
                nearest.Merchant?.Reposition((Vector2)nearest.transform.position + Vector2.up * 24);
                int groupSide = -1;
                foreach (var table in tables)
                    if (table != nearest && !table.Overturned && table.Merchant)
                    {
                        table.Merchant.Reposition((Vector2)nearest.transform.position + new Vector2(groupSide * 36, 18), true);
                        groupSide *= -1;
                    }
            }
            int kind = nearest.Role == 1 ? 2 : nearest.Kind;
            if (kind == 4)
            {
                if (!AdvancePriestTiming(dt, pressed)) 
                {
                    if (timingStarted) ShowEffort(nearest, (float)timingHits / Mathf.Max(1, priestTimingHits), largeLiftAngle, true);
                    return;
                }
            }
            else if (kind == 2)
            {
                if (pressed) pressProgress++;
                if (pressProgress < resistedPresses)
                {
                    if (pressProgress > 0) ShowEffort(nearest, (float)pressProgress / Mathf.Max(1, resistedPresses), resistedLiftAngle, pressed);
                    return;
                }
            }
            else if (kind == 1 || kind == 3)
            {
                holdProgress = holding || pressed ? holdProgress + dt : 0;
                if (holdProgress < RequiredHoldSeconds(kind))
                {
                    if (holdProgress > 0)
                        ShowEffort(nearest, holdProgress / RequiredHoldSeconds(kind), kind == 1 ? heavyLiftAngle : largeLiftAngle, true);
                    else ClearEffort(nearest);
                    return;
                }
            }
            else if (!pressed) return;
            ClearEffort(nearest);
            preparedTable = null;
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

        bool AdvancePriestTiming(float dt, bool pressed)
        {
            if (!timingStarted)
            {
                if (!pressed) return false;
                timingStarted = true;
                timingPhase = 0;
                timingPressedThisCycle = false;
                return false;
            }
            float next = timingPhase + dt / Mathf.Max(.5f, priestTimingCycle);
            if (next >= 1)
            {
                timingPressedThisCycle = false;
                next = Mathf.Repeat(next, 1);
            }
            timingPhase = next;
            if (!pressed || timingPressedThisCycle) return false;
            timingPressedThisCycle = true;
            if (PriestTimingOpen) timingHits++;
            else timingHits = Mathf.Max(0, timingHits - 1);
            return timingHits >= priestTimingHits;
        }

        void ClearEffort(TempleFlipTable table)
        {
            if (!table) return;
            table.SetLift(0, false, 0);
            if (table.Merchant) table.Merchant.SetBrace(0);
        }

        void ShowEffort(TempleFlipTable table, float progress, float maxAngle, bool working)
        {
            bool left = position.x > table.transform.position.x;
            float lift = table.Kind == 3 || table.Kind == 4
                ? progress < .5f ? progress * .7f : .35f + (progress - .5f) * 1.3f
                : progress;
            table.SetLift(lift, left, maxAngle);
            if (table.Merchant) table.Merchant.SetBrace(progress);
            if (!working) return;
            facingLeft = left;
            float side = left ? 1 : -1;
            position = (Vector2)table.transform.position + Vector2.right * side * standingDistance;
            if (position.x < playBounds.xMin || position.x > playBounds.xMax)
            {
                facingLeft = !left;
                position.x = table.transform.position.x - side * standingDistance;
            }
            player.position = position;
            playerArtwork.flipX = facingLeft;
            table.artwork.flipX = facingLeft;
            if (effortPlayerFrames != null && effortPlayerFrames.Length > 0)
            {
                int frame = Mathf.FloorToInt(progress * effortPlayerFrames.Length * 3) % effortPlayerFrames.Length;
                playerArtwork.sprite = effortPlayerFrames[frame];
            }
            else if (playerFlipFrames.Length > 1) playerArtwork.sprite = playerFlipFrames[1];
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
                if (activeTable.Merchant && (activeTable.Role != 4 || activeTable.AbilityUsed)) activeTable.Merchant.Flee();
            }
            if (frame == playerFlipFrames.Length)
            {
                overturnedByKind[activeTable.Kind]++;
                if (activeTable.Role == 4 && !activeTable.AbilityUsed)
                {
                    activeTable.AbilityUsed = true;
                    var restored = tables.Find(t => t && t != activeTable && t.Overturned && t.Role == 0);
                    if (restored)
                    {
                        activeTable.FinishFlip();
                        if (activeTable.Marker) activeTable.Marker.SetActive(false);
                        if (activeTable.Merchant)
                            activeTable.Merchant.FleeVia((Vector2)restored.transform.position + merchantOffset, () => RestoreTable(restored));
                        else RestoreTable(restored);
                    }
                    else
                    {
                        activeTable.ResetTable();
                        PopulateTableMoney(activeTable);
                    }
                }
                else
                {
                    activeTable.FinishFlip();
                    if (activeTable.Marker) activeTable.Marker.SetActive(false);
                    remaining--;
                }
                activeTable = null;
                cooldown = attackCooldown;
                ShowPlayerIdle();
            }
            else
            {
                playerArtwork.sprite = playerFlipFrames[frame];
                activeTable.ShowFrame(frame);
            }
        }

        void RestoreTable(TempleFlipTable table)
        {
            if (!table || !table.Overturned) return;
            table.ResetTable();
            PopulateTableMoney(table);
            if (table.Marker) table.Marker.SetActive(true);
            SpawnMerchant(table);
        }

        void SpawnMerchant(TempleFlipTable table)
        {
            if (!merchantExit || merchantPrefabs == null || merchantPrefabs.Length == 0) return;
            var prefab = table.Role > 0 && specialMerchantPrefabs != null && specialMerchantPrefabs.Length >= table.Role
                && specialMerchantPrefabs[table.Role - 1] ? specialMerchantPrefabs[table.Role - 1]
                : merchantPrefabs[Random.Range(0, merchantPrefabs.Length)];
            if (!prefab) return;
            var merchant = Instantiate(prefab, tableRoot);
            Vector2 start = (Vector2)table.transform.position + merchantOffset;
            merchant.Initialize(start, merchantExit.position);
            table.Merchant = merchant;
            merchants.Add(merchant);
        }

        void AddTableMarker(TempleFlipTable table)
        {
            if (tableTypeIcons == null || tableTypeIcons.Length <= table.Kind || !tableTypeIcons[table.Kind]) return;
            var icon = new GameObject("Table interaction", typeof(SpriteRenderer));
            icon.transform.SetParent(table.transform, false);
            icon.transform.localPosition = new Vector3(0, 46, 0);
            var renderer = icon.GetComponent<SpriteRenderer>();
            renderer.sprite = tableTypeIcons[table.Kind];
            icon.transform.localScale = Vector3.one * renderer.sprite.pixelsPerUnit;
            renderer.sortingOrder = 1000;
            table.Marker = icon;
        }

        void PopulateTableMoney(TempleFlipTable table)
        {
            // Staggered positions on the top face keep the original pixel artwork readable.
            var slots = new List<Vector2>
            {
                new Vector2(-10,19), new Vector2(-3,20), new Vector2(5,20),
                new Vector2(11,19), new Vector2(-7,16), new Vector2(3,16)
            };

            if (table.Kind == 4 || table.Kind == 3 || table.Kind == 1)
            {
                slots.Add(new Vector2(-2,16));
                slots.Add(new Vector2(8,16));
            }
            if (goldPouch && Random.value < pouchChance)
            {
                Vector2 pouchSlot = TakeSlot(slots);
                CreateTableMoney(table, goldPouch, pouchSize, pouchSlot);
                slots.RemoveAll(slot => Vector2.Distance(slot, pouchSlot) < 5.5f);
            }


            int extra = table.Kind == 4 ? largeExtraCoins + 1 : table.Kind == 3 ? largeExtraCoins : table.Kind == 1 ? heavyExtraCoins : 0;
            int count = Mathf.Min(coinCount + extra, slots.Count);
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

        void ShowEnding()
        {
            if (!endingMenu)
            {
                message.text = "Temple Cleansed — Press R to restart";
                return;
            }
            int seconds = Mathf.FloorToInt(runElapsed);
            if (endingElapsed) endingElapsed.SetText($"{seconds / 60:00}:{seconds % 60:00}");
            if (endingTableCounts != null)
                for (int i = 0; i < Mathf.Min(endingTableCounts.Length, overturnedByKind.Length); i++)
                    if (endingTableCounts[i]) endingTableCounts[i].SetText(overturnedByKind[i].ToString());
            status.transform.parent.gameObject.SetActive(false);
            message.transform.parent.gameObject.SetActive(false);
            endingMenu.SetActive(true);
        }

        void ShowPlayerIdle()
        {
            playerArtwork.sprite = playerFlipFrames[0];
            playerArtwork.flipX = facingLeft;
        }

        void Refresh()
        {
            status.text = $"Wave {wave + 1} / {tablesPerWave.Length}     Tables remaining: {remaining}     Time: {Mathf.CeilToInt(Mathf.Max(0, CurrentLimit - elapsed))}s";
            if (preparedTable && !preparedTable.Overturned)
            {
                int kind = preparedTable.Role == 1 ? 2 : preparedTable.Kind;
                if (preparedTable.Role == 2 && tables.Exists(t => t && t != preparedTable && !t.Overturned && Vector2.Distance(t.transform.position, preparedTable.transform.position) < 160))
                    message.text = "Scribe: clear nearby merchants first";
                else if (kind == 4)
                    message.text = !timingStarted ? "Press Space to start timing" : $"HP Table  {timingHits}/{priestTimingHits}   {(PriestTimingOpen && !timingPressedThisCycle ? "<color=#97E59B>PRESS SPACE</color>" : "Wait...")}";
                else if (kind == 2) message.text = $"Tap Space  {pressProgress}/{resistedPresses}";
                else if (kind == 3) message.text = $"{(holdProgress < RequiredHoldSeconds(kind) * .5f ? "Lift" : "Tip")}  Hold Space  {holdProgress:0.0}/{RequiredHoldSeconds(kind):0.0}s";
                else if (kind == 1) message.text = $"Hold Space  {holdProgress:0.0}/{RequiredHoldSeconds(kind):0.0}s";
                else message.text = "Press Space";
            }
            else message.text = remaining == 0 ? "Wave cleared" : "WASD / Arrows  Move     Space  Overturn table     R  Restart";
        }
    }
}
