using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

namespace CrossTheLine.Minigames.Temple
{
    public sealed class TempleClearingGame : MonoBehaviour
    {
        public enum Role { Cow, Sheep, Dove, CowOwner, MoneyChanger, Scribe, Pharisee, HighPriest, SheepOwner, DoveOwner }
        public enum Phase { Introduction, Active, Intermission, Failed, Complete }

        [Serializable]
        public sealed class Wave
        {
            [Min(1)] public int sets = 1;
            public Role[] additionalPeople;
            public bool walkInFromAlternatingSides;
            public bool lastGroupEntersFromRight;
            public bool separateDovesAndMerchants;
            public bool herdAnimalsAboveMerchants;
            public Role[] arrivalOrder;
            [Min(0)] public float finalHighPriestStanceDelay;
            [Min(0)] public float specialistEntryGap;
            [Range(.2f, 1f)] public float retreatDistanceScale = 1f;
            [Min(0)] public int entryBatchSize;
            [Min(0)] public float entryBatchInterval;
            public Vector3Int arrivalGroupSizes;
            [Min(0)] public int fourthArrivalGroupSize;
            [Min(1)] public float timeLimit = 150;
            [Min(0)] public float lastArrival = 105;
            [Range(2, 5)] public int arrivalGroups = 2;
        }

        [Serializable]
        public sealed class Appearance
        {
            public Sprite[] sprites;
            [Min(1), Tooltip("퇴장하기까지 필요한 체력. 채찍 피해량과 함께 적용됩니다.")] public int resistance = 2;
            [Min(.1f)] public float exitSpeed = 2;
        }

        [Header("Wave and Actor Configuration")]
        [SerializeField] TempleCrowdConfiguration crowdConfiguration;
        [HideInInspector] public Wave[] waves;
        [HideInInspector] public Appearance[] appearances;
        [SerializeField, Min(1f)] float specialAbilityCooldownSeconds = 7f;
        [SerializeField, Range(0f, 1f)] float repeatSpecialAbilityChance = .85f;
        [SerializeField] Sprite doveFlightSprite;
        [SerializeField] Sprite[] cowIdle, sheepIdle, cowOwnerIdle, sheepOwnerIdle, doveOwnerIdle;
        [SerializeField] Sprite[] moneyChangerIdle, scribeIdle, phariseeIdle, highPriestIdle;
        [SerializeField, Min(.02f)] float idleFrameSeconds = .18f;
        [SerializeField] TempleCrowdActor.Movement merchantWalk, cowWalk, sheepWalk, doveFlight;
        [SerializeField] TempleCrowdActor.Movement sheepOwnerWalk, doveOwnerWalk, moneyChangerWalk;
        [SerializeField] TempleCrowdActor.Movement scribeWalk, phariseeWalk, highPriestWalk;
        [SerializeField, Min(1)] int releasedDoveHp = 3;
        public Transform player, exit, crowdRoot;
        public RectTransform exitMarker;
        public Camera sceneCamera;
        public SpriteRenderer playerArt;
        [SerializeField] Sprite[] playerWalkFrames;
        [SerializeField] float[] playerWalkFrameSeconds;
        Sprite playerIdleSprite;
        int playerWalkFrame;
        float playerWalkElapsed;
        public Sprite whipSprite;
        [SerializeField] Sprite guardPaymentCoin;
        [SerializeField] Sprite scribePaper, highPriestBarrier, waitingBarrier;
        [Header("Hit Drops")]
        [SerializeField] Sprite featherDrop, cowSkinDrop, woolDrop, silverDrop, goldDrop, goldPouchDrop, paperDrop;
        [SerializeField] Sprite[] jewelDrops;
        [SerializeField] AudioClip coinDropSound, goldPouchDropSound;
        [SerializeField, Range(0, 1)] float coinDropVolume = .65f, goldPouchDropVolume = .65f;
        [SerializeField, Min(.01f)] float hitDropSize = .28f;
        readonly List<HitDrop> hitDrops = new();

        struct HitDrop
        {
            public SpriteRenderer Art;
            public Vector2 Origin;
            public float Drift, Spin, Elapsed;
        }
        [SerializeField, Min(0)] float highPriestBarrierSeconds = 1.3f;
        [SerializeField] Sprite[] whipSwingFrames;
        [SerializeField, Tooltip("재생 순서대로 지정하는 채찍 프레임별 지속 시간(초).")]
        float[] whipFrameSeconds = { .10f, .065f, .045f, .03f, .025f, .038f, .065f, .13f };
        const int WhipImpactFrame = 3;
        const int WhipFirstContactFrame = 2;
        [SerializeField] Vector2 whipHandAnchor = new Vector2(.75f, .44f);
        public TempleCrowdActor actorPrefab;
        public Rect playBounds = new Rect(-7.5f,-3.6f,15,4.8f);
        public TMP_Text heading, status, message;
        [SerializeField] GameObject introductionPanel;
        [SerializeField] TempleEndingView endingPanel;
        [SerializeField] TempleStorySequence story;
        [Min(.1f)] public float moveSpeed = 4;
        [Min(.1f)] public float attackCooldown = .55f;
        [Min(0)] public float strikeDelay = .16f;
        [Min(.1f)] public float attackRange = 2.4f;
        [Min(.05f)] public float swingDuration = .18f;
        [Min(1)] public int whipDamage = 1;
        public Animator attackAnimator;
        [Header("Whip Impact")]
        [SerializeField, Min(0f)] float hitStopSeconds;
        [SerializeField, Min(0f)] float hitSlowSeconds;
        [SerializeField, Range(.1f, 1f)] float hitSlowSpeed = .32f;
        [SerializeField, Min(0f)] float hitKnockbackDistance = .6f;
        Material whipHitFlashMaterial;
        float hitStopRemaining, hitSlowRemaining;
        [Header("Temple Sound Effects")]
        [SerializeField] AudioClip fightMusic;
        [SerializeField, Range(0,1)] float fightMusicVolume = .18f;
        public AudioSource attackAudio;
        public AudioClip attackClip;
        public AudioClip waveClearClip, clockClip, doveClip, doveFlyingClip;
        [SerializeField] AudioClip clearClip;
        public AudioClip[] cowClips, sheepClips;
        [Min(0)] public float clockWarningSeconds = 10;
        [SerializeField, Range(0, 1)] float whipSoundVolume = .32f;
        [SerializeField, Range(0, 1)] float waveClearVolume = .65f;
        [SerializeField, Range(0, 1)] float clockWarningVolume = .4f;
        [SerializeField, Range(0, 1)] float animalHitVolume = .65f;
        [SerializeField, Range(0, 1)] float animalAmbientVolume = .55f;
        [SerializeField, Range(0, 1)] float guardAnimalVolume = .6f;
        [Min(.5f)] public float animalCallInterval = 2.5f;
        MinigameAudio musicPlayback, attackPlayback;

        public Phase State { get; private set; }
        public int WaveIndex { get; private set; }
        public int Remaining => arrivals.Count - spawned + crowd.Count;
        public int InCourtyard => crowd.Count;
        public int Incoming => arrivals.Count - spawned;
        bool OnlyDepartingActors => Incoming == 0 && crowd.Count > 0 && crowd.TrueForAll(actor => actor.IsLeaving);
        public float WaveElapsed { get; private set; }
        float runElapsed;
        int peopleExited;
        readonly int[] animalsExited = new int[3];
        readonly List<Role> arrivals = new();
        readonly List<TempleCrowdActor> crowd = new();
        int spawned;
        int groupsSpawned, releasingGroupStart;
        float nextEntryBatchAt;
        bool releasingGroup;
        sealed class GuardCall
        {
            public TempleCrowdActor Merchant, Animal, Owner;
            public SpriteRenderer Coin, Shield;
            public Vector2 Start;
            public float Elapsed, ExpiresAt;
            public bool Paid;
        }

        sealed class PaperDelivery
        {
            public TempleCrowdActor Sender, Recipient;
            public SpriteRenderer Art, Shield;
            public Vector2 Start;
            public float Elapsed;
            public bool Delivered;
        }

        sealed class PriestBarrier
        {
            public TempleCrowdActor Priest;
            public SpriteRenderer Art;
            public float ExpiresAt;
        }

        sealed class CrowdPassage
        {
            public TempleCrowdActor Leader;
            public Vector2 Origin, Center, Beyond, Forward, Across;
            public List<TempleCrowdActor> Waiting;
            public int FirstSideCount;
            public readonly SpriteRenderer[] PathMarks = new SpriteRenderer[4];
        }

        sealed class BarrierBurst
        {
            public readonly SpriteRenderer[] Sparks = new SpriteRenderer[5];
            public Vector2 Origin;
            public float Elapsed;
        }

        readonly List<GuardCall> guardCalls = new();
        readonly List<PaperDelivery> paperDeliveries = new();
        readonly List<PriestBarrier> priestBarriers = new();
        readonly List<CrowdPassage> crowdPassages = new();
        readonly List<BarrierBurst> barrierBursts = new();
        const float GuardPaymentCueSeconds = .1f;
        const float GuardPaymentSeconds = .4f;
        const float BarrierSparkSeconds = .22f;
        Sprite barrierSparkSprite;

        float lastGroupTime;
        const int EarlyArrivalThreshold = 2;
        const float MinimumGroupGap = 2;
        bool clockWarningPlayed;
        float nextCrowdSound;
        float nextAnimalCall;
        int nextCallingRole;
        float transition, cooldown, attackTime = -1;
        float finalExitHold;
        Vector2 facing = Vector2.right, strikeFacing;
        SpriteRenderer whipArt;
        SpriteRenderer swingArtwork;
        WhipContactData whipContact;
        [Serializable] sealed class WhipContactData { public WhipContactFrame[] frames; }
        [Serializable] sealed class WhipContactFrame { public WhipContactRun[] runs; }
        [Serializable] struct WhipContactRun { public int x, y, width; }
        const int WorldHeight = 180;
        RenderTexture worldTexture;
        UnityEngine.UI.RawImage worldImage;
        readonly HashSet<TempleCrowdActor> struck = new();
        // Centerline of the authored rope, normalized to the imported sprite rectangle.
        static readonly Vector2[] Rope = {
            new(.05f,.14f), new(.28f,.39f), new(.13f,.65f), new(.48f,.93f),
            new(.80f,.78f), new(.89f,.46f), new(.81f,.07f)
        };

        void Start()
        {
            var whipFlashShader = Resources.Load<Shader>("Temple/WhipHitWhite");
            if (whipFlashShader) whipHitFlashMaterial = new Material(whipFlashShader);
            CreatePixelView();
            if (playerArt) playerIdleSprite = playerArt.sprite;
            if (sceneCamera && playerArt && playerArt.sprite)
                playerArt.transform.localScale = Vector3.one * (playerArt.sprite.pixelsPerUnit * WorldPixelSize);
            if (whipSprite)
            {
                var visual = new GameObject("Whip Swing");
                visual.transform.SetParent(player, false);
                whipArt = visual.AddComponent<SpriteRenderer>();
                whipArt.sprite = whipSprite;
                whipArt.sharedMaterial = playerArt.sharedMaterial;
                whipArt.sortingLayerID = playerArt.sortingLayerID;
                whipArt.enabled = false;
            }
            if (whipSwingFrames is { Length: 8 })
            {
                var contact = Resources.Load<TextAsset>("Minigame3/TempleWhipContact");
                if (contact) whipContact = JsonUtility.FromJson<WhipContactData>(contact.text);
                var visual = new GameObject("Authored Whip Swing");
                visual.transform.SetParent(player, false);
                swingArtwork = visual.AddComponent<SpriteRenderer>();
                swingArtwork.sharedMaterial = playerArt.sharedMaterial;
                swingArtwork.sortingLayerID = playerArt.sortingLayerID;
                swingArtwork.enabled = false;
            }
            Refresh();
            if (story)
            {
                if (introductionPanel) introductionPanel.SetActive(false);
                story.PlayOpening(this);
            }
        }

        void Awake()
        {
            if (!crowdConfiguration) return;
            if (crowdConfiguration.wavePrefabs is { Length: > 0 } wavePrefabs &&
                Array.TrueForAll(wavePrefabs, prefab => prefab && prefab.wave != null))
                waves = Array.ConvertAll(wavePrefabs, prefab => prefab.wave);
            else if (crowdConfiguration.waves is { Length: > 0 })
                waves = crowdConfiguration.waves;
            if (crowdConfiguration.appearances?.Length == Enum.GetValues(typeof(Role)).Length)
                appearances = crowdConfiguration.appearances;
        }

        float WorldPixelSize => sceneCamera.orthographicSize * 2 / WorldHeight;

        void LateUpdate()
        {
            if (!sceneCamera) return;
            if (playerArt) AlignArtwork(playerArt, player.position, .675f, sceneCamera.transform.position, WorldPixelSize);
            if (swingArtwork && swingArtwork.enabled)
            {
                var bounds = playerArt.bounds;
                var restFrame = whipSwingFrames[7];
                var restBounds = restFrame.bounds;
                float scale = restFrame.pixelsPerUnit * WorldPixelSize;
                float centerX = swingArtwork.flipX ? -restBounds.center.x : restBounds.center.x;
                swingArtwork.transform.position = new Vector3(bounds.center.x - centerX * scale,
                    bounds.min.y - restBounds.min.y * scale, playerArt.transform.position.z);
                swingArtwork.sortingOrder = playerArt.sortingOrder;
            }
            foreach (var actor in crowd) actor.AlignPixels(sceneCamera.transform.position, WorldPixelSize);
            if (!exit || !exitMarker) return;
            var canvas = exitMarker.GetComponentInParent<Canvas>().rootCanvas;
            var uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var center = exitMarker.TransformPoint(exitMarker.rect.center);
            var screen = RectTransformUtility.WorldToScreenPoint(uiCamera, center);
            var depth = sceneCamera.WorldToViewportPoint(exit.position).z;
            if (worldImage && RectTransformUtility.ScreenPointToLocalPointInRectangle(worldImage.rectTransform, screen, uiCamera, out var local))
            {
                var rect = worldImage.rectTransform.rect;
                var viewport = new Vector3((local.x - rect.xMin) / rect.width, (local.y - rect.yMin) / rect.height, depth);
                exit.position = sceneCamera.ViewportToWorldPoint(viewport);
            }
            else
            {
                exit.position = sceneCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, depth));
            }
        }

        internal static void AlignArtwork(SpriteRenderer art, Vector3 anchor, float footOffset, Vector3 gridOrigin, float pixelSize)
        {
            if (!art.sprite) return;
            Bounds bounds = art.bounds;
            float left = anchor.x - bounds.extents.x;
            float bottom = anchor.y - footOffset;
            left = gridOrigin.x + Mathf.Round((left - gridOrigin.x) / pixelSize) * pixelSize;
            bottom = gridOrigin.y + Mathf.Round((bottom - gridOrigin.y) / pixelSize) * pixelSize;
            art.transform.position += new Vector3(left - bounds.min.x, bottom - bounds.min.y);
        }

        void CreatePixelView()
        {
            if (!sceneCamera || !heading || !heading.canvas) return;
            worldTexture = new RenderTexture(320, WorldHeight, 24)
            {
                name = "Temple World 320x180",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            worldTexture.Create();
            sceneCamera.allowMSAA = false;
            sceneCamera.targetTexture = worldTexture;

            // The overlay shows the pixel texture, but Display 1 still needs a screen camera.
            var display = new GameObject("Temple Display Camera", typeof(Camera)).GetComponent<Camera>();
            display.transform.SetParent(transform, false);
            display.targetDisplay = sceneCamera.targetDisplay;
            display.depth = sceneCamera.depth - 1;
            display.cullingMask = 0;
            display.clearFlags = CameraClearFlags.SolidColor;
            display.backgroundColor = Color.black;
            display.orthographic = true;
            display.allowHDR = false;
            display.allowMSAA = false;
            display.useOcclusionCulling = false;

            var view = new GameObject("Temple Pixel View", typeof(RectTransform), typeof(UnityEngine.UI.RawImage), typeof(UnityEngine.UI.AspectRatioFitter));
            view.transform.SetParent(heading.canvas.rootCanvas.transform, false);
            view.transform.SetAsFirstSibling();
            worldImage = view.GetComponent<UnityEngine.UI.RawImage>();
            worldImage.texture = worldTexture;
            worldImage.raycastTarget = false;
            var fit = view.GetComponent<UnityEngine.UI.AspectRatioFitter>();
            fit.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 320f / 180f;
        }

        void OnDisable()
        {
            musicPlayback?.Stop();
            ClearWhipImpact();
        }

        void ClearWhipImpact()
        {
            hitStopRemaining = hitSlowRemaining = 0;
            UpdateWhipAnimationSpeed();
        }

        void StartWhipImpact()
        {
            if (hitStopRemaining > 0) return;
            hitStopRemaining = hitStopSeconds;
            hitSlowRemaining = hitSlowSeconds;
            UpdateWhipAnimationSpeed();
        }

        void UpdateWhipAnimationSpeed()
        {
            if (attackAnimator)
                attackAnimator.speed = hitStopRemaining > 0 ? 0 : hitSlowRemaining > 0 ? hitSlowSpeed : 1;
        }

        void OnDestroy()
        {
            if (whipHitFlashMaterial) Destroy(whipHitFlashMaterial);
            if (barrierSparkSprite) Destroy(barrierSparkSprite);
            if (!worldTexture) return;
            if (sceneCamera && sceneCamera.targetTexture == worldTexture) sceneCamera.targetTexture = null;
            if (worldImage) Destroy(worldImage.gameObject);
            worldTexture.Release();
            Destroy(worldTexture);
        }

        void Update()
        {
            if (State == Phase.Failed && defeatMenu) return;
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (PuzzleCompletion.ClearPressed && State != Phase.Failed && State != Phase.Complete)
            {
                CompleteRun(true);
                return;
            }
            if (story && (State == Phase.Introduction || State == Phase.Complete))
            {
                if (InteractionInput.ConfirmPressed(keyboard)) story.Advance();
                return;
            }
            int testWave = ReadWaveShortcut(keyboard);
            if (testWave >= 0 && testWave < waves.Length)
            {
                StartRun(testWave);
                return;
            }
            if (State == Phase.Introduction && keyboard.enterKey.wasPressedThisFrame) Begin();
            if ((State == Phase.Failed || State == Phase.Complete) && keyboard.rKey.wasPressedThisFrame) Begin();
            Vector2 move = new Vector2(
                (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1 : 0),
                (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1 : 0));
            Tick(Time.deltaTime, move, keyboard.spaceKey.wasPressedThisFrame);
        }

        static int ReadWaveShortcut(Keyboard keyboard)
        {
            if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame) return 0;
            if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame) return 1;
            if (keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame) return 2;
            if (keyboard.digit4Key.wasPressedThisFrame || keyboard.numpad4Key.wasPressedThisFrame) return 3;
            if (keyboard.digit5Key.wasPressedThisFrame || keyboard.numpad5Key.wasPressedThisFrame) return 4;
            return -1;
        }

        GameOverMenu defeatMenu;

        public void Begin()
        {
            if (defeatMenu) defeatMenu.Close();
            defeatMenu = null;
            StartRun(0);
        }

        void StartRun(int waveIndex)
        {
            if (story) story.HideTableau();
            if (introductionPanel) introductionPanel.SetActive(false);
            if (endingPanel) endingPanel.gameObject.SetActive(false);
            SetGameplayVisible(true);
            runElapsed = 0;
            peopleExited = 0;
            Array.Clear(animalsExited, 0, animalsExited.Length);
            foreach (var actor in crowd)
            {
                if (!actor) continue;
                actor.gameObject.SetActive(false);
                Destroy(actor.gameObject);
            }
            crowd.Clear();
            WaveIndex = waveIndex;
            player.position = story ? story.StartPosition : new Vector3(-5,-2);
            facing = Vector2.right;
            if (playerArt) playerArt.flipX = false;
            UpdatePlayerWalk(0, false);
            StartWave();
            musicPlayback ??= new MinigameAudio(gameObject);
            musicPlayback.SetMusic(fightMusic, fightMusicVolume);
        }

        internal void SetGameplayVisible(bool visible)
        {
            heading.transform.parent.gameObject.SetActive(visible);
            status.transform.parent.gameObject.SetActive(visible);
            message.transform.parent.gameObject.SetActive(visible);
            if (exitMarker) exitMarker.gameObject.SetActive(visible);
        }

        public void ContinueAfterResults()
        {
            if (State == Phase.Complete && story) story.ContinueAfterResults();
        }

        void CompleteRun(bool forced = false)
        {
            if (State == Phase.Complete) return;
            State = Phase.Complete;
            if (forced)
            {
                ClearSpecialEffects();
                ClearGuardPayment();
                foreach (var actor in crowd)
                    if (actor) { actor.gameObject.SetActive(false); Destroy(actor.gameObject); }
                crowd.Clear();
                arrivals.Clear();
                spawned = 0;
                WaveIndex = waves.Length - 1;
            }
            EndSwing();
            if (attackAudio) attackAudio.Stop();
            musicPlayback ??= new MinigameAudio(gameObject);
            musicPlayback.Stop();
            musicPlayback.PlayEffect(clearClip ? clearClip : waveClearClip, waveClearVolume);
            if (story)
            {
                story.HideTableau();
                SetGameplayVisible(false);
                story.ResultsReady(endingPanel);
            }
            if (introductionPanel) introductionPanel.SetActive(false);
            if (endingPanel) endingPanel.Show(runElapsed, WaveIndex + 1, waves.Length, peopleExited, animalsExited);
            Refresh();
        }

        void StartWave(bool continuing = false)
        {
            ClearWhipImpact();
            arrivals.Clear();
            var wave = waves[WaveIndex];
            for (int i = 0; i < wave.sets; i++)
                arrivals.AddRange(new[]{ Role.Cow, Role.Sheep, Role.Dove });
            arrivals.Insert(0, Role.CowOwner);
            arrivals.Insert(2, Role.SheepOwner);
            arrivals.Insert(4, Role.DoveOwner);
            if (wave.additionalPeople != null) arrivals.AddRange(wave.additionalPeople);
            if (wave.arrivalOrder is { Length: > 0 })
            {
                arrivals.Clear();
                arrivals.AddRange(wave.arrivalOrder);
            }
            spawned = 0;
            groupsSpawned = 0;
            releasingGroup = false;
            ClearSpecialEffects();
            ClearGuardPayment();
            lastGroupTime = 0;
            WaveElapsed = finalExitHold = 0;
            if (!continuing) cooldown = 0;
            clockWarningPlayed = false;
            nextCrowdSound = 0;
            nextAnimalCall = .45f;
            nextCallingRole = 0;
            if (!continuing) EndSwing();
            State = Phase.Active;
            SpawnArrivals();
            Refresh();
        }

        public void Tick(float dt, Vector2 move, bool attack)
        {
            float stopped = Mathf.Min(hitStopRemaining, dt);
            hitStopRemaining -= stopped;
            float slowed = Mathf.Min(hitSlowRemaining, dt - stopped);
            hitSlowRemaining -= slowed;
            UpdateWhipAnimationSpeed();
            AdvanceHitDrops(dt);
            if (stopped > 0 && stopped >= dt) return;
            dt -= stopped + slowed * (1f - hitSlowSpeed);
            if (State == Phase.Intermission)
            {
                runElapsed += dt;
                AdvancePlayer(dt, move, attack);
                if ((transition -= dt) <= 0) { WaveIndex++; StartWave(continuing: true); }
                return;
            }
            if (State != Phase.Active) return;

            if (finalExitHold > 0)
            {
                runElapsed += dt;
                finalExitHold -= dt;
                if (finalExitHold <= 0)
                {
                    CompleteRun();
                }
                return;
            }

            if (!OnlyDepartingActors)
                WaveElapsed = Mathf.Min(WaveElapsed + dt, waves[WaveIndex].timeLimit);
            AdvanceGuardPayment(dt);
            AdvanceSpecialEffects(dt);
            runElapsed += dt;
            AdvancePlayer(dt, move, attack);
            if (hitStopRemaining > 0) return;

            bool finalWave = WaveIndex + 1 == waves.Length;
            for (int i = crowd.Count - 1; i >= 0; i--)
                if (crowd[i].Advance(dt, finalWave && crowd[i].Role == Role.HighPriest
                    ? exit.position + Vector3.left * .65f : exit.position))
                {
                    int role = (int)crowd[i].Role;
                    if (role < animalsExited.Length) animalsExited[role]++;
                    else peopleExited++;
                    Destroy(crowd[i].gameObject);
                    crowd.RemoveAt(i);
                }
            SpawnArrivals();
            if (Remaining == 0)
            {
                if (finalWave) finalExitHold = .5f;
                else
                {
                    State = Phase.Intermission;
                    transition = .65f;
                }
                if (attackAudio) attackAudio.Stop();
                PlaySound(waveClearClip, waveClearVolume);

            }
            else if (!OnlyDepartingActors && WaveElapsed >= waves[WaveIndex].timeLimit)
            {
                ClearGuardPayment();
                ClearSpecialEffects();
                State = Phase.Failed;
                musicPlayback?.Stop();
                if (attackAudio) attackAudio.Stop();
                defeatMenu = GameOverMenu.Open(Begin);
                if (defeatMenu) defeatMenu.EnableChoices();
            }
            else if (!OnlyDepartingActors && !clockWarningPlayed && clockWarningSeconds > 0 && waves[WaveIndex].timeLimit - WaveElapsed <= clockWarningSeconds)
            {
                clockWarningPlayed = true;
                PlaySound(clockClip, clockWarningVolume);
            }
            if (State == Phase.Active) PlayAmbientAnimalCall();
            if (State != Phase.Active && State != Phase.Intermission)
            {
                EndSwing();
                UpdatePlayerWalk(0, false);
            }
            Refresh();
        }

        void AdvancePlayer(float dt, Vector2 move, bool attack)
        {
            cooldown = Mathf.Max(0, cooldown - dt);
            move = Vector2.ClampMagnitude(move, 1);
            if (attackTime < 0 && move.sqrMagnitude > .01f)
            {
                facing = move.normalized;
                if (Mathf.Abs(move.x) > .01f) playerArt.flipX = move.x < 0;
            }
            if (attack && cooldown <= 0 && attackTime < 0 && whipArt)
            {
                cooldown = Mathf.Max(attackCooldown, strikeDelay + swingDuration);
                attackTime = 0;
                strikeFacing = facing;
                struck.Clear();
                if (attackAnimator) attackAnimator.SetTrigger("Attack");
            }
            Vector3 previousPosition = player.position;
            if (attackTime < 0)
            {
                var position = (Vector2)player.position + move * (moveSpeed * dt);
                position.x = Mathf.Clamp(position.x, playBounds.xMin, playBounds.xMax);
                position.y = Mathf.Clamp(position.y, playBounds.yMin, playBounds.yMax);
                player.position = position;
            }
            UpdatePlayerWalk(dt, attackTime < 0 && (player.position - previousPosition).sqrMagnitude > 0);
            playerArt.sortingOrder = Mathf.RoundToInt(-player.position.y * 20);
            AdvanceSwing(dt);
        }

        void UpdatePlayerWalk(float dt, bool moving)
        {
            if (!playerArt || !playerIdleSprite) return;
            Sprite sprite = playerIdleSprite;
            if (moving && playerWalkFrames is { Length: > 0 })
            {
                sprite = playerWalkFrames[playerWalkFrame];
                playerWalkElapsed += dt;
                float duration = WalkFrameDuration(playerWalkFrame);
                while (playerWalkElapsed >= duration)
                {
                    playerWalkElapsed -= duration;
                    playerWalkFrame = (playerWalkFrame + 1) % playerWalkFrames.Length;
                    duration = WalkFrameDuration(playerWalkFrame);
                }
            }
            else
            {
                playerWalkFrame = 0;
                playerWalkElapsed = 0;
            }
            if (!sprite || playerArt.sprite == sprite) return;
            playerArt.sprite = sprite;
            if (sceneCamera)
                playerArt.transform.localScale = Vector3.one * (sprite.pixelsPerUnit * WorldPixelSize);
        }

        float WalkFrameDuration(int index) =>
            playerWalkFrameSeconds != null && index < playerWalkFrameSeconds.Length
                ? Mathf.Max(.01f, playerWalkFrameSeconds[index]) : .1f;

        void EndSwing()
        {
            attackTime = -1;
            if (whipArt) whipArt.enabled = false;
            if (swingArtwork)
            {
                swingArtwork.enabled = false;
                playerArt.forceRenderingOff = false;
            }
        }

        Vector2 RopePoint(Vector2 point)
        {
            var bounds = whipSprite.bounds;
            return (Vector2)bounds.min + Vector2.Scale(point, bounds.size);
        }

        void PoseWhip(float sweep, float extension)
        {
            var pose = whipArt.transform;
            float headingAngle = Vector2.SignedAngle(Vector2.up, strikeFacing);
            pose.rotation = Quaternion.Euler(0, 0, headingAngle + sweep);
            float scale = attackRange / (whipSprite.bounds.size.y * .79f);
            pose.localScale = new Vector3(scale * .62f, scale * extension, 1);
            if (sceneCamera) AlignArtwork(playerArt, player.position, .675f, sceneCamera.transform.position, WorldPixelSize);
            Bounds body = playerArt.bounds;
            float gripX = playerArt.flipX ? 1 - whipHandAnchor.x : whipHandAnchor.x;
            var hand = new Vector3(Mathf.Lerp(body.min.x, body.max.x, gripX),
                Mathf.Lerp(body.min.y, body.max.y, whipHandAnchor.y), playerArt.transform.position.z);
            pose.position = hand - pose.TransformVector(RopePoint(Rope[0]));
            whipArt.sortingOrder = playerArt.sortingOrder + 1;
            whipArt.enabled = !swingArtwork;
        }

        void AdvanceSwing(float dt)
        {
            if (attackTime < 0) return;
            if (swingArtwork)
            {
                AdvanceAuthoredSwing(dt);
                return;
            }

            float before = attackTime;
            attackTime += dt;
            float strikeEnd = strikeDelay + swingDuration;
            if (attackTime < strikeDelay)
            {
                float ready = Mathf.Clamp01(attackTime / Mathf.Max(.001f, strikeDelay));
                PoseWhip(Mathf.Lerp(-100, -50, ready), Mathf.Lerp(.35f, .85f, ready));
                return;
            }
            if (before < strikeDelay || before == 0) PlaySound(attackClip, whipSoundVolume);

            float from = Mathf.Clamp01((before - strikeDelay) / swingDuration);
            float to = Mathf.Clamp01((attackTime - strikeDelay) / swingDuration);
            int steps = Mathf.Max(1, Mathf.CeilToInt((to - from) * 12));
            for (int i = 0; i <= steps; i++)
            {
                float t = Mathf.Lerp(from, to, (float)i / steps);
                PoseWhip(Mathf.Lerp(-50, 52, t), 1f - .32f * t);
                HitVisibleRope();
            }

            if (attackTime >= strikeEnd) EndSwing();
        }

        void AdvanceAuthoredSwing(float dt)
        {
            float before = attackTime;
            attackTime += dt;
            float impactAt = WhipFrameStart(WhipImpactFrame);
            bool enteringImpact = before < impactAt && attackTime >= impactAt;
            if (enteringImpact)
            {
                // Keep the contact pose visible even when one update spans multiple frames.
                if (attackTime >= WhipFrameStart(WhipImpactFrame + 1)) attackTime = impactAt;
                PlaySound(attackClip, whipSoundVolume);
            }

            if (attackTime >= WhipFrameStart(WhipFirstContactFrame) && whipContact?.frames is { Length: 5 } contactFrames &&
                before < WhipFrameStart(WhipFirstContactFrame + contactFrames.Length))
            {
                AlignArtwork(playerArt, player.position, .675f, sceneCamera.transform.position, WorldPixelSize);
                for (int i = 0; i < contactFrames.Length; i++)
                {
                    int contactFrame = WhipFirstContactFrame + i;
                    if (attackTime < WhipFrameStart(contactFrame)) break;
                    if (before >= WhipFrameStart(contactFrame + 1)) continue;
                    ShowSwingFrame(contactFrame);
                    HitAuthoredWhip(contactFrames[i]);
                }
            }

            int frame = 0;
            while (frame < whipSwingFrames.Length && attackTime >= WhipFrameStart(frame + 1))
                frame++;

            if (frame == whipSwingFrames.Length) EndSwing();
            else ShowSwingFrame(frame);
        }

        float WhipFrameStart(int frame)
        {
            float time = 0;
            for (int i = 0; i < frame; i++)
                time += whipFrameSeconds != null && i < whipFrameSeconds.Length
                    ? Mathf.Max(.01f, whipFrameSeconds[i]) : .05f;
            return time;
        }

        void HitAuthoredWhip(WhipContactFrame frame)
        {
            var body = playerArt.bounds;
            float pixel = WorldPixelSize;
            Vector2 origin = new Vector2(body.center.x, body.min.y);
            foreach (var actor in crowd)
            {
                if (!actor || actor.IsLeaving || struck.Contains(actor)) continue;
                actor.AlignPixels(sceneCamera.transform.position, pixel, showFlinch: false);
                Bounds target = actor.artwork.bounds;
                // The whip sweeps around Jesus, including targets above him.
                Vector2 center = body.center;
                Vector2 nearest = target.ClosestPoint(new Vector3(center.x, center.y, target.center.z));
                if ((nearest - center).sqrMagnitude <= attackRange * attackRange)
                {
                    ApplyWhipPressure(actor);
                    continue;
                }
                foreach (var run in frame.runs)
                {
                    int x = swingArtwork.flipX ? -run.x - run.width : run.x;
                    Vector2 min = origin + new Vector2(x, run.y) * pixel;
                    Vector2 max = min + new Vector2(run.width, 1) * pixel;
                    if (max.x <= target.min.x || min.x >= target.max.x ||
                        max.y <= target.min.y || min.y >= target.max.y) continue;
                    ApplyWhipPressure(actor);
                    break;
                }
            }
        }

        void ShowSwingFrame(int frame)
        {
            if (!swingArtwork) return;
            var sprite = whipSwingFrames[frame];
            swingArtwork.sprite = sprite;
            swingArtwork.flipX = Mathf.Abs(strikeFacing.x) > .01f ? strikeFacing.x < 0 : playerArt.flipX;
            swingArtwork.transform.localScale = Vector3.one * (sprite.pixelsPerUnit * WorldPixelSize);
            swingArtwork.enabled = true;
            playerArt.forceRenderingOff = true;
        }

        void HitVisibleRope()
        {
            var pose = whipArt.transform;
            foreach (var actor in crowd)
            {
                if (!actor || struck.Contains(actor)) continue;
                actor.AlignPixels(sceneCamera.transform.position, WorldPixelSize, showFlinch: false);
                var target = actor.artwork.bounds;
                Vector2 center = target.center;
                float radius = Mathf.Max(.14f, Mathf.Min(target.extents.x, target.extents.y) + .12f);
                Vector2 start = pose.TransformPoint(RopePoint(Rope[0]));
                for (int i = 1; i < Rope.Length; i++)
                {
                    Vector2 end = pose.TransformPoint(RopePoint(Rope[i]));
                    Vector2 segment = end - start;
                    float along = Mathf.Clamp01(Vector2.Dot(center - start, segment) / Mathf.Max(.0001f, segment.sqrMagnitude));
                    if ((center - (start + along * segment)).sqrMagnitude <= radius * radius)
                    {
                        ApplyWhipPressure(actor);
                        break;
                    }
                    start = end;
                }
            }
        }

        void ApplyWhipPressure(TempleCrowdActor actor)
        {
            struck.Add(actor);
            var barrier = priestBarriers.Find(effect => effect.Priest == actor && WaveElapsed < effect.ExpiresAt);
            if (barrier != null)
            {
                StartWhipImpact();
                return;
            }

            if (guardCalls.Exists(effect => effect.Merchant == actor && effect.Animal && !effect.Animal.IsLeaving &&
                (!effect.Paid || effect.Animal.IsEntering) && (!effect.Paid || WaveElapsed < effect.ExpiresAt)) ||
                paperDeliveries.Exists(effect => effect.Sender == actor && effect.Recipient && !effect.Recipient.IsLeaving &&
                    (!effect.Delivered || effect.Recipient.IsEntering)))
            {
                StartWhipImpact();
                return;
            }

            var call = guardCalls.Find(effect => effect.Merchant == actor && effect.Paid &&
                effect.Animal && !effect.Animal.IsLeaving && !effect.Animal.IsEntering && WaveElapsed < effect.ExpiresAt);
            if (call != null)
            {
                Vector2 towardPlayer = (player.position - actor.transform.position).normalized;
                Vector2 guardOffset = call.Animal.transform.position - actor.transform.position;
                float ahead = Vector2.Dot(guardOffset, towardPlayer);
                if (ahead > .25f && ahead <= 1.45f &&
                    (guardOffset - towardPlayer * ahead).sqrMagnitude < .45f * .45f)
                {
                    var guard = call.Animal;
                    RemoveSpecialSprite(ref call.Shield);
                    guardCalls.Remove(call);
                    if (struck.Add(guard) && ApplyActorPressure(guard))
                        PlayCrowdSound(guard, force: true);
                    return;
                }
            }

            if (!ApplyActorPressure(actor)) return;
            PlayCrowdSound(actor);
            TryUseSpecialAbility(actor);
        }

        void TryUseSpecialAbility(TempleCrowdActor actor)
        {
            if (!actor || !actor.HasTakenPressure || actor.IsLeaving ||
                WaveElapsed < actor.NextAbilityAt) return;
            if (actor.Role is not (Role.MoneyChanger or Role.Scribe or Role.Pharisee or Role.HighPriest)) return;
            if (actor.HasUsedSpecialAbility && repeatSpecialAbilityChance < 1f &&
                UnityEngine.Random.value >= repeatSpecialAbilityChance) return;

            bool activated;
            switch (actor.Role)
            {
                case Role.MoneyChanger: activated = CallAnimalGuard(actor); break;
                case Role.Scribe: activated = SendScribePaper(actor); break;
                case Role.Pharisee: activated = SplitCrowd(actor); break;
                case Role.HighPriest: activated = RaisePriestBarrier(actor); break;
                default: return;
            }

            if (!activated) return;
            actor.HasUsedSpecialAbility = true;
            actor.NextAbilityAt = WaveElapsed + Mathf.Max(1f, specialAbilityCooldownSeconds);
        }

        bool ApplyActorPressure(TempleCrowdActor actor)
        {
            float? waitingY = actor.Resistance - whipDamage == 1 ? FindExitWaitingY(actor) : null;
            if (!actor.ApplyPressure(playBounds, exit.position, player.position.x,
                waves[WaveIndex].retreatDistanceScale, waitingY, whipDamage)) return false;
            SpawnHitDrop(actor);
            Vector2 away = actor.transform.position - player.position;
            if (away.sqrMagnitude < .001f) away = strikeFacing;
            actor.ShowWhipFlash(whipHitFlashMaterial);
            actor.BeginWhipKnockback(KeepInsideCourtyard((Vector2)actor.transform.position + away.normalized * hitKnockbackDistance));
            StartWhipImpact();
            return true;
        }

        float FindExitWaitingY(TempleCrowdActor actor)
        {
            const int slots = 5;
            float bottom = playBounds.yMin + .55f;
            float top = playBounds.yMax - .55f;
            float bestY = bottom;
            int bestOccupancy = int.MaxValue;
            float bestTravel = float.PositiveInfinity;
            for (int i = 0; i < slots; i++)
            {
                float y = Mathf.Lerp(bottom, top, i / (float)(slots - 1));
                int occupancy = 0;
                foreach (var other in crowd)
                    if (other != actor && other.Resistance == 1 && Mathf.Abs(other.ExitWaitingY - y) < .3f)
                        occupancy++;
                float travel = Mathf.Abs(actor.transform.position.y - y);
                if (occupancy > bestOccupancy || (occupancy == bestOccupancy && travel >= bestTravel)) continue;
                bestOccupancy = occupancy;
                bestTravel = travel;
                bestY = y;
            }
            return bestY;
        }

        List<TempleCrowdActor> NearbyPeople(TempleCrowdActor leader, bool includeAnimals = false)
        {
            var nearby = crowd.FindAll(actor => actor && actor != leader && !actor.IsLeaving &&
                !actor.IsSplittingCrowd && (includeAnimals || (int)actor.Role >= (int)Role.CowOwner) &&
                (actor.transform.position - leader.transform.position).sqrMagnitude <= 36);
            nearby.Sort((a, b) => (a.transform.position - leader.transform.position).sqrMagnitude
                .CompareTo((b.transform.position - leader.transform.position).sqrMagnitude));
            return nearby;
        }

        Vector2 KeepInsideCourtyard(Vector2 point) => new Vector2(
            Mathf.Clamp(point.x, playBounds.xMin + .55f, playBounds.xMax - .55f),
            Mathf.Clamp(point.y, playBounds.yMin + .55f, playBounds.yMax - .55f));

        bool SendScribePaper(TempleCrowdActor scribe)
        {
            var nearby = NearbyPeople(scribe);
            var recipient = nearby.Find(person => !paperDeliveries.Exists(delivery => delivery.Recipient == person));
            if (!recipient || paperDeliveries.Exists(delivery => delivery.Sender == scribe)) return false;
            var delivery = new PaperDelivery
            {
                Sender = scribe,
                Recipient = recipient,
                Start = scribe.artwork.bounds.center,
                Art = CreateSpecialSprite("Scribe Paper", scribePaper, .45f),
                Shield = CreateWaitingShield(scribe)
            };
            if (delivery.Art) delivery.Art.transform.position = delivery.Start;
            paperDeliveries.Add(delivery);
            scribe.HoldPosition();
            return true;
        }

        bool SplitCrowd(TempleCrowdActor pharisee)
        {
            if (pharisee.IsSplittingCrowd) return false;
            var nearby = NearbyPeople(pharisee, includeAnimals: true);
            var group = new List<TempleCrowdActor>();
            foreach (var candidate in nearby)
            {
                Vector2 position = candidate.transform.position;
                var cluster = nearby.FindAll(actor => ((Vector2)actor.transform.position - position).sqrMagnitude <= 2.4f * 2.4f);
                if (cluster.Count > group.Count) group = cluster;
            }
            if (group.Count < 2) return false;
            Vector2 center = Vector2.zero;
            foreach (var person in group) center += (Vector2)person.transform.position;
            center = KeepInsideCourtyard(center / group.Count);
            pharisee.HoldPosition();
            Vector2 headingThrough = (center - (Vector2)pharisee.transform.position).normalized;
            if (headingThrough.sqrMagnitude < .01f) headingThrough = Vector2.up;
            Vector2 across = new Vector2(headingThrough.y, -headingThrough.x);
            group.Sort((a, b) => Vector2.Dot(a.transform.position, across).CompareTo(Vector2.Dot(b.transform.position, across)));
            var beyond = KeepInsideCourtyard(center + headingThrough * 2);
            if ((beyond - center).sqrMagnitude < .64f)
                beyond = KeepInsideCourtyard(center + (center.y > playBounds.center.y ? Vector2.down : Vector2.up) * 1.6f);
            pharisee.EnterCourtyard(center, continuation: beyond, crowdSplit: true);
            var passage = new CrowdPassage
            {
                Leader = pharisee,
                Origin = pharisee.transform.position,
                Center = center,
                Beyond = beyond,
                Forward = headingThrough,
                Across = across,
                Waiting = group,
                FirstSideCount = (group.Count + 1) / 2
            };
            for (int i = 0; i < passage.PathMarks.Length; i++)
            {
                var mark = CreateSpecialSprite("Pharisee Path Mark", EffectPixelSprite(), WorldPixelSize);
                mark.sortingOrder = -100;
                passage.PathMarks[i] = mark;
            }
            UpdatePassageMarks(passage, passage.Origin);
            crowdPassages.Add(passage);
            return true;
        }

        void AdvanceCrowdPassages()
        {
            for (int index = crowdPassages.Count - 1; index >= 0; index--)
            {
                var passage = crowdPassages[index];
                if (!passage.Leader || passage.Leader.IsLeaving || !passage.Leader.IsSplittingCrowd)
                {
                    ClearPassageMarks(passage);
                    crowdPassages.RemoveAt(index);
                    continue;
                }

                Vector2 position = passage.Leader.transform.position;
                UpdatePassageMarks(passage, position);
                if (Vector2.Dot(position - passage.Origin, passage.Forward) < .22f) continue;
                for (int i = 0; i < passage.Waiting.Count; i++)
                {
                    var actor = passage.Waiting[i];
                    if (!actor || actor.IsLeaving || actor.IsSplittingCrowd) continue;
                    Vector2 start = actor.transform.position;
                    if (Vector2.Dot(start - position, passage.Forward) > 1.25f ||
                        (start - position).sqrMagnitude > 3f * 3f)
                        continue;
                    float side = i < passage.FirstSideCount ? -1f : 1f;
                    float lateral = Vector2.Dot(start - passage.Center, passage.Across) * side;
                    float distance = Mathf.Max(1.75f, 2.2f + .55f * (i % 2) - lateral);
                    actor.HoldPosition();
                    actor.EnterCourtyard(KeepInsideCourtyard(start + passage.Across * (side * distance)), crowdSplit: true);
                    passage.Waiting[i] = null;
                }
            }
        }

        void UpdatePassageMarks(CrowdPassage passage, Vector2 position)
        {
            Vector2 target = Vector2.Dot(passage.Center - position, passage.Forward) > .18f
                ? passage.Center : passage.Beyond;
            Vector2 heading = (target - position).normalized;
            Vector2 perpendicular = new Vector2(heading.y, -heading.x);
            float remaining = Vector2.Distance(position, target);
            float pixel = WorldPixelSize;
            for (int i = 0; i < passage.PathMarks.Length; i++)
            {
                var mark = passage.PathMarks[i];
                float side = i % 2 == 0 ? -1f : 1f;
                float distance = .48f + (i / 2) * .47f;
                mark.enabled = remaining >= distance;
                if (!mark.enabled) continue;
                Vector2 tip = position + heading * distance;
                Vector2 tail = tip - heading * .19f + perpendicular * (side * .16f);
                Vector2 direction = tip - tail;
                mark.transform.SetPositionAndRotation((tip + tail) * .5f,
                    Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg));
                float spriteSize = mark.sprite.bounds.size.x;
                mark.transform.localScale = new Vector3(direction.magnitude / spriteSize, pixel * 1.6f / spriteSize, 1f);
                mark.color = new Color(1f, .75f, .37f, .7f);
            }
        }

        void ClearPassageMarks(CrowdPassage passage)
        {
            for (int i = 0; i < passage.PathMarks.Length; i++) RemoveSpecialSprite(ref passage.PathMarks[i]);
        }

        SpriteRenderer CreateWaitingShield(TempleCrowdActor actor)
        {
            var shield = CreateSpecialSprite("Waiting Invulnerability", waitingBarrier ? waitingBarrier : highPriestBarrier, 1.45f);
            UpdateWaitingShield(shield, actor);
            return shield;
        }

        void UpdateWaitingShield(SpriteRenderer shield, TempleCrowdActor actor)
        {
            if (!shield) return;
            AlignBarrierArtwork(shield, actor);
            shield.color = Color.white;
        }

        void AlignBarrierArtwork(SpriteRenderer barrier, TempleCrowdActor actor)
        {
            Bounds actorBounds = actor.artwork.bounds;
            Bounds spriteBounds = barrier.sprite.bounds;
            float pixel = WorldPixelSize;
            float nativeScale = barrier.sprite.pixelsPerUnit * pixel;
            Vector2 nativeSize = (Vector2)spriteBounds.size * nativeScale;
            float fit = Mathf.Max((actorBounds.size.x + pixel * 2f) / nativeSize.x,
                (actorBounds.size.y + pixel * 2f) / nativeSize.y);
            float scale = nativeScale * Mathf.Max(1, Mathf.CeilToInt(fit));
            Vector3 parentScale = barrier.transform.parent.lossyScale;
            barrier.transform.localScale = new Vector3(scale / Mathf.Abs(parentScale.x), scale / Mathf.Abs(parentScale.y), 1f);
            Vector3 min = actorBounds.center - spriteBounds.extents * scale;
            Vector3 origin = sceneCamera.transform.position;
            min.x = origin.x + Mathf.Round((min.x - origin.x) / pixel) * pixel;
            min.y = origin.y + Mathf.Round((min.y - origin.y) / pixel) * pixel;
            barrier.transform.position = new Vector3(min.x - spriteBounds.min.x * scale,
                min.y - spriteBounds.min.y * scale, actorBounds.center.z);
        }

        bool RaisePriestBarrier(TempleCrowdActor priest)
        {
            if (highPriestBarrierSeconds <= 0 || priestBarriers.Exists(effect => effect.Priest == priest)) return false;
            var barrier = new PriestBarrier
            {
                Priest = priest,
                ExpiresAt = WaveElapsed + highPriestBarrierSeconds,
                Art = CreateSpecialSprite("High Priest Barrier", highPriestBarrier, 1.9f)
            };
            if (barrier.Art)
            {
                barrier.Art.color = Color.white;
                AlignBarrierArtwork(barrier.Art, priest);
            }
            priestBarriers.Add(barrier);
            return true;
        }

        Sprite EffectPixelSprite()
        {
            if (!barrierSparkSprite)
                barrierSparkSprite = Sprite.Create(Texture2D.whiteTexture,
                    new Rect(0, 0, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height), Vector2.one * .5f);
            return barrierSparkSprite;
        }

        void BreakPriestBarrier(Vector2 center)
        {
            var burst = new BarrierBurst { Origin = center };
            for (int i = 0; i < burst.Sparks.Length; i++)
            {
                var spark = CreateSpecialSprite("Barrier Spark", EffectPixelSprite(), WorldPixelSize * 2);
                spark.color = new Color(1f, .88f, .25f);
                spark.transform.position = center;
                burst.Sparks[i] = spark;
            }
            barrierBursts.Add(burst);
        }

        void AdvanceBarrierSparks(float dt)
        {
            for (int index = barrierBursts.Count - 1; index >= 0; index--)
            {
                var burst = barrierBursts[index];
                burst.Elapsed += dt;
                float t = Mathf.Clamp01(burst.Elapsed / BarrierSparkSeconds);
                for (int i = 0; i < burst.Sparks.Length; i++)
                {
                    if (t >= 1)
                    {
                        RemoveSpecialSprite(ref burst.Sparks[i]);
                        continue;
                    }
                    float angle = i * Mathf.PI * 2 / burst.Sparks.Length;
                    var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    var offset = direction * (.35f + t * .7f);
                    float pixel = WorldPixelSize;
                    offset = new Vector2(Mathf.Round(offset.x / pixel), Mathf.Round(offset.y / pixel)) * pixel;
                    burst.Sparks[i].transform.position = burst.Origin + offset;
                    burst.Sparks[i].color = new Color(1f, .78f, .32f, 1f - t);
                }
                if (t >= 1) barrierBursts.RemoveAt(index);
            }
        }

        SpriteRenderer CreateSpecialSprite(string objectName, Sprite sprite, float size)
        {
            if (!sprite) return null;
            var art = new GameObject(objectName).AddComponent<SpriteRenderer>();
            art.transform.SetParent(transform);
            art.sprite = sprite;
            art.sortingOrder = 1000;
            art.transform.localScale = Vector3.one * (size / Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y));
            return art;
        }

        void SpawnHitDrop(TempleCrowdActor actor)
        {
            Sprite sprite = actor.Role switch
            {
                Role.Dove => featherDrop,
                Role.Cow => cowSkinDrop,
                Role.Sheep => woolDrop,
                Role.CowOwner or Role.SheepOwner or Role.DoveOwner => silverDrop,
                Role.MoneyChanger => goldDrop,
                Role.Pharisee => goldPouchDrop,
                Role.Scribe => paperDrop,
                Role.HighPriest when jewelDrops != null && jewelDrops.Length > 0
                    => jewelDrops[UnityEngine.Random.Range(0, jewelDrops.Length)],
                _ => null
            };
            var art = CreateSpecialSprite("Hit Drop", sprite, hitDropSize);
            if (!art) return;
            art.gameObject.layer = actor.artwork.gameObject.layer;
            art.sortingLayerID = actor.artwork.sortingLayerID;
            art.sharedMaterial = playerArt.sharedMaterial;
            Vector2 origin = actor.artwork.bounds.center;
            float side = origin.x >= player.position.x ? 1f : -1f;
            origin += new Vector2(side * .25f, .25f);
            art.transform.position = origin;
            hitDrops.Add(new HitDrop
            {
                Art = art,
                Origin = origin,
                Drift = UnityEngine.Random.Range(.65f, 1f) * side,
                Spin = UnityEngine.Random.Range(-175f, 175f)
            });
        }

        void AdvanceHitDrops(float dt)
        {
            const float lifetime = 1.1f;
            const float landingTime = .65f;
            for (int i = hitDrops.Count - 1; i >= 0; i--)
            {
                var drop = hitDrops[i];
                float previousElapsed = drop.Elapsed;
                drop.Elapsed += dt;
                if (previousElapsed < landingTime && drop.Elapsed >= landingTime)
                {
                    var sprite = drop.Art.sprite;
                    if (sprite == goldDrop || sprite == silverDrop) PlaySound(coinDropSound, coinDropVolume);
                    else if (sprite == goldPouchDrop) PlaySound(goldPouchDropSound, goldPouchDropVolume);
                }
                if (drop.Elapsed >= lifetime)
                {
                    RemoveSpecialSprite(ref drop.Art);
                    hitDrops.RemoveAt(i);
                    continue;
                }
                float t = Mathf.Clamp01(drop.Elapsed / landingTime);
                float height = .42f * 4f * t * (1f - t) - .28f * t;
                var rotation = Quaternion.Euler(0, 0, drop.Spin * t);
                Vector3 center = drop.Origin + new Vector2(drop.Drift * t, height);
                Vector3 pivotOffset = rotation * Vector3.Scale(drop.Art.sprite.bounds.center, drop.Art.transform.lossyScale);
                drop.Art.transform.SetPositionAndRotation(center - pivotOffset, rotation);
                drop.Art.color = new Color(1f, 1f, 1f, 1f - Mathf.InverseLerp(.72f, lifetime, drop.Elapsed));
                hitDrops[i] = drop;
            }
        }

        void AdvanceSpecialEffects(float dt)
        {
            AdvanceCrowdPassages();
            AdvanceBarrierSparks(dt);
            for (int i = paperDeliveries.Count - 1; i >= 0; i--)
            {
                var delivery = paperDeliveries[i];
                var sender = delivery.Sender;
                var recipient = delivery.Recipient;
                if (sender && !sender.IsLeaving && recipient && !recipient.IsLeaving)
                {
                    UpdateWaitingShield(delivery.Shield, sender);
                    if (!delivery.Delivered)
                    {
                        delivery.Elapsed += dt;
                        float t = Mathf.Clamp01(delivery.Elapsed / .45f);
                        if (delivery.Art)
                            delivery.Art.transform.position = Vector2.Lerp(delivery.Start, recipient.artwork.bounds.center, t)
                                + Vector2.up * (Mathf.Sin(t * Mathf.PI) * .5f);
                        if (t < 1) continue;

                        Vector2 center = sender.transform.position;
                        Vector2 side = ((Vector2)recipient.transform.position - center).normalized;
                        recipient.HoldPosition();
                        if (Mathf.Abs(side.x) > .02f) recipient.artwork.flipX = side.x > 0;
                        recipient.EnterCourtyard(KeepInsideCourtyard(center + side * 1.45f), delay: .24f);
                        delivery.Delivered = true;
                        RemoveSpecialSprite(ref delivery.Art);
                    }
                    if (recipient.IsEntering) continue;
                }
                RemoveSpecialSprite(ref delivery.Art);
                RemoveSpecialSprite(ref delivery.Shield);
                paperDeliveries.RemoveAt(i);
            }

            for (int i = priestBarriers.Count - 1; i >= 0; i--)
            {
                var barrier = priestBarriers[i];
                if (barrier.Priest && WaveElapsed < barrier.ExpiresAt)
                {
                    if (barrier.Art) AlignBarrierArtwork(barrier.Art, barrier.Priest);
                    continue;
                }
                RemoveSpecialSprite(ref barrier.Art);
                priestBarriers.RemoveAt(i);
                if (barrier.Priest && !barrier.Priest.IsLeaving)
                    BreakPriestBarrier(barrier.Priest.artwork.bounds.center);
            }
        }

        void ClearSpecialEffects()
        {
            foreach (var drop in hitDrops)
            {
                var art = drop.Art;
                RemoveSpecialSprite(ref art);
            }
            hitDrops.Clear();
            foreach (var burst in barrierBursts)
                for (int i = 0; i < burst.Sparks.Length; i++) RemoveSpecialSprite(ref burst.Sparks[i]);
            foreach (var delivery in paperDeliveries)
            {
                RemoveSpecialSprite(ref delivery.Art);
                RemoveSpecialSprite(ref delivery.Shield);
            }
            foreach (var barrier in priestBarriers) RemoveSpecialSprite(ref barrier.Art);
            paperDeliveries.Clear();
            priestBarriers.Clear();
            barrierBursts.Clear();
            foreach (var passage in crowdPassages) ClearPassageMarks(passage);
            crowdPassages.Clear();
        }

        void RemoveSpecialSprite(ref SpriteRenderer art)
        {
            if (art)
            {
                art.enabled = false;
                Destroy(art.gameObject);
            }
            art = null;
        }

        bool CallAnimalGuard(TempleCrowdActor merchant)
        {
            if (guardCalls.Exists(call => call.Merchant == merchant)) return false;
            TempleCrowdActor nearest = null;
            float closest = 5f * 5f;
            foreach (var actor in crowd)
            {
                if (!actor || actor.IsLeaving || struck.Contains(actor) ||
                    actor.Role is not (Role.Cow or Role.Sheep or Role.Dove) ||
                    guardCalls.Exists(call => call.Animal == actor)) continue;
                float distance = (actor.transform.position - merchant.transform.position).sqrMagnitude;
                if (distance >= closest) continue;
                closest = distance;
                nearest = actor;
            }
            if (!nearest) return false;

            Role preferredOwner = nearest.Role switch
            {
                Role.Cow => Role.CowOwner,
                Role.Sheep => Role.SheepOwner,
                _ => Role.DoveOwner
            };
            TempleCrowdActor guardOwner = null;
            float bestOwnerScore = float.PositiveInfinity;
            foreach (var actor in crowd)
            {
                if (!actor || actor.IsLeaving ||
                    actor.Role is not (Role.CowOwner or Role.SheepOwner or Role.DoveOwner)) continue;
                float distance = (actor.transform.position - nearest.transform.position).sqrMagnitude;
                float score = distance + (actor.Role == preferredOwner ? 0 : 1000);
                if (score >= bestOwnerScore) continue;
                bestOwnerScore = score;
                guardOwner = actor;
            }
            if (!guardOwner) return false;

            merchant.HoldPosition();
            if (!playBounds.Contains(merchant.transform.position))
                merchant.EnterCourtyard(KeepInsideCourtyard(merchant.transform.position));
            var call = new GuardCall
            {
                Merchant = merchant,
                Animal = nearest,
                Owner = guardOwner,
                Start = merchant.artwork.bounds.center + Vector3.up * .22f,
                Coin = CreateSpecialSprite("Guard Payment Coin", guardPaymentCoin, .42f),
                Shield = CreateWaitingShield(merchant)
            };
            if (call.Coin) call.Coin.transform.position = call.Start;
            guardCalls.Add(call);
            return true;
        }

        void AdvanceGuardPayment(float dt)
        {
            for (int i = guardCalls.Count - 1; i >= 0; i--)
            {
                var call = guardCalls[i];
                if (!call.Merchant || call.Merchant.IsLeaving || !call.Animal || call.Animal.IsLeaving ||
                    (call.Paid ? WaveElapsed >= call.ExpiresAt : !call.Owner || call.Owner.IsLeaving))
                {
                    RemoveSpecialSprite(ref call.Coin);
                    RemoveSpecialSprite(ref call.Shield);
                    guardCalls.RemoveAt(i);
                    continue;
                }
                if (call.Paid)
                {
                    if (!call.Animal.IsEntering && float.IsPositiveInfinity(call.ExpiresAt))
                    {
                        call.ExpiresAt = WaveElapsed + 3f;
                        RemoveSpecialSprite(ref call.Shield);
                    }
                    else if (call.Animal.IsEntering) UpdateWaitingShield(call.Shield, call.Merchant);
                    continue;
                }

                UpdateWaitingShield(call.Shield, call.Merchant);
                call.Elapsed += dt;
                float t = Mathf.Clamp01((call.Elapsed - GuardPaymentCueSeconds) / GuardPaymentSeconds);
                if (call.Coin)
                    call.Coin.transform.position = Vector2.Lerp(call.Start, call.Owner.artwork.bounds.center, t)
                        + Vector2.up * (Mathf.Sin(t * Mathf.PI) * .55f);
                if (t < 1) continue;

                RemoveSpecialSprite(ref call.Coin);
                MoveAnimalIntoGuardPosition(call.Merchant, call.Animal);
                call.Paid = true;
                call.ExpiresAt = float.PositiveInfinity;
            }
        }

        void ClearGuardPayment()
        {
            foreach (var call in guardCalls)
            {
                RemoveSpecialSprite(ref call.Coin);
                RemoveSpecialSprite(ref call.Shield);
            }
            guardCalls.Clear();
        }

        void MoveAnimalIntoGuardPosition(TempleCrowdActor merchant, TempleCrowdActor nearest)
        {
            Vector2 center = merchant.transform.position;
            Vector2 direction = ((Vector2)player.position - center).normalized;
            if (direction.sqrMagnitude < .01f) direction = Vector2.left;
            var destination = center + direction * .9f;
            destination.x = Mathf.Clamp(destination.x, playBounds.xMin + .45f, playBounds.xMax - .45f);
            destination.y = Mathf.Clamp(destination.y, playBounds.yMin + .45f, playBounds.yMax - .45f);
            nearest.HoldPosition();
            nearest.EnterCourtyard(destination);
            PlaySound(AnimalCall(nearest.Role), guardAnimalVolume);
        }

        void PlaySound(AudioClip clip, float volume)
        {
            if (attackAudio && clip) (attackPlayback ??= new MinigameAudio(gameObject, attackAudio)).PlayEffect(clip, volume);
        }

        void PlayCrowdSound(TempleCrowdActor actor, bool force = false)
        {
            if (!force && actor.Role != Role.Dove && WaveElapsed < nextCrowdSound) return;
            var clip = actor.Role == Role.Dove && actor.IsLeaving ? doveFlyingClip : AnimalCall(actor.Role);
            if (!clip) return;
            PlaySound(clip, animalHitVolume);
            nextCrowdSound = WaveElapsed + .2f;
            nextAnimalCall = Mathf.Max(nextAnimalCall, WaveElapsed + 1);
        }

        void PlayAmbientAnimalCall()
        {
            if (WaveElapsed < nextAnimalCall) return;
            nextAnimalCall = WaveElapsed + animalCallInterval;
            // Rotate between animals still in the courtyard so one species does not dominate.
            for (int offset = 0; offset < 2; offset++)
            {
                int index = (nextCallingRole + offset) % 2;
                var role = (Role)index;
                if (!crowd.Exists(actor => actor && actor.Role == role && !actor.IsLeaving)) continue;
                var clip = AnimalCall(role);
                if (!clip) continue;
                PlaySound(clip, animalAmbientVolume);
                nextCallingRole = (index + 1) % 2;
                return;
            }
        }

        AudioClip AnimalCall(Role role) => role switch
            {
                Role.Cow => RandomClip(cowClips),
                Role.Sheep => RandomClip(sheepClips),
                Role.Dove => doveClip,
                _ => null
            };

        static AudioClip RandomClip(AudioClip[] clips) =>
            clips != null && clips.Length > 0 ? clips[UnityEngine.Random.Range(0, clips.Length)] : null;

        void SpawnArrivals()
        {
            if (Incoming == 0) return;
            var wave = waves[WaveIndex];
            int groups = Mathf.Clamp(wave.arrivalGroups, 2, Mathf.Min(5, arrivals.Count));
            float deadline = wave.lastArrival * groupsSpawned / (groups - 1);
            bool courtyardNearlyClear = InCourtyard <= EarlyArrivalThreshold && WaveElapsed - lastGroupTime >= MinimumGroupGap;
            if (releasingGroup)
            {
                if (WaveElapsed < nextEntryBatchAt) return;
            }
            else if (groupsSpawned > 0 && WaveElapsed < deadline && !courtyardNearlyClear) return;
            int groupEnd = Mathf.CeilToInt(arrivals.Count * (groupsSpawned + 1f) / groups);
            var sizes = wave.arrivalGroupSizes;
            int firstThree = sizes.x + sizes.y + sizes.z;
            int firstFour = firstThree + wave.fourthArrivalGroupSize;
            bool customGroups = sizes.x > 0 && sizes.y > 0 && (groups == 2 ||
                (sizes.z > 0 && (groups <= 4 || wave.fourthArrivalGroupSize > 0)));
            if (customGroups && groupsSpawned < groups - 1)
            {
                int configuredEnd = groupsSpawned switch
                {
                    0 => sizes.x,
                    1 => sizes.x + sizes.y,
                    2 => firstThree,
                    _ => firstFour
                };
                groupEnd = Mathf.Clamp(configuredEnd, spawned + 1, arrivals.Count - (groups - groupsSpawned - 1));
            }
            else if (groupsSpawned == groups - 1)
                groupEnd = arrivals.Count;

            if (!releasingGroup) releasingGroupStart = spawned;
            int groupStart = releasingGroupStart;
            bool finalRightEntry = wave.lastGroupEntersFromRight && groupsSpawned == groups - 1;
            bool fromRight = groupsSpawned % 2 == 1 || finalRightEntry;
            bool useBatches = groupsSpawned > 0 && wave.entryBatchSize > 0 && wave.entryBatchInterval > 0;
            int batchEnd = useBatches ? Mathf.Min(groupEnd, spawned + wave.entryBatchSize) : groupEnd;
            while (spawned < batchEnd)
            {
                Role role = arrivals[spawned];
                var appearance = appearances[(int)role];
                bool walkIn = wave.walkInFromAlternatingSides && groupsSpawned > 0;
                var position = walkIn ? ReinforcementPosition(spawned - groupStart, groupEnd - groupStart, customGroups, fromRight) : ArrivalPosition();
                bool separate = wave.separateDovesAndMerchants;
                if (separate) position.y = SeparatedArrivalHeight(role, position.y);
                bool herdEntrance = wave.herdAnimalsAboveMerchants && walkIn && fromRight;
                int bandIndex = spawned - groupStart;
                if (herdEntrance)
                {
                    bool herd = role is Role.Cow or Role.Sheep;
                    position.y = playBounds.yMin + playBounds.height * (herd
                        ? .72f + .045f * (bandIndex % 4)
                        : .14f + .105f * (bandIndex % 4));
                    if (!herd && groupEnd - groupStart > 8)
                        position.y = Mathf.Lerp(playBounds.yMin, playBounds.yMax,
                            Mathf.Lerp(.12f, .46f, (bandIndex - 4f) / (groupEnd - groupStart - 5f)));
                    position.x = playBounds.xMax + .55f + (herd ? .33f : .58f) * (bandIndex % 4);
                }
                bool separatedSpecialist = wave.specialistEntryGap > 0 && (WaveIndex, role) is
                    (1, Role.MoneyChanger) or (2, Role.Scribe) or (3, Role.Pharisee);
                if (separatedSpecialist && walkIn)
                    position.x += (fromRight ? 1 : -1) * wave.specialistEntryGap * .5f;
                var actor = Instantiate(actorPrefab, position, Quaternion.identity, crowdRoot);
                actor.name = role.ToString();
                actor.Setup(role, appearance, spawned, sceneCamera ? WorldPixelSize : 0);
                actor.SetIdle(role switch
                {
                    Role.Cow => cowIdle,
                    Role.Sheep => sheepIdle,
                    Role.CowOwner => cowOwnerIdle,
                    Role.SheepOwner => sheepOwnerIdle,
                    Role.DoveOwner => doveOwnerIdle,
                    Role.MoneyChanger => moneyChangerIdle,
                    Role.Scribe => scribeIdle,
                    Role.Pharisee => phariseeIdle,
                    Role.HighPriest => highPriestIdle,
                    _ => null
                }, idleFrameSeconds, spawned);
                actor.SetMovement(role switch
                {
                    Role.CowOwner => merchantWalk,
                    Role.SheepOwner => sheepOwnerWalk,
                    Role.DoveOwner => doveOwnerWalk,
                    Role.MoneyChanger => moneyChangerWalk,
                    Role.Scribe => scribeWalk,
                    Role.Pharisee => phariseeWalk,
                    Role.HighPriest => highPriestWalk,
                    Role.Cow => cowWalk,
                    Role.Sheep => sheepWalk,
                    Role.Dove => doveFlight,
                    _ => null
                });
                if (role == Role.Dove) actor.SetDoveFlight(doveFlightSprite, releasedDoveHp, separate);
                if (walkIn)
                {
                    float inward = fromRight ? -1 : 1;
                    int rank = (spawned - groupStart) % 3;
                    var destination = position + Vector2.right * inward * (1.5f + .45f * rank);
                    if (customGroups && groupsSpawned == 2 && !fromRight)
                    {
                        destination.x = Mathf.Lerp(playBounds.xMin, playBounds.xMax, .38f + .07f * rank);
                        destination.y = Mathf.Lerp(destination.y, playBounds.yMax - .65f, .35f);
                    }
                    if (finalRightEntry)
                        destination.x = Mathf.Lerp(playBounds.xMin, playBounds.xMax, .58f + .07f * rank);
                    if (separate) destination.y = SeparatedArrivalHeight(role, destination.y);
                    if (herdEntrance)
                        destination.x = playBounds.xMax - (role is Role.Cow or Role.Sheep ? 2.3f : 2.7f)
                            - (role is Role.Cow or Role.Sheep ? .4f : 1f) * (bandIndex % 4);
                    if (separatedSpecialist)
                        destination.x = Mathf.Clamp(destination.x + inward * wave.specialistEntryGap * 1.5f,
                            playBounds.xMin + .6f, playBounds.xMax - .6f);
                    bool finalHighPriest = wave.finalHighPriestStanceDelay > 0 &&
                        role == Role.HighPriest && groupsSpawned == groups - 1;
                    if (finalHighPriest)
                        destination = new Vector2(playBounds.center.x, Mathf.Lerp(playBounds.yMin, playBounds.yMax, .68f));
                    actor.EnterCourtyard(destination, finalHighPriest ? wave.finalHighPriestStanceDelay : 0);
                }
                crowd.Add(actor);
                spawned++;
            }
            releasingGroup = spawned < groupEnd;
            if (releasingGroup)
            {
                nextEntryBatchAt = WaveElapsed + wave.entryBatchInterval;
                return;
            }
            groupsSpawned++;
            lastGroupTime = WaveElapsed;
        }

        float SeparatedArrivalHeight(Role role, float y)
        {
            float t = Mathf.InverseLerp(playBounds.yMin, playBounds.yMax, y);
            if (role == Role.Dove)
                return Mathf.Lerp(playBounds.yMin + .65f, playBounds.yMin + playBounds.height * .3f, t);
            if ((int)role >= (int)Role.CowOwner)
                return Mathf.Lerp(playBounds.yMin + playBounds.height * .66f, playBounds.yMax - .55f, t);
            return y;
        }

        Vector2 ReinforcementPosition(int index, int count, bool splitRightGroup, bool fromRight)
        {
            float y = Mathf.Lerp(playBounds.yMin + .65f, playBounds.yMax - .55f, (index + 1f) / (count + 1f));
            if (fromRight && splitRightGroup)
            {
                int lowerCount = count / 2;
                bool upper = index >= lowerCount;
                float progress = upper ? (index - lowerCount + 1f) / (count - lowerCount + 1f)
                    : (index + 1f) / (lowerCount + 1f);
                float band = upper ? Mathf.Lerp(.63f, 1f, progress) : Mathf.Lerp(0f, .37f, progress);
                y = Mathf.Lerp(playBounds.yMin + .65f, playBounds.yMax - .55f, band);
            }
            float edge = fromRight ? playBounds.xMax : playBounds.xMin;
            return new Vector2(edge + (fromRight ? .55f : -.55f) + (fromRight ? 1 : -1) * .42f * (index % 3), y);
        }

        Vector2 ArrivalPosition()
        {
            Vector2 best = default;
            float bestClearance = -1;
            for (int i = 0; i < 24; i++)
            {
                var position = new Vector2(UnityEngine.Random.Range(playBounds.xMin + 1, playBounds.xMax - .75f),
                    UnityEngine.Random.Range(playBounds.yMin + .65f, playBounds.yMax - .55f));
                float clearance = Mathf.Min(((Vector2)player.position - position).sqrMagnitude,
                    ((Vector2)exit.position - position).sqrMagnitude);
                foreach (var actor in crowd)
                    clearance = Mathf.Min(clearance, ((Vector2)actor.transform.position - position).sqrMagnitude);
                if (clearance >= 1.3f * 1.3f) return position;
                if (clearance <= bestClearance) continue;
                bestClearance = clearance;
                best = position;
            }
            return best;
        }

        void Refresh()
        {
            heading.text = State == Phase.Introduction ? "Temple Courtyard" : $"Wave {WaveIndex + 1} / {waves.Length}";
            status.text = State == Phase.Active ? $"Time: {Mathf.CeilToInt(Mathf.Max(0, waves[WaveIndex].timeLimit - WaveElapsed))}s" : "";
            message.text = State switch
            {
                Phase.Introduction => "Move: WASD / Arrow Keys    Pressure: Space    Start: Enter",
                Phase.Intermission => "",
                Phase.Failed when !defeatMenu => $"Wave {WaveIndex + 1} timed out. Press R to retry.",
                Phase.Complete => "All waves cleared. Press R to play again.",
                _ => ""
            };
        }
    }
}
