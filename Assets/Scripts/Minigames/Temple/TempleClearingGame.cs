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
            [Min(1)] public float timeLimit = 150;
            [Min(0)] public float lastArrival = 105;
            [Range(2, 3)] public int arrivalGroups = 2;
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
        int groupsSpawned;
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
            spawned = 0;
            groupsSpawned = 0;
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
                    struck.Add(actor);
                    if (actor.ApplyPressure(playBounds, exit.position, player.position.x)) PlayCrowdSound(actor);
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
                        struck.Add(actor);
                        if (actor.ApplyPressure(playBounds, exit.position, player.position.x)) PlayCrowdSound(actor);
                        break;
                    }
                    start = end;
                }
            }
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
            int groups = Mathf.Clamp(wave.arrivalGroups, 2, 3);
            float deadline = wave.lastArrival * groupsSpawned / (groups - 1);
            bool courtyardNearlyClear = InCourtyard <= EarlyArrivalThreshold && WaveElapsed - lastGroupTime >= MinimumGroupGap;
            if (groupsSpawned > 0 && WaveElapsed < deadline && !courtyardNearlyClear) return;
            int groupEnd = Mathf.CeilToInt(arrivals.Count * (groupsSpawned + 1f) / groups);
            int groupStart = spawned;
            while (spawned < groupEnd)
            {
                Role role = arrivals[spawned];
                var appearance = appearances[(int)role];
                bool walkIn = wave.walkInFromAlternatingSides && groupsSpawned > 0;
                var position = walkIn ? ReinforcementPosition(spawned - groupStart, groupEnd - groupStart) : ArrivalPosition();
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
                if (role == Role.Dove) actor.SetDoveFlight(doveFlightSprite, releasedDoveHp);
                if (walkIn)
                {
                    float inward = groupsSpawned % 2 == 1 ? -1 : 1;
                    actor.EnterCourtyard(position + Vector2.right * inward * (1.5f + .45f * ((spawned - groupStart) % 3)));
                }
                crowd.Add(actor);
                spawned++;
            }
            groupsSpawned++;
            lastGroupTime = WaveElapsed;
        }

        Vector2 ReinforcementPosition(int index, int count)
        {
            float y = Mathf.Lerp(playBounds.yMin + .65f, playBounds.yMax - .55f, (index + 1f) / (count + 1f));
            bool fromRight = groupsSpawned % 2 == 1;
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
