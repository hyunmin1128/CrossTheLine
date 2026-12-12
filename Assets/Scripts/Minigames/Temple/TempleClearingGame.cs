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
            public bool separateDovesAndMerchants;
            public bool herdAnimalsAboveMerchants;
            public Role[] arrivalOrder;
            [Min(0)] public float finalHighPriestStanceDelay;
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
            [Min(1)] public int resistance = 2;
            [Min(.1f)] public float exitSpeed = 2;
        }

        public Wave[] waves;
        public Appearance[] appearances;
        [SerializeField] Sprite doveFlightSprite;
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
        [SerializeField] Sprite scribePaper, highPriestBarrier;
        [SerializeField, Min(0)] float highPriestBarrierSeconds = .8f;
        [SerializeField] Sprite[] whipSwingFrames;
        [SerializeField] Vector2 whipHandAnchor = new Vector2(.75f, .44f);
        public TempleCrowdActor actorPrefab;
        public Rect playBounds = new Rect(-7.5f,-3.6f,15,4.8f);
        public TMP_Text heading, status, message;
        [SerializeField] GameObject introductionPanel;
        [SerializeField] TempleEndingView endingPanel;
        [Min(.1f)] public float moveSpeed = 4;
        [Min(.1f)] public float attackCooldown = .55f;
        [Min(0)] public float strikeDelay = .16f;
        [Min(.1f)] public float attackRange = 2;
        [Min(.05f)] public float swingDuration = .18f;
        public Animator attackAnimator;
        [Header("Temple Sound Effects")]
        [SerializeField] AudioClip fightMusic;
        [SerializeField, Range(0,1)] float fightMusicVolume = .42f;
        public AudioSource attackAudio;
        public AudioClip attackClip;
        public AudioClip waveClearClip, clockClip, doveClip, doveFlyingClip;
        public AudioClip[] cowClips, sheepClips;
        [Min(0)] public float clockWarningSeconds = 10;
        [Min(.5f)] public float animalCallInterval = 2.5f;
        MinigameAudio musicPlayback;

        public Phase State { get; private set; }
        public int WaveIndex { get; private set; }
        public int Remaining => arrivals.Count - spawned + crowd.Count;
        public int InCourtyard => crowd.Count;
        public int Incoming => arrivals.Count - spawned;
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
        TempleCrowdActor guardedMerchant, calledAnimal;
        const float GuardPaymentSeconds = .4f;
        float guardExpiresAt, guardPaymentElapsed;
        TempleCrowdActor guardOwner;
        SpriteRenderer paymentArt;
        Vector2 paymentStart;
        TempleCrowdActor paperSender, paperRecipient, protectedPriest;
        SpriteRenderer paperArt, barrierArt;
        Vector2 paperStart;
        float paperElapsed, barrierUntil;
        const float BarrierSparkSeconds = .22f;
        readonly SpriteRenderer[] barrierSparks = new SpriteRenderer[5];
        Sprite barrierSparkSprite;
        Vector2 barrierSparkOrigin;
        float barrierSparkElapsed;
        float lastGroupTime;
        const int EarlyArrivalThreshold = 2;
        const float MinimumGroupGap = 2;
        bool clockWarningPlayed;
        float nextCrowdSound;
        float nextAnimalCall;
        int nextCallingRole;
        float transition, cooldown, attackTime = -1;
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

        void OnDisable() => musicPlayback?.Stop();

        void OnDestroy()
        {
            if (barrierSparkSprite) Destroy(barrierSparkSprite);
            if (!worldTexture) return;
            if (sceneCamera && sceneCamera.targetTexture == worldTexture) sceneCamera.targetTexture = null;
            if (worldImage) Destroy(worldImage.gameObject);
            worldTexture.Release();
            Destroy(worldTexture);
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (State == Phase.Introduction && keyboard.enterKey.wasPressedThisFrame) Begin();
            if ((State == Phase.Failed || State == Phase.Complete) && keyboard.rKey.wasPressedThisFrame) Begin();
            Vector2 move = new Vector2(
                (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1 : 0),
                (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1 : 0));
            Tick(Time.deltaTime, move, keyboard.spaceKey.wasPressedThisFrame);
        }

        public void Begin()
        {
            if (introductionPanel) introductionPanel.SetActive(false);
            if (endingPanel) endingPanel.gameObject.SetActive(false);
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
            WaveIndex = 0;
            player.position = new Vector3(-5,-2);
            facing = Vector2.right;
            UpdatePlayerWalk(0, false);
            StartWave();
            musicPlayback ??= new MinigameAudio(gameObject);
            musicPlayback.SetMusic(fightMusic, fightMusicVolume);
        }

        void StartWave()
        {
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
            guardedMerchant = calledAnimal = null;
            lastGroupTime = 0;
            WaveElapsed = cooldown = 0;
            clockWarningPlayed = false;
            nextCrowdSound = 0;
            nextAnimalCall = .45f;
            nextCallingRole = 0;
            EndSwing();
            State = Phase.Active;
            SpawnArrivals();
            Refresh();
        }

        public void Tick(float dt, Vector2 move, bool attack)
        {
            if (State == Phase.Intermission)
            {
                runElapsed += dt;
                if ((transition -= dt) <= 0) { WaveIndex++; StartWave(); }
                return;
            }
            if (State != Phase.Active) return;

            WaveElapsed += dt;
            AdvanceGuardPayment(dt);
            AdvanceSpecialEffects(dt);
            runElapsed += dt;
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

            for (int i = crowd.Count - 1; i >= 0; i--)
                if (crowd[i].Advance(dt, exit.position))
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
                State = WaveIndex + 1 == waves.Length ? Phase.Complete : Phase.Intermission;
                transition = 2;
                if (attackAudio) attackAudio.Stop();
                PlaySound(waveClearClip, .65f);
                if (State == Phase.Complete && endingPanel)
                    endingPanel.Show(runElapsed, WaveIndex + 1, waves.Length, peopleExited, animalsExited);
                if (State == Phase.Complete) musicPlayback?.Stop();
            }
            else if (WaveElapsed >= waves[WaveIndex].timeLimit)
            {
                ClearGuardPayment();
                ClearSpecialEffects();
                State = Phase.Failed;
                musicPlayback?.Stop();
                if (attackAudio) attackAudio.Stop();
            }
            else if (!clockWarningPlayed && clockWarningSeconds > 0 && waves[WaveIndex].timeLimit - WaveElapsed <= clockWarningSeconds)
            {
                clockWarningPlayed = true;
                PlaySound(clockClip, .4f);
            }
            if (State == Phase.Active) PlayAmbientAnimalCall();
            if (State != Phase.Active)
            {
                EndSwing();
                UpdatePlayerWalk(0, false);
            }
            Refresh();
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
            float before = attackTime;
            attackTime += dt;
            float strikeEnd = strikeDelay + swingDuration;
            if (before >= strikeEnd)
            {
                if (attackTime >= strikeEnd + .10f) EndSwing();
                return;
            }
            if (attackTime < strikeDelay)
            {
                float ready = Mathf.Clamp01(attackTime / Mathf.Max(.001f, strikeDelay));
                if (!swingArtwork) PoseWhip(Mathf.Lerp(-100, -50, ready), Mathf.Lerp(.35f, .85f, ready));
                ShowSwingFrame(Mathf.Min(2, Mathf.FloorToInt(ready * 3)));
                return;
            }
            if (before < strikeDelay || before == 0) PlaySound(attackClip, .75f);

            float from = Mathf.Clamp01((before - strikeDelay) / swingDuration);
            float to = Mathf.Clamp01((attackTime - strikeDelay) / swingDuration);
            if (swingArtwork && whipContact?.frames is { Length: 4 })
            {
                if (sceneCamera) AlignArtwork(playerArt, player.position, .675f, sceneCamera.transform.position, WorldPixelSize);
                for (int frame = StrikeFrame(from); frame <= StrikeFrame(to); frame++)
                {
                    ShowSwingFrame(frame);
                    HitAuthoredWhip(whipContact.frames[frame - 3]);
                }
            }
            else
            {
                int steps = Mathf.Max(1, Mathf.CeilToInt((to - from) * 12));
                for (int i = 0; i <= steps; i++)
                {
                    float t = Mathf.Lerp(from, to, (float)i / steps);
                    PoseWhip(Mathf.Lerp(-50, 52, t), 1f - .32f * t);
                    HitVisibleRope();
                }
            }
            if (attackTime >= strikeEnd)
            {
                if (swingArtwork) ShowSwingFrame(7);
                else EndSwing();
            }
            else ShowSwingFrame(StrikeFrame(to));
        }

        static int StrikeFrame(float progress) => 3 + Mathf.Min(3, Mathf.FloorToInt(progress * 4));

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
            if (actor == protectedPriest && WaveElapsed < barrierUntil)
            {
                BreakPriestBarrier(actor.artwork.bounds.center);
                return;
            }
            if (actor == guardedMerchant && !guardOwner && calledAnimal && !calledAnimal.IsLeaving && WaveElapsed < guardExpiresAt)
            {
                Vector2 towardPlayer = (player.position - actor.transform.position).normalized;
                Vector2 guardOffset = calledAnimal.transform.position - actor.transform.position;
                float ahead = Vector2.Dot(guardOffset, towardPlayer);
                if (ahead > .25f && ahead <= 1.45f &&
                    (guardOffset - towardPlayer * ahead).sqrMagnitude < .45f * .45f)
                {
                    var guard = calledAnimal;
                    calledAnimal = null;
                    if (struck.Add(guard) && guard.ApplyPressure(playBounds, exit.position, player.position.x, waves[WaveIndex].retreatDistanceScale))
                        PlayCrowdSound(guard);
                    return;
                }
            }

            bool firstHit = !actor.HasTakenPressure;
            if (!actor.ApplyPressure(playBounds, exit.position, player.position.x, waves[WaveIndex].retreatDistanceScale)) return;
            PlayCrowdSound(actor);
            if (!firstHit || actor.IsLeaving) return;
            switch (actor.Role)
            {
                case Role.MoneyChanger: CallAnimalGuard(actor); break;
                case Role.Scribe: SendScribePaper(actor); break;
                case Role.Pharisee: SplitCrowd(actor); break;
                case Role.HighPriest: RaisePriestBarrier(actor); break;
            }
        }

        List<TempleCrowdActor> NearbyPeople(TempleCrowdActor leader)
        {
            var nearby = crowd.FindAll(actor => actor && actor != leader && !actor.IsLeaving &&
                (int)actor.Role >= (int)Role.CowOwner &&
                (actor.transform.position - leader.transform.position).sqrMagnitude <= 36);
            nearby.Sort((a, b) => (a.transform.position - leader.transform.position).sqrMagnitude
                .CompareTo((b.transform.position - leader.transform.position).sqrMagnitude));
            return nearby;
        }

        Vector2 KeepInsideCourtyard(Vector2 point) => new Vector2(
            Mathf.Clamp(point.x, playBounds.xMin + .55f, playBounds.xMax - .55f),
            Mathf.Clamp(point.y, playBounds.yMin + .55f, playBounds.yMax - .55f));

        void SendScribePaper(TempleCrowdActor scribe)
        {
            var nearby = NearbyPeople(scribe);
            if (nearby.Count == 0) return;
            paperSender = scribe;
            paperRecipient = nearby[0];
            paperElapsed = 0;
            paperStart = scribe.artwork.bounds.center;
            paperArt = CreateSpecialSprite("Scribe Paper", scribePaper, .45f);
            if (paperArt) paperArt.transform.position = paperStart;
            scribe.HoldPosition();
        }

        void SplitCrowd(TempleCrowdActor pharisee)
        {
            var nearby = NearbyPeople(pharisee);
            if (nearby.Count > 4) nearby.RemoveRange(4, nearby.Count - 4);
            int count = nearby.Count;
            if (count < 2) return;
            nearby.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
            Vector2 center = Vector2.zero;
            for (int i = 0; i < count; i++) center += (Vector2)nearby[i].transform.position;
            center = KeepInsideCourtyard(center / count);
            pharisee.HoldPosition();
            pharisee.EnterCourtyard(center, delay: .35f);
            for (int i = 0; i < count; i++)
            {
                var person = nearby[i];
                float side = i < (count + 1) / 2 ? -1 : 1;
                person.HoldPosition();
                person.EnterCourtyard(KeepInsideCourtyard(center + new Vector2(
                    side * (1.8f + .7f * (i % 2)), Mathf.Clamp(person.transform.position.y - center.y, -.9f, .9f))));
            }
        }

        void RaisePriestBarrier(TempleCrowdActor priest)
        {
            if (highPriestBarrierSeconds <= 0) return;
            protectedPriest = priest;
            barrierUntil = WaveElapsed + highPriestBarrierSeconds;
            barrierArt = CreateSpecialSprite("High Priest Barrier", highPriestBarrier, 1.9f);
            if (barrierArt)
            {
                barrierArt.color = new Color(1f, .89f, .53f, .84f);
                barrierArt.transform.position = priest.artwork.bounds.center;
            }
        }

        void BreakPriestBarrier(Vector2 center)
        {
            protectedPriest = null;
            RemoveSpecialSprite(ref barrierArt);
            if (!barrierSparkSprite)
                barrierSparkSprite = Sprite.Create(Texture2D.whiteTexture,
                    new Rect(0, 0, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height), Vector2.one * .5f);
            barrierSparkOrigin = center;
            barrierSparkElapsed = 0;
            for (int i = 0; i < barrierSparks.Length; i++)
            {
                RemoveSpecialSprite(ref barrierSparks[i]);
                var spark = CreateSpecialSprite("Barrier Spark", barrierSparkSprite, WorldPixelSize * 2);
                spark.color = new Color(1f, .78f, .32f);
                spark.transform.position = center;
                barrierSparks[i] = spark;
            }
        }

        void AdvanceBarrierSparks(float dt)
        {
            if (!barrierSparks[0]) return;
            barrierSparkElapsed += dt;
            float t = Mathf.Clamp01(barrierSparkElapsed / BarrierSparkSeconds);
            for (int i = 0; i < barrierSparks.Length; i++)
            {
                if (t >= 1)
                {
                    RemoveSpecialSprite(ref barrierSparks[i]);
                    continue;
                }
                float angle = i * Mathf.PI * 2 / barrierSparks.Length;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var offset = direction * (.35f + t * .7f);
                float pixel = WorldPixelSize;
                offset = new Vector2(Mathf.Round(offset.x / pixel), Mathf.Round(offset.y / pixel)) * pixel;
                barrierSparks[i].transform.position = barrierSparkOrigin + offset;
                barrierSparks[i].color = new Color(1f, .78f, .32f, 1f - t);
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

        void AdvanceSpecialEffects(float dt)
        {
            AdvanceBarrierSparks(dt);
            if (paperRecipient && paperSender)
            {
                paperElapsed += dt;
                float t = Mathf.Clamp01(paperElapsed / .45f);
                if (paperArt)
                    paperArt.transform.position = Vector2.Lerp(paperStart, paperRecipient.artwork.bounds.center, t)
                        + Vector2.up * (Mathf.Sin(t * Mathf.PI) * .5f);
                if (t >= 1 || paperSender.IsLeaving || paperRecipient.IsLeaving)
                {
                    if (!paperSender.IsLeaving && !paperRecipient.IsLeaving)
                    {
                        Vector2 center = paperSender.transform.position;
                        Vector2 side = ((Vector2)paperRecipient.transform.position - center).normalized;
                        paperRecipient.HoldPosition();
                        if (Mathf.Abs(side.x) > .02f) paperRecipient.artwork.flipX = side.x > 0;
                        paperRecipient.EnterCourtyard(KeepInsideCourtyard(center + side * 1.45f), delay: .12f);
                    }
                    RemoveSpecialSprite(ref paperArt);
                    paperRecipient = paperSender = null;
                }
            }
            else RemoveSpecialSprite(ref paperArt);

            if (protectedPriest && WaveElapsed < barrierUntil)
            {
                if (barrierArt) barrierArt.transform.position = protectedPriest.artwork.bounds.center;
            }
            else
            {
                protectedPriest = null;
                RemoveSpecialSprite(ref barrierArt);
            }
        }

        void ClearSpecialEffects()
        {
            for (int i = 0; i < barrierSparks.Length; i++) RemoveSpecialSprite(ref barrierSparks[i]);
            paperSender = paperRecipient = protectedPriest = null;
            RemoveSpecialSprite(ref paperArt);
            RemoveSpecialSprite(ref barrierArt);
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

        void CallAnimalGuard(TempleCrowdActor merchant)
        {
            TempleCrowdActor nearest = null;
            float closest = 5f * 5f;
            foreach (var actor in crowd)
            {
                if (!actor || actor.IsLeaving || struck.Contains(actor) ||
                    actor.Role is not (Role.Cow or Role.Sheep or Role.Dove)) continue;
                float distance = (actor.transform.position - merchant.transform.position).sqrMagnitude;
                if (distance >= closest) continue;
                closest = distance;
                nearest = actor;
            }
            if (!nearest) return;

            Role preferredOwner = nearest.Role switch
            {
                Role.Cow => Role.CowOwner,
                Role.Sheep => Role.SheepOwner,
                _ => Role.DoveOwner
            };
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
            if (!guardOwner) return;

            guardedMerchant = merchant;
            calledAnimal = nearest;
            merchant.HoldPosition();
            guardPaymentElapsed = 0;
            paymentStart = merchant.artwork.bounds.center;
            if (guardPaymentCoin)
            {
                paymentArt = new GameObject("Guard Payment Coin").AddComponent<SpriteRenderer>();
                paymentArt.transform.SetParent(transform);
                paymentArt.sprite = guardPaymentCoin;
                paymentArt.sortingOrder = 1000;
                var bounds = guardPaymentCoin.bounds.size;
                paymentArt.transform.localScale = Vector3.one * (.42f / Mathf.Max(bounds.x, bounds.y));
                paymentArt.transform.position = paymentStart;
            }
        }

        void AdvanceGuardPayment(float dt)
        {
            if (!guardOwner && !paymentArt) return;
            if (!guardOwner || guardOwner.IsLeaving || !guardedMerchant || guardedMerchant.IsLeaving ||
                !calledAnimal || calledAnimal.IsLeaving)
            {
                ClearGuardPayment();
                calledAnimal = null;
                return;
            }

            guardPaymentElapsed += dt;
            float t = Mathf.Clamp01(guardPaymentElapsed / GuardPaymentSeconds);
            if (paymentArt)
                paymentArt.transform.position = Vector2.Lerp(paymentStart, guardOwner.artwork.bounds.center, t)
                    + Vector2.up * (Mathf.Sin(t * Mathf.PI) * .55f);
            if (t < 1) return;

            ClearGuardPayment();
            MoveAnimalIntoGuardPosition(guardedMerchant, calledAnimal);
        }

        void ClearGuardPayment()
        {
            guardOwner = null;
            if (paymentArt)
            {
                paymentArt.enabled = false;
                Destroy(paymentArt.gameObject);
                paymentArt = null;
            }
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
            guardExpiresAt = WaveElapsed + 3f;
            PlaySound(AnimalCall(nearest.Role), .6f);
        }

        void PlaySound(AudioClip clip, float volume)
        {
            if (attackAudio && clip) attackAudio.PlayOneShot(clip, volume);
        }

        void PlayCrowdSound(TempleCrowdActor actor)
        {
            if (actor.Role != Role.Dove && WaveElapsed < nextCrowdSound) return;
            var clip = actor.Role == Role.Dove && actor.IsLeaving ? doveFlyingClip : AnimalCall(actor.Role);
            if (!clip) return;
            PlaySound(clip, .65f);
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
                PlaySound(clip, .55f);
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
            bool useBatches = groupsSpawned > 0 && wave.entryBatchSize > 0 && wave.entryBatchInterval > 0;
            int batchEnd = useBatches ? Mathf.Min(groupEnd, spawned + wave.entryBatchSize) : groupEnd;
            while (spawned < batchEnd)
            {
                Role role = arrivals[spawned];
                var appearance = appearances[(int)role];
                bool walkIn = wave.walkInFromAlternatingSides && groupsSpawned > 0;
                var position = walkIn ? ReinforcementPosition(spawned - groupStart, groupEnd - groupStart, customGroups) : ArrivalPosition();
                bool separate = wave.separateDovesAndMerchants;
                if (separate) position.y = SeparatedArrivalHeight(role, position.y);
                bool herdEntrance = wave.herdAnimalsAboveMerchants && walkIn && groupsSpawned % 2 == 1;
                int bandIndex = spawned - groupStart;
                if (herdEntrance)
                {
                    bool herd = role is Role.Cow or Role.Sheep;
                    position.y = playBounds.yMin + playBounds.height * (herd
                        ? .72f + .045f * (bandIndex % 4)
                        : .14f + .105f * (bandIndex % 4));
                    position.x = playBounds.xMax + .55f + (herd ? .33f : .58f) * (bandIndex % 4);
                }
                var actor = Instantiate(actorPrefab, position, Quaternion.identity, crowdRoot);
                actor.name = role.ToString();
                actor.Setup(role, appearance, spawned, sceneCamera ? WorldPixelSize : 0);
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
                    float inward = groupsSpawned % 2 == 1 ? -1 : 1;
                    int rank = (spawned - groupStart) % 3;
                    var destination = position + Vector2.right * inward * (1.5f + .45f * rank);
                    if (customGroups && groupsSpawned == 2)
                    {
                        destination.x = Mathf.Lerp(playBounds.xMin, playBounds.xMax, .38f + .07f * rank);
                        destination.y = Mathf.Lerp(destination.y, playBounds.yMax - .65f, .35f);
                    }
                    if (separate) destination.y = SeparatedArrivalHeight(role, destination.y);
                    if (herdEntrance)
                        destination.x = playBounds.xMax - (role is Role.Cow or Role.Sheep ? 2.3f : 2.7f)
                            - (role is Role.Cow or Role.Sheep ? .4f : 1f) * (bandIndex % 4);
                    bool finalHighPriest = wave.finalHighPriestStanceDelay > 0 &&
                        role == Role.HighPriest && spawned == arrivals.Count - 1;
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

        Vector2 ReinforcementPosition(int index, int count, bool splitRightGroup)
        {
            float y = Mathf.Lerp(playBounds.yMin + .65f, playBounds.yMax - .55f, (index + 1f) / (count + 1f));
            bool fromRight = groupsSpawned % 2 == 1;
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
            status.text = State == Phase.Active ? $"Remaining: {InCourtyard + Incoming}     Time: {Mathf.CeilToInt(Mathf.Max(0, waves[WaveIndex].timeLimit - WaveElapsed))}s" : "";
            message.text = State switch
            {
                Phase.Introduction => "Move: WASD / Arrow Keys    Pressure: Space    Start: Enter",
                Phase.Intermission => "Courtyard cleared. Next wave incoming.",
                Phase.Failed => "Time is up. Press R to retry.",
                Phase.Complete => "All waves cleared. Press R to play again.",
                _ => Incoming > 0 && InCourtyard == 0 ? "More arrivals incoming..." : ""
            };
        }
    }
}
