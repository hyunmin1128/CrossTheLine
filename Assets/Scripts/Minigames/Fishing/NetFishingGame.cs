using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CrossTheLine.Minigames.Fishing
{
    public sealed class NetFishingGame : MonoBehaviour
    {
        public NetFishingSettings settings;
        public int randomSeed;
        [Header("바다와 직접 편집할 오브젝트")]
        public Transform boat,castNet;
        public Transform[] fishingSpots;
        public SpriteRenderer[] spotBubbles;
        public Camera sceneCamera;
        public GameObject worldRoot;
        public SpriteRenderer crewBody;
        public Sprite crewIdle,crewThrow;
        public Vector2 throwingCrewOffsetPixels;
        public Sprite[] throwingFrames,bubbleFrames;
        [SerializeField] float[] throwingFrameSeconds;
        [SerializeField] Sprite[] holdingNetFrames;
        [SerializeField, Min(1f)] float holdingNetFramesPerSecond = 10f;
        [SerializeField] Vector2 holdingNetBubbleOffsetPixels = new Vector2(88f, -12f);
        public Sprite submergedNet,legendFish;
        [Tooltip("Center of the water-entry net relative to the casting sprite pivot, in pixels.")]
        public Vector2 waterEntryOffsetPixels;
        [SerializeField] Vector2 bubbleSurfaceOffsetPixels = new Vector2(0f, -9f);
        public TMP_Text fishWarningText;
        Vector3 castLanding, castWaterEntry, castAlignmentTarget;
        bool aligningCast;
        [SerializeField, Min(0f)] float netDepthBelowBubble = .55f;
        [Header("Canvas 화면")]
        public GameObject introduction,fightPanel,resultPanel,completePanel,pausePanel;
        public TMP_Text countText,promptText,biteText,resultText,completeText,timerText;
        [Header("Ending Results")]
        public TMP_Text endingCaughtText, endingEscapedText, endingNetsText;
        public UnityEngine.UI.Image endingCaughtFish, endingEscapedFish;
        public UnityEngine.UI.Image catchFill,netFill;
        [Tooltip("그물 내구도 그림을 가득 찬 상태부터 낮은 상태 순으로 배치합니다.")]
        public Sprite[] netGaugeStages;
        [Min(0)] public float gaugeCanvasUnitsPerPixel;
        public RectTransform zoneRect,fishRect;
        [Header("무작위 물고기")]
        [Tooltip("Settings의 구간별 상대 가중치로 선택합니다. 비어 있는 항목은 제외합니다.")]
        public Sprite[] fishVariants;
        public UnityEngine.UI.Image resultFishImage;
        public Sprite CurrentFish { get; private set; }
        public int CurrentFishIndex { get; private set; }=-1;
        public RectTransform pullingCrew,pullingNet;
        [Tooltip("Aseprite Pull Net frames in playback order.")]
        public Sprite[] pullingFrames;
        [Min(1)] public float pullingFramesPerSecond=10;
        public UnityEngine.UI.Image pullingNetImage;
        public UnityEngine.UI.Image tearLeft,tearRight;
        public UnityEngine.UI.Button startButton,retryButton;
        [SerializeField] UnityEngine.UI.Button continueButton;
        [SerializeField] AudioClip clearSound;
        [SerializeField] string nextScene = "minigame4-1";
        bool leavingResults;
        public NetFishingSession Session { get; private set; }
        public bool Paused { get; private set; }
        public int ActiveSpot { get; private set; }
        public float SpotSecondsRemaining { get; private set; }
        public float LastTapTime { get; private set; }=-100;
        Vector3 boatRest,pullRest,netRest,crewRest;
        int[] bubbleSortingOrders;
        UnityEngine.UI.Image pullingCrewImage;
        System.Random fishRandom;
        NetFishingSession.Phase previous;
        [Header("Audio")]
        [SerializeField] AudioClip fishingMusic, bubbleSound, splashSound;
        [SerializeField, Range(0,1)] float fishingMusicVolume = .85f;
        [SerializeField, Range(0,1)] float castEffectVolume = .15f;
        [SerializeField, Range(0,1)] float splashEffectVolume = .12f;
        [SerializeField, Range(0,1)] float bubbleEffectVolume = .16f;
        [SerializeField] AudioClip[] castSounds;
        [SerializeField] AudioClip normalBiteSound, legendBiteSound, fishLostSound, gettingFishSound, ropeSound;
        [SerializeField, Range(0, 1)] float normalBiteVolume = .4f;
        [SerializeField, Range(0, 1)] float legendBiteVolume = .4f;
        [SerializeField] AudioClip biteNoticeSound;
        [SerializeField, Range(0, 1)] float biteNoticeVolume = .65f;
        [SerializeField, Range(0, 1)] float fishLostVolume = .9f;
        [SerializeField, Range(0, 1)] float fishLostMusicMultiplier = .25f;
        [SerializeField, Range(0, 1)] float gettingFishVolume = .4f;
        [SerializeField, Range(0, 1)] float ropeVolume = .28f;
        MinigameAudio audioPlayback;
        double lostFishCueEnd;
        MinigameAudio AudioPlayback => audioPlayback ??= new MinigameAudio(gameObject);
        int nextCastSound;
        float netHitHighlight;
        UnityEngine.UI.Image zoneEdgeCue;
        int zoneEdgeDirection;
        float zoneEdgePulse;
        float pullingAnimationTime;
        [SerializeField] Vector2 caughtFishNetPosition = new Vector2(.68f, .30f);
        [SerializeField] Vector2 fishInNetSize = new Vector2(168, 92);
        [SerializeField] Sprite tornNetPullingFrame;
        [SerializeField] Vector2 tornNetGapPosition = new Vector2(.635f, .37f);
        UnityEngine.UI.Image detachedCrewImage, detachedNetImage;
        Sprite detachedCrewSprite, detachedIntactSprite, detachedTornSprite;
        bool tornEscapeActive;
        readonly System.Collections.Generic.List<(GameObject target, bool active)> tornEscapeHUD = new();
        static readonly Rect TornCrewCrop = new Rect(0, 0, 183, 180);
        static readonly Rect TornNetCrop = new Rect(180, 32, 78, 53);
        UnityEngine.UI.Image caughtFishInNet;
        int? nextFishOverride;

        void OnDisable()
        {
            ClearTornNetEscape();
            lostFishCueEnd = 0;
            audioPlayback?.Stop();
        }

        void Start()
        {
            boatRest=boat.position;pullRest=pullingCrew.anchoredPosition;netRest=pullingNet.anchoredPosition;
            pullingCrewImage=pullingCrew.GetComponent<UnityEngine.UI.Image>();
            if(crewBody)crewRest=crewBody.transform.localPosition;
            bubbleSortingOrders = new int[spotBubbles.Length];
            for (int i = 0; i < spotBubbles.Length; i++) if (spotBubbles[i]) bubbleSortingOrders[i] = spotBubbles[i].sortingOrder;
            startButton.onClick.AddListener(StartGame);retryButton.onClick.AddListener(Restart);
            if (continueButton) continueButton.onClick.AddListener(ContinueAfterClear);
            Restart();
        }
        void OnDestroy()
        {
            ClearTornNetEscape();
            if (detachedCrewSprite) Destroy(detachedCrewSprite);
            if (detachedTornSprite) Destroy(detachedTornSprite);
            if (startButton) startButton.onClick.RemoveListener(StartGame);
            if (retryButton) retryButton.onClick.RemoveListener(Restart);
            if (continueButton) continueButton.onClick.RemoveListener(ContinueAfterClear);
        }
        public void Restart()
        {
            int seed=randomSeed!=0?randomSeed:System.Environment.TickCount;
            Session=new NetFishingSession(settings,seed);
            leavingResults = false;
            // Cosmetic draws must not change fish movement, rewards or the existing balance RNG.
            fishRandom=new System.Random(seed^0x278FA);
            CurrentFish=null;CurrentFishIndex=-1;
            nextFishOverride=null;
            netHitHighlight=0;
            pullingAnimationTime=0;
            aligningCast = false;
            audioPlayback?.Stop();lostFishCueEnd=0;nextCastSound=0;Paused=false;boat.position=boatRest;ActiveSpot=-1;ChooseNextSpot();previous=Session.State;Refresh();
        }
        public void StartGame(){Session.Start();AudioPlayback.PrepareResponsiveEffects(3,fishLostSound,biteNoticeSound);AudioPlayback.SetMusic(fishingMusic,fishingMusicVolume);UpdateFishingEffectLoop();Refresh();}
        public void TogglePause(){if(Session==null||Session.State==NetFishingSession.Phase.Introduction||Session.State==NetFishingSession.Phase.Complete)return;Paused=!Paused;audioPlayback?.SetPaused(Paused);Refresh();}
        void Update()
        {
            if(Session==null)return;
            var k=Keyboard.current;var m=Mouse.current;
            if(k!=null&&k.escapeKey.wasPressedThisFrame)TogglePause();
            if(Paused)return;
            if (Session.State == NetFishingSession.Phase.Complete)
            {
                if (InteractionInput.ConfirmPressed(k)) ContinueAfterClear();
                else if (!leavingResults && k != null && k.rKey.wasPressedThisFrame) Restart();
                return;
            }
            if (PuzzleCompletion.ClearPressed)
            {
                Session.ClearForTesting();
                Tick(0, Vector2.zero, false, false);
                return;
            }
            if(Session.State==NetFishingSession.Phase.Introduction){if(k!=null&&k.enterKey.wasPressedThisFrame)StartGame();return;}
            if (k != null)
            {
                if (k.lKey.wasPressedThisFrame) nextFishOverride = 0;
                else if (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame) nextFishOverride = 1;
                else if (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame) nextFishOverride = 2;
                else if (k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame) nextFishOverride = 3;
                else if (k.digit4Key.wasPressedThisFrame || k.numpad4Key.wasPressedThisFrame) nextFishOverride = 4;
                else if (k.digit5Key.wasPressedThisFrame || k.numpad5Key.wasPressedThisFrame) nextFishOverride = 5;
                else if (k.digit6Key.wasPressedThisFrame || k.numpad6Key.wasPressedThisFrame) nextFishOverride = 6;
                else if (k.digit7Key.wasPressedThisFrame || k.numpad7Key.wasPressedThisFrame) nextFishOverride = 7;
                else if (k.digit8Key.wasPressedThisFrame || k.numpad8Key.wasPressedThisFrame) nextFishOverride = 8;
                else if (k.digit9Key.wasPressedThisFrame || k.numpad9Key.wasPressedThisFrame) nextFishOverride = 9;
            }
            if (Debug.isDebugBuild && k != null && (k.minusKey.wasPressedThisFrame || k.numpadMinusKey.wasPressedThisFrame))
            {
                Session.RestoreNetForTesting();
                netHitHighlight = 0;
                Tick(0, Vector2.zero, false, false);
                Refresh();
                return;
            }
            Vector2 direction=Vector2.zero;
            if(k!=null){direction.x=(k.dKey.isPressed||k.rightArrowKey.isPressed?1:0)-(k.aKey.isPressed||k.leftArrowKey.isPressed?1:0);direction.y=(k.wKey.isPressed||k.upArrowKey.isPressed?1:0)-(k.sKey.isPressed||k.downArrowKey.isPressed?1:0);}
            bool tap=(k!=null&&k.spaceKey.wasPressedThisFrame)||(m!=null&&m.leftButton.wasPressedThisFrame);
            bool cast=(k!=null&&(k.eKey.wasPressedThisFrame||k.spaceKey.wasPressedThisFrame));
            Tick(Time.deltaTime,direction,cast,tap,k!=null&&k.spaceKey.wasPressedThisFrame);
        }

        void ContinueAfterClear()
        {
            if (leavingResults || Session?.State != NetFishingSession.Phase.Complete ||
                !Application.CanStreamedLevelBeLoaded(nextScene)) return;

            leavingResults = true;
            SceneFadeTransition.Load(nextScene, .55f);
        }
        public bool TryCast()
        {
            if(Session==null||Session.State!=NetFishingSession.Phase.Exploring||fishingSpots.Length==0)return false;
            Vector3 spot = fishingSpots[ActiveSpot].position;
            Vector3 landing = spot - Vector3.up * netDepthBelowBubble;
            if (!CanCastAtSpot(spot)) return false;
            bool legend;
            int index = nextFishOverride.GetValueOrDefault() - 1;
            if (nextFishOverride == 0 && legendFish)
            {
                legend = true;
                SelectFish(true);
            }
            else if (index >= 0 && fishVariants != null && index < fishVariants.Length && fishVariants[index])
            {
                legend = false;
                CurrentFish = fishVariants[index];
                CurrentFishIndex = index;
                ShowSelectedFish();
            }
            else
            {
                legend = legendFish && fishRandom.NextDouble() < settings.legendChance;
                SelectFish(legend);
            }

            if (!Session.Cast(legend, CurrentFishIndex)) return false;
            nextFishOverride = null;
            castLanding = landing;
            castAlignmentTarget = GetCastAlignmentTarget(spot);
            aligningCast = (boat.position - castAlignmentTarget).sqrMagnitude > .0001f;
            if (!aligningCast) BeginAlignedCast();
            return true;
        }
        void BeginAlignedCast()
        {
            boat.position = castAlignmentTarget;
            aligningCast = false;
            castWaterEntry = waterEntryOffsetPixels != Vector2.zero && throwingFrames is { Length: > 0 }
                ? GetNetWaterEntry() : boat.position;
            if (castSounds != null && castSounds.Length > 0)
            {
                AudioPlayback.PlayEffect(castSounds[nextCastSound], castEffectVolume);
                nextCastSound = (nextCastSound + 1) % castSounds.Length;
            }
        }
        bool CanCastAtSpot(Vector3 spot)
        {
            Vector2 offset = spot - boat.position;
            return offset.x >= settings.castMinimumHorizontalDistance && offset.x <= settings.castRadius &&
                Mathf.Abs(offset.y) <= settings.castVerticalTolerance &&
                Vector2.Distance(boat.position, GetCastAlignmentTarget(spot)) <= settings.castAlignmentRadius;
        }
        Vector3 GetCastAlignmentTarget(Vector3 spot)
        {
            Vector3 entry = crewBody && throwingFrames is { Length: > 0 } ? GetNetWaterEntry() : boat.position;
            Vector3 target = boat.position + BubbleSurfacePoint(spot) - entry;
            target.x = Mathf.Clamp(target.x, settings.boatBounds.xMin, settings.boatBounds.xMax);
            target.y = Mathf.Clamp(target.y, settings.boatBounds.yMin, settings.boatBounds.yMax);
            target.z = boat.position.z;
            return target;
        }
        Vector3 BubbleSurfacePoint(Vector3 spot)
        {
            if (bubbleFrames == null || bubbleFrames.Length == 0 || !bubbleFrames[0]) return spot;
            Vector3 offset = (Vector3)(bubbleSurfaceOffsetPixels / bubbleFrames[0].pixelsPerUnit);
            return spot + offset;
        }

        int GetThrowingFrame(int count)
        {
            if (throwingFrameSeconds == null || throwingFrameSeconds.Length != count)
                return Mathf.Clamp(Mathf.FloorToInt(Session.PhaseTime / Mathf.Max(.01f, settings.castSeconds) * count), 0, count - 1);

            float elapsed = Session.PhaseTime;
            for (int frame = 0; frame < count - 1; frame++)
            {
                elapsed -= throwingFrameSeconds[frame];
                if (elapsed < 0f) return frame;
            }
            return count - 1;
        }

        Vector3 GetNetWaterEntry()
        {
            var pose = throwingFrames[throwingFrames.Length - 1];
            Vector3 restingWorld = crewBody.transform.parent.TransformPoint(crewRest);
            Vector3 entry = restingWorld
                + crewBody.transform.parent.TransformVector((Vector3)throwingCrewOffsetPixels / pose.pixelsPerUnit)
                + crewBody.transform.TransformVector((Vector3)waterEntryOffsetPixels / pose.pixelsPerUnit);
            return entry;
        }

        void SelectFish(bool legend)
        {
            if(legend)
            {
                CurrentFish=legendFish;
                CurrentFishIndex=fishVariants?.Length??0;
                ShowSelectedFish();
                return;
            }
            if(fishVariants==null)return;
            int totalWeight = 0;
            for (int i = 0; i < fishVariants.Length; i++)
                if (fishVariants[i]) totalWeight += FishSpawnWeight(i);
            if (totalWeight == 0) return;

            int chosen = fishRandom.Next(totalWeight);
            for (int i = 0; i < fishVariants.Length; i++)
            {
                if (!fishVariants[i]) continue;
                chosen -= FishSpawnWeight(i);
                if (chosen >= 0) continue;
                CurrentFish = fishVariants[i];
                CurrentFishIndex = i;
                break;
            }
            ShowSelectedFish();
        }
        int FishSpawnWeight(int index)
        {
            int leg = Session.JourneyLeg;
            var tuning = settings.TuningFor(index);
            if (tuning != null) return Mathf.Max(0, tuning.spawnWeights[leg - 1]);
            var weights = leg == 1 ? settings.earlyFishWeights
                : leg == 2 ? settings.middleFishWeights : settings.lateFishWeights;
            return Mathf.Max(0, weights[index < 4 ? 0 : index < 8 ? 1 : 2]);
        }

        void ShowSelectedFish()
        {
            if(!CurrentFish)return;
            var icon=fishRect.GetComponent<UnityEngine.UI.Image>();
            icon.sprite=CurrentFish;icon.preserveAspect=true;
            if(resultFishImage){resultFishImage.sprite=CurrentFish;resultFishImage.preserveAspect=true;}
        }
        public void Tick(float dt,Vector2 direction,bool cast,bool tap,bool advance=false)
        {
            if(Session==null||Paused)return;
            dt=Mathf.Clamp(dt,0,.1f);
            if(Session.State==NetFishingSession.Phase.Exploring)
            {
                var p=boat.position+(Vector3)Vector2.ClampMagnitude(direction,1)*settings.boatSpeed*dt;
                p.x=Mathf.Clamp(p.x,settings.boatBounds.xMin,settings.boatBounds.xMax);p.y=Mathf.Clamp(p.y,settings.boatBounds.yMin,settings.boatBounds.yMax);boat.position=p;
                bool startedCast = cast && TryCast();
                if (!startedCast && fishingSpots.Length > 0)
                {
                    SpotSecondsRemaining -= dt;
                    if (SpotSecondsRemaining <= 0) ChooseNextSpot();
                }
            }
            if (aligningCast && Session.State == NetFishingSession.Phase.Casting)
            {
                float distance = Vector3.Distance(boat.position, castAlignmentTarget);
                float moveTime = distance / settings.castAlignmentSpeed;
                boat.position = Vector3.MoveTowards(boat.position, castAlignmentTarget, settings.castAlignmentSpeed * dt);
                if (moveTime > dt)
                {
                    Refresh(dt);
                    return;
                }
                BeginAlignedCast();
                dt -= moveTime;
            }
            if (tap && Session.State == NetFishingSession.Phase.Fighting)
            {
                LastTapTime = Time.unscaledTime;
            }
            float integrityBefore = Session.Integrity;
            Session.Step(dt,tap,advance);
            netHitHighlight = Session.Integrity < integrityBefore ? .25f : Mathf.Max(0, netHitHighlight - dt);
            if(previous!=Session.State)
            {
                if (previous == NetFishingSession.Phase.Fighting)
                    audioPlayback?.StopTransientEffects();
                if(Session.State==NetFishingSession.Phase.Exploring&&previous!=NetFishingSession.Phase.Introduction&&fishingSpots.Length>0)
                    ChooseNextSpot();
                switch (Session.State)
                {
                    case NetFishingSession.Phase.Casting:
                    case NetFishingSession.Phase.BitePull:
                    case NetFishingSession.Phase.Waiting:
                        AudioPlayback.SetPhaseAudio(null, fadeOut: .1f);
                        if (Session.State == NetFishingSession.Phase.Waiting)
                            AudioPlayback.PlayEffect(splashSound, splashEffectVolume);
                        break;
                    case NetFishingSession.Phase.Bite:
                        AudioPlayback.SetPhaseAudio(biteNoticeSound, biteNoticeVolume, .03f, .1f);
                        break;
                    case NetFishingSession.Phase.Fighting:
                        pullingAnimationTime = 0;
                        AudioPlayback.SetPhaseAudio(Session.IsLegend ? legendBiteSound : normalBiteSound,
                            Session.IsLegend ? legendBiteVolume : normalBiteVolume, .05f, .1f, loop: true);
                        break;
                    case NetFishingSession.Phase.CatchReveal:
                        AudioPlayback.SetPhaseAudio(null, fadeOut: .1f);
                        break;
                    case NetFishingSession.Phase.Result:
                        if (Session.LastCatch > 0)
                            AudioPlayback.SetPhaseAudio(gettingFishSound, gettingFishVolume, .03f, .1f, loop: true);
                        else if (previous != NetFishingSession.Phase.FishEscape)
                            PlayLostFishCue();
                        break;
                    case NetFishingSession.Phase.FishEscape:
                    case NetFishingSession.Phase.TornNetEscape:
                        PlayLostFishCue();
                        break;
                    case NetFishingSession.Phase.Replacing:
                        break;
                    case NetFishingSession.Phase.Exploring:
                        AudioPlayback.SetPhaseAudio(null, fadeOut: .1f);
                        if (double.IsPositiveInfinity(lostFishCueEnd))
                            lostFishCueEnd = AudioSettings.dspTime + .25f;
                        break;
                    case NetFishingSession.Phase.Complete:
                        AudioPlayback.SetPhaseAudio(null, fadeOut: .1f);
                        AudioPlayback.SetMusic(null);
                        lostFishCueEnd = 0;
                        break;
                }
                previous=Session.State;
            }
            UpdateFishingEffectLoop();
            UpdateLostFishMusic();
            Refresh(dt);
        }

        void PlayLostFishCue()
        {
            AudioPlayback.SetPhaseAudio(fishLostSound, fishLostVolume, .03f, .1f,
                loop: true, startSeconds: .1f);
            if (fishLostSound)
            {
                lostFishCueEnd = double.PositiveInfinity;
                AudioPlayback.SetMusic(fishingMusic, fishingMusicVolume * fishLostMusicMultiplier);
            }
        }

        void UpdateLostFishMusic()
        {
            if (lostFishCueEnd <= 0) return;
            float remaining = (float)(lostFishCueEnd - AudioSettings.dspTime);
            float restore = 1f - Mathf.Clamp01(remaining / .25f);
            AudioPlayback.SetMusic(fishingMusic,
                fishingMusicVolume * Mathf.Lerp(fishLostMusicMultiplier, 1f, restore));
            if (remaining <= 0f) lostFishCueEnd = 0;
        }

        void UpdateFishingEffectLoop()
        {
            var state = Session.State;
            bool pulling = state == NetFishingSession.Phase.BitePull ||
                (state == NetFishingSession.Phase.Fighting && Session.Inside);
            bool bubbles = state is NetFishingSession.Phase.Exploring or NetFishingSession.Phase.Casting
                or NetFishingSession.Phase.Waiting or NetFishingSession.Phase.Bite;
            AudioPlayback.SetEffectLoop(pulling ? ropeSound : bubbles ? bubbleSound : null,
                pulling ? ropeVolume : bubbleEffectVolume, .08f, .12f);
        }
        void ResetSpotTimer() => SpotSecondsRemaining = Mathf.Max(1f, settings.spotLifetimeSeconds);

        void ChooseNextSpot()
        {
            ResetSpotTimer();
            if (fishingSpots.Length == 0) return;

            int previousSpot = ActiveSpot;
            Vector3 previousPosition = previousSpot >= 0 ? fishingSpots[previousSpot].position : Vector3.zero;
            ActiveSpot = (ActiveSpot + 1) % fishingSpots.Length;
            Transform marker = fishingSpots[ActiveSpot];

            // Every generated spot must be reachable from a legal boat position on its left.
            Rect boatBounds = settings.boatBounds;
            Vector2 min = boatBounds.min + new Vector2(settings.castMinimumHorizontalDistance, -settings.castVerticalTolerance);
            Vector2 max = boatBounds.max + new Vector2(settings.castRadius, settings.castVerticalTolerance);
            if (sceneCamera)
            {
                float depth = sceneCamera.WorldToViewportPoint(marker.position).z;
                Rect viewport = settings.spotViewportBounds;
                Vector3 visibleMin = sceneCamera.ViewportToWorldPoint(new Vector3(viewport.xMin, viewport.yMin, depth));
                Vector3 visibleMax = sceneCamera.ViewportToWorldPoint(new Vector3(viewport.xMax, viewport.yMax, depth));
                min = Vector2.Max(min, visibleMin);
                max = Vector2.Min(max, visibleMax);
            }
            if (min.x > max.x || min.y > max.y) return;

            Vector2 position = min;
            float minimumDistanceSquared = settings.minimumSpotSeparation * settings.minimumSpotSeparation;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                position = new Vector2(Random.Range(min.x, max.x), Random.Range(min.y, max.y));
                if (previousSpot < 0 || (position - (Vector2)previousPosition).sqrMagnitude >= minimumDistanceSquared)
                    break;
            }
            marker.position = new Vector3(position.x, position.y, marker.position.z);
        }
        public void Refresh() => Refresh(0);

        void Refresh(float dt)
        {
            if(Session==null)return;
            var state=Session.State;bool fighting=state==NetFishingSession.Phase.Fighting;
            if (state != NetFishingSession.Phase.TornNetEscape) ClearTornNetEscape();
            bool revealingCatch = state == NetFishingSession.Phase.CatchReveal;
            bool escapingFish = state is NetFishingSession.Phase.FishEscape or NetFishingSession.Phase.TornNetEscape;
            bool waitingForBite = state == NetFishingSession.Phase.Waiting || state == NetFishingSession.Phase.Bite;
            bool pullOnWater = state == NetFishingSession.Phase.BitePull;
            bool showHoldingNet = waitingForBite && crewBody && holdingNetFrames != null && holdingNetFrames.Length > 0;
            if(resultFishImage)resultFishImage.gameObject.SetActive(state==NetFishingSession.Phase.Result&&Session.LastCatch>0&&CurrentFish);
            if(worldRoot)worldRoot.SetActive(!fighting&&!revealingCatch&&!escapingFish&&state!=NetFishingSession.Phase.Result&&state!=NetFishingSession.Phase.Replacing&&state!=NetFishingSession.Phase.Complete);
            bool showCastGuide = state == NetFishingSession.Phase.Exploring && fishingSpots.Length > 0 && !Paused;
            promptText.gameObject.SetActive(showCastGuide);
            if(tearLeft)tearLeft.gameObject.SetActive(state==NetFishingSession.Phase.Replacing);
            if(tearRight)tearRight.gameObject.SetActive(false);
            if(crewBody)
            {
                bool holdingPose = false;
                crewBody.flipX=false;
                crewBody.sprite=crewIdle;
                if(state==NetFishingSession.Phase.Casting && !aligningCast)
                {
                    int count=throwingFrames?.Length??0;
                    if(count>0)
                    {
                        int frame=GetThrowingFrame(count);
                        crewBody.sprite=throwingFrames[frame];
                    }
                    else if(Session.PhaseTime<.35f)crewBody.sprite=crewThrow;
                }
                else if (pullOnWater && pullingFrames is { Length: > 0 })
                {
                    float progress = Mathf.Clamp01(Session.PhaseTime / Mathf.Max(.1f, settings.bitePullSeconds));
                    int frame = Mathf.Min(pullingFrames.Length - 1, Mathf.FloorToInt(progress * pullingFrames.Length));
                    crewBody.sprite = pullingFrames[frame];
                }
                else if (showHoldingNet || (pullOnWater && holdingNetFrames is { Length: > 0 }))
                {
                    float elapsed = Mathf.Max(0f, Session.CastElapsed - settings.castSeconds);
                    int frame = Mathf.FloorToInt(elapsed * holdingNetFramesPerSecond) % holdingNetFrames.Length;
                    crewBody.sprite = holdingNetFrames[frame];
                    holdingPose = true;
                }
                var pose=crewBody.sprite;
                crewBody.transform.localPosition=crewRest;
                if(pose&&pose!=crewIdle)
                    crewBody.transform.localPosition+=(Vector3)(throwingCrewOffsetPixels/pose.pixelsPerUnit);
                if (holdingPose && pose)
                    crewBody.transform.localPosition += crewBody.transform.localRotation * Vector3.Scale(
                        (Vector3)((waterEntryOffsetPixels - holdingNetBubbleOffsetPixels) / pose.pixelsPerUnit), crewBody.transform.localScale);
            }
            introduction.SetActive(state==NetFishingSession.Phase.Introduction);
            bool animateFills = fighting && fightPanel.activeSelf;
            fightPanel.SetActive(fighting || revealingCatch || escapingFish);resultPanel.SetActive(state==NetFishingSession.Phase.Result||state==NetFishingSession.Phase.Replacing);
            completePanel.SetActive(state==NetFishingSession.Phase.Complete);pausePanel.SetActive(Paused);
            countText.text=$"Fish Caught: {Session.FishCaught} / {settings.goalFish}";
            float catchAmount = Session.Progress / Session.ProgressRequired;
            float fillStep = 1 - Mathf.Exp(-dt / .06f);
            netFill.fillAmount = animateFills ? Mathf.Lerp(netFill.fillAmount, Session.Integrity, fillStep) : Session.Integrity;
            catchFill.fillAmount = animateFills ? Mathf.Lerp(catchFill.fillAmount, catchAmount, fillStep) : catchAmount;
            if (netGaugeStages != null && netGaugeStages.Length > 0)
            {
                int stage = Mathf.Clamp(Mathf.FloorToInt((1f - netFill.fillAmount) * netGaugeStages.Length), 0, netGaugeStages.Length - 1);
                netFill.sprite = netGaugeStages[stage];
                netFill.color = Color.white;
            }
            else netFill.color=Session.Integrity<.3f?new Color(.88f,.35f,.25f):new Color(.8f,.64f,.35f);
            if (netHitHighlight > 0)
                netFill.color = Color.Lerp(netFill.color, new Color(1f, .38f, .20f), netHitHighlight / .25f);
            var track = (RectTransform)fishRect.parent;
            track.gameObject.SetActive(!revealingCatch && !escapingFish);
            timerText.gameObject.SetActive(!revealingCatch && !escapingFish);
            // The 36x116 frame slice includes one transparent pixel and one border pixel.
            const float sideInset = 2f / 36f;
            const float borderInset = 2f / 116f;
            float usableWidth = Mathf.Max(1, track.rect.width * (1-2*sideInset));
            float usableHeight = Mathf.Max(1, track.rect.height * (1-2*borderInset));
            if (CurrentFish && gaugeCanvasUnitsPerPixel > 0)
            {
                Vector2 nativeSize = CurrentFish.rect.size * gaugeCanvasUnitsPerPixel;
                float fit = Mathf.Min(1f, Mathf.Min(usableWidth/nativeSize.x, usableHeight/nativeSize.y));
                Vector2 fittedSize = nativeSize * fit;
                if (fishRect.sizeDelta != fittedSize) fishRect.sizeDelta = fittedSize;
            }
            Session.FishTrackInset = Mathf.Clamp01(fishRect.rect.height * .5f / usableHeight);
            var zone = zoneRect.GetComponent<UnityEngine.UI.Image>();
            zone.type = UnityEngine.UI.Image.Type.Simple;
            zone.preserveAspect = false;
            float zoneBottom = Mathf.Lerp(borderInset, 1-borderInset, Session.Zone-Session.ZoneHeight*.5f);
            float zoneTop = Mathf.Lerp(borderInset, 1-borderInset, Session.Zone+Session.ZoneHeight*.5f);
            zoneRect.anchorMin = new Vector2(sideInset, zoneBottom);
            zoneRect.anchorMax = new Vector2(1-sideInset, zoneTop);
            zoneRect.offsetMin = zoneRect.offsetMax = Vector2.zero;
            zone.color = netGaugeStages != null && netGaugeStages.Length > 0
                ? new Color(.85f, .94f, .82f, Session.Inside ? 1f : .9f)
                : new Color32(114, 184, 91, Session.Inside ? (byte)255 : (byte)230);
            UpdateZoneEdgeCue(fighting, dt);
            fishRect.anchorMin=fishRect.anchorMax=new Vector2(.5f,Mathf.Lerp(borderInset,1-borderInset,Session.FishTrackPosition));fishRect.anchoredPosition=Vector2.zero;
            bool danger=fighting&&Session.Integrity<=.33f;
            if(fishWarningText)
            {
                fishWarningText.gameObject.SetActive(fighting&&(danger||Session.LegendWarning));
                fishWarningText.text=Session.LegendWarning?"Dash!":"Net at Risk";
            }
            if(fighting&&Session.LegendWarning)
            {
                float shake = Mathf.Clamp((usableWidth - fishRect.rect.width) * .5f, 0, 4);
                fishRect.anchoredPosition = new Vector2(Mathf.Sin(Session.FightTime*72)*shake,0);
            }
            timerText.text=$"Time Left: {Mathf.CeilToInt(Mathf.Max(0,Session.CatchLimitSeconds-Session.FightTime))}s";
            resultText.text=state==NetFishingSession.Phase.Replacing?$"{Session.ResultMessage}\n{Mathf.CeilToInt(Mathf.Max(0,settings.replacementSeconds-Session.PhaseTime))}s until the net is ready\nYour catch is saved":$"{Session.ResultMessage}\nFish Caught: {Session.FishCaught} / {settings.goalFish}";
            if(state==NetFishingSession.Phase.Result&&Session.ReachedMilestone)
                resultText.text += $"\n{(Session.JourneyLeg == 2 ? settings.middleFishingStartsAt : settings.lateFishingStartsAt)} fish caught!";
            if (state == NetFishingSession.Phase.Result || (state == NetFishingSession.Phase.Replacing && Session.PhaseTime >= settings.replacementSeconds))
                resultText.text += "\nPress Space to continue";
            if (state == NetFishingSession.Phase.Complete) RefreshEnding();
            biteText.text=state==NetFishingSession.Phase.Waiting?new string('.',1+Mathf.FloorToInt(Session.PhaseTime*2)%3):
                state==NetFishingSession.Phase.Bite?$"{(Session.IsLegend ? "!!" : "!")}\nSpace · {Mathf.Max(0, settings.biteNoticeSeconds - Session.PhaseTime):0.0}s":"";
            if (showCastGuide)
            {
                Vector3 spot = fishingSpots[ActiveSpot].position;
                bool ready = CanCastAtSpot(spot);
                var point = sceneCamera.WorldToViewportPoint(spot);
                var label = promptText.rectTransform;
                label.anchorMin = label.anchorMax = new Vector2(Mathf.Clamp(point.x, .14f, .86f), Mathf.Min(.92f, point.y + .08f));
                label.anchoredPosition = Vector2.zero;
                label.sizeDelta = new Vector2(230, 50);
                string time = fishingSpots.Length > 0 ? $"{Mathf.CeilToInt(SpotSecondsRemaining)}s" : "";
                string hint = ready ? "E / Space" : "";
                promptText.text = hint.Length == 0 ? time : (time.Length == 0 ? hint : $"{time}  {hint}");
            }
            if(waitingForBite && fishingSpots.Length>0)
            {
                var target=fishingSpots[ActiveSpot].position;
                var view=sceneCamera.WorldToViewportPoint(target);
                var r=(RectTransform)biteText.transform;r.anchorMin=r.anchorMax=new Vector2(view.x,view.y);r.anchoredPosition=new Vector2(0,38);
            }
            castNet.gameObject.SetActive(waitingForBite && !showHoldingNet);
            if(castNet.gameObject.activeSelf&&fishingSpots.Length>0)
            {
                float sink=state==NetFishingSession.Phase.Bite?1:Mathf.Clamp01(Session.PhaseTime/.65f);
                bool alignedEntry = waterEntryOffsetPixels != Vector2.zero;
                if (alignedEntry) sink = Mathf.SmoothStep(0f, 1f, sink);
                Vector3 waterEntry=alignedEntry ? castWaterEntry : castLanding+Vector3.up*.45f;
                castNet.position=Vector3.Lerp(waterEntry,castLanding,sink);
                var renderer=castNet.GetComponent<SpriteRenderer>();
                if(submergedNet)renderer.sprite=submergedNet;
                if (alignedEntry && crewBody)
                {
                    Vector3 scale = crewBody.transform.lossyScale;
                    var parentScale = castNet.parent ? castNet.parent.lossyScale : Vector3.one;
                    castNet.localScale = new Vector3(scale.x / parentScale.x, scale.y / parentScale.y, 1)
                        * Mathf.Lerp(1f, .86f, sink);
                }
                if(crewBody)renderer.sortingOrder=crewBody.sortingOrder-2;
                renderer.flipX=false;
                renderer.color=Color.Lerp(Color.white,new Color(.55f,.78f,1,.67f),sink);
            }
        }

        void UpdateZoneEdgeCue(bool fighting, float dt)
        {
            const float duration = .24f;
            int direction = fighting && !Session.Inside ? (Session.FishTrackPosition > Session.Zone ? 1 : -1) : 0;
            if (direction != zoneEdgeDirection)
            {
                zoneEdgeDirection = direction;
                zoneEdgePulse = direction == 0 ? 0 : duration;
            }
            else zoneEdgePulse = Mathf.Max(0, zoneEdgePulse - dt);

            if (zoneEdgePulse <= 0)
            {
                if (zoneEdgeCue) zoneEdgeCue.enabled = false;
                return;
            }
            if (!zoneEdgeCue)
            {
                var edge = new GameObject("Catch Zone Edge Cue", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                edge.transform.SetParent(zoneRect, false);
                zoneEdgeCue = edge.GetComponent<UnityEngine.UI.Image>();
                zoneEdgeCue.raycastTarget = false;
            }
            var rect = zoneEdgeCue.rectTransform;
            float edgeY = direction > 0 ? 1 : 0;
            rect.anchorMin = new Vector2(0, edgeY);
            rect.anchorMax = new Vector2(1, edgeY);
            rect.pivot = new Vector2(.5f, edgeY);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(0, Mathf.Max(3, gaugeCanvasUnitsPerPixel));
            zoneEdgeCue.color = new Color(1, .569f, .22f, zoneEdgePulse / duration);
            zoneEdgeCue.enabled = true;
        }
        void RefreshEnding()
        {
            int seconds = Mathf.FloorToInt(Session.Elapsed);
            completeText.text = $"Time  {seconds/60:00}:{seconds%60:00}";
            int? mostCaughtFish = Session.MostCaughtFish;
            if (endingCaughtText) endingCaughtText.text = $"Times caught  {Session.CatchCount(mostCaughtFish)}";
            if (endingEscapedText) endingEscapedText.text = $"Fish escaped  {Session.Escapes}";
            if (endingNetsText) endingNetsText.text = $"Nets torn  {Session.BrokenNets}";
            ShowEndingFish(endingCaughtFish, mostCaughtFish);
            ShowEndingFish(endingEscapedFish, Session.MostEscapedFish);
        }

        void ShowEndingFish(UnityEngine.UI.Image image, int? index)
        {
            if (!image) return;
            image.sprite = index == NetFishingSession.LegendStatisticsIndex ? legendFish
                : index.HasValue && index.Value >= 0 && index.Value < fishVariants.Length ? fishVariants[index.Value] : null;
            image.enabled = image.sprite != null;
        }

        void ShowCatchReveal()
        {
            float progress = Mathf.Clamp01(Session.PhaseTime / Mathf.Max(.1f, settings.catchRevealSeconds));
            float lift = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .6f, progress));
            float jump = Mathf.InverseLerp(.6f, 1, progress);
            pullingCrew.anchoredPosition = (Vector2)pullRest + new Vector2(-38f, 30f) * lift;
            pullingCrew.localRotation = Quaternion.identity;
            if (pullingCrewImage && pullingFrames is { Length: > 0 })
            {
                int frame = Mathf.Min(pullingFrames.Length - 1, Mathf.FloorToInt(lift * pullingFrames.Length));
                pullingCrewImage.sprite = pullingFrames[frame];
                pullingNet.gameObject.SetActive(false);
            }

            ShowFishInNet(progress, jump);
        }

        void ShowFishInNet(float struggle, float jump = 0)
        {
            if (!CurrentFish) return;
            if (!caughtFishInNet)
            {
                var fishObject = new GameObject("Fish in Net", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                fishObject.transform.SetParent(pullingCrew.parent, false);
                caughtFishInNet = fishObject.GetComponent<UnityEngine.UI.Image>();
                caughtFishInNet.preserveAspect = true;
                caughtFishInNet.raycastTarget = false;
            }

            caughtFishInNet.gameObject.SetActive(true);
            caughtFishInNet.sprite = CurrentFish;
            caughtFishInNet.color = Color.white;
            var netFish = caughtFishInNet.rectTransform;
            netFish.localScale = Vector3.one;
            var panel = (RectTransform)pullingCrew.parent;
            Vector2 jitter = new Vector2(Mathf.Sin(struggle * Mathf.PI * 8) * 8,
                Mathf.Sin(struggle * Mathf.PI * 6) * 5) * (1 - jump);
            Vector2 local = pullingCrew.rect.min + Vector2.Scale(pullingCrew.rect.size, caughtFishNetPosition) + jitter;
            Vector3 netCenter = pullingCrew.TransformPoint(local);
            float throwProgress = 1 - (1 - jump) * (1 - jump);
            if (jump > 0)
            {
                netFish.SetAsLastSibling();
                Vector3 center = panel.TransformPoint(panel.rect.center + Vector2.up * panel.rect.height * .06f);
                netFish.position = Vector3.Lerp(netCenter, center, throwProgress)
                    + panel.TransformVector(Vector3.up * (Mathf.Sin(jump * Mathf.PI) * panel.rect.height * .14f));
            }
            else
            {
                int crewIndex = pullingCrew.GetSiblingIndex();
                if (netFish.GetSiblingIndex() > crewIndex) netFish.SetSiblingIndex(crewIndex);
                netFish.position = netCenter;
            }

            netFish.sizeDelta = Vector2.Lerp(fishInNetSize, panel.rect.size * new Vector2(.88f, .75f), throwProgress);
            float netAngle = -24 + Mathf.Sin(struggle * Mathf.PI * 8) * 12;
            netFish.rotation = panel.rotation * Quaternion.Euler(0, 0, Mathf.Lerp(netAngle, 0, throwProgress));
        }
        UnityEngine.UI.Image CreateEscapeImage(string objectName)
        {
            var imageObject = new GameObject(objectName, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            imageObject.transform.SetParent(pullingCrew.parent, false);
            var image = imageObject.GetComponent<UnityEngine.UI.Image>();
            image.raycastTarget = false;
            image.preserveAspect = false;
            return image;
        }

        static Sprite CropEscapeSprite(Sprite source, Rect crop)
        {
            Rect sourceRect = source.rect;
            return Sprite.Create(source.texture, new Rect(sourceRect.position + crop.position, crop.size),
                new Vector2(.5f, .5f), source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        }

        void ClearTornNetEscape()
        {
            if (!tornEscapeActive) return;
            tornEscapeActive = false;
            if (pullingCrewImage) pullingCrewImage.enabled = true;
            if (detachedCrewImage) detachedCrewImage.gameObject.SetActive(false);
            if (detachedNetImage) detachedNetImage.gameObject.SetActive(false);
            if (detachedIntactSprite) Destroy(detachedIntactSprite);
            detachedIntactSprite = null;
            foreach (var entry in tornEscapeHUD) if (entry.target) entry.target.SetActive(entry.active);
            tornEscapeHUD.Clear();
        }

        void HideTornEscapeHUD()
        {
            var targets = new[] { netFill.transform.parent, catchFill.transform.parent,
                fightPanel.transform.Find("Catch Controls Panel"), fightPanel.transform.Find("ProgressLabel"),
                fightPanel.transform.Find("Fish Zone Label"),
                fightPanel.transform.parent.Find("Net Durability Panel"),
                fightPanel.transform.parent.Find("NetLabel") };
            foreach (var target in targets)
            {
                if (!target) continue;
                tornEscapeHUD.Add((target.gameObject, target.gameObject.activeSelf));
                target.gameObject.SetActive(false);
            }
        }

        bool ShowTornNetEscape(float progress)
        {
            if (!pullingCrewImage || !tornNetPullingFrame || pullingFrames == null || pullingFrames.Length == 0)
                return false;

            if (!tornEscapeActive)
            {
                int frame = Mathf.FloorToInt(pullingAnimationTime * Mathf.Max(1, pullingFramesPerSecond)) % pullingFrames.Length;
                var intactSource = pullingFrames[frame];
                if (!intactSource || intactSource.rect.width < TornNetCrop.xMax || intactSource.rect.height < TornNetCrop.yMax ||
                    tornNetPullingFrame.rect.width < TornNetCrop.xMax || tornNetPullingFrame.rect.height < TornNetCrop.yMax)
                    return false;

                if (!detachedCrewImage) detachedCrewImage = CreateEscapeImage("Released Net Crew");
                if (!detachedNetImage) detachedNetImage = CreateEscapeImage("Detached Net");
                if (!detachedCrewSprite) detachedCrewSprite = CropEscapeSprite(tornNetPullingFrame, TornCrewCrop);
                if (!detachedTornSprite) detachedTornSprite = CropEscapeSprite(tornNetPullingFrame, TornNetCrop);
                detachedIntactSprite = CropEscapeSprite(intactSource, TornNetCrop);
                detachedCrewImage.sprite = detachedCrewSprite;
                detachedCrewImage.gameObject.SetActive(true);
                detachedNetImage.gameObject.SetActive(true);
                pullingCrewImage.enabled = false;
                pullingNet.gameObject.SetActive(false);
                tornEscapeActive = true;
                HideTornEscapeHUD();
            }

            var panel = (RectTransform)pullingCrew.parent;
            var sourceSize = tornNetPullingFrame.rect.size;
            Vector2 pixelsToUI = new Vector2(pullingCrew.rect.width / sourceSize.x, pullingCrew.rect.height / sourceSize.y);
            Vector2 crewCenter = pullingCrew.rect.min + Vector2.Scale(TornCrewCrop.center, pixelsToUI);
            Vector2 netCenter = pullingCrew.rect.min + Vector2.Scale(TornNetCrop.center, pixelsToUI);
            float release = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .16f, progress));
            float zoom = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.10f, .49f, progress));
            var crewRect = detachedCrewImage.rectTransform;
            crewRect.sizeDelta = Vector2.Scale(TornCrewCrop.size, pixelsToUI);
            crewRect.position = pullingCrew.TransformPoint(crewCenter)
                - panel.TransformVector(Vector3.right * (90f * zoom));
            crewRect.rotation = panel.rotation;
            crewRect.SetAsLastSibling();

            Vector2 initialNetSize = Vector2.Scale(TornNetCrop.size, pixelsToUI);
            float zoomFactor = Mathf.Max(1, Mathf.Min(panel.rect.width * .48f / initialNetSize.x,
                panel.rect.height * .60f / initialNetSize.y));
            Vector2 netSize = initialNetSize * Mathf.Lerp(1, zoomFactor, zoom);
            Vector3 releasedPosition = pullingCrew.TransformPoint(netCenter) + panel.TransformVector(new Vector3(26 * release, -12 * release));
            Vector3 center = panel.TransformPoint(panel.rect.center);
            var netRect = detachedNetImage.rectTransform;
            netRect.position = Vector3.Lerp(releasedPosition, center, zoom);
            netRect.sizeDelta = netSize;
            netRect.rotation = panel.rotation;
            detachedNetImage.sprite = progress < .49f ? detachedIntactSprite : detachedTornSprite;

            ShowFishInNet(progress);
            if (!caughtFishInNet || !CurrentFish) return true;
            var fish = caughtFishInNet.rectTransform;
            Vector2 fishStart = new Vector2((caughtFishNetPosition.x * sourceSize.x - TornNetCrop.x) / TornNetCrop.width,
                (caughtFishNetPosition.y * sourceSize.y - TornNetCrop.y) / TornNetCrop.height);
            float through = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.49f, .70f, progress));
            float swim = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.70f, 1, progress));
            Vector2 local = Vector2.Lerp(fishStart, tornNetGapPosition, through);
            Vector2 netLocal = netRect.rect.min + Vector2.Scale(netRect.rect.size, local);
            Vector3 gapPosition = netRect.TransformPoint(netLocal);
            Vector2 fishSize = Vector2.Lerp(fishInNetSize, netSize * new Vector2(.43f, .43f), zoom);
            fish.sizeDelta = fishSize;
            Vector3 exit = panel.TransformPoint(new Vector2(panel.rect.xMax + fishSize.x, panel.InverseTransformPoint(gapPosition).y));
            fish.position = Vector3.Lerp(gapPosition, exit, swim)
                + panel.TransformVector(Vector3.up * Mathf.Sin(swim * Mathf.PI * 5) * 12);
            fish.rotation = panel.rotation * Quaternion.Euler(0, 0, Mathf.Sin(progress * 32) * 7);
            caughtFishInNet.color = Color.white;
            fish.SetAsLastSibling();
            if (progress < .70f) netRect.SetAsLastSibling();
            return true;
        }

        void ShowFishEscape(bool torn)
        {
            float duration = torn ? settings.tornNetEscapeSeconds : settings.fishEscapeSeconds;
            float progress = Mathf.Clamp01(Session.PhaseTime / Mathf.Max(.1f, duration));
            pullingCrew.anchoredPosition = (Vector2)pullRest;
            pullingCrew.localRotation = Quaternion.identity;
            if (torn && ShowTornNetEscape(progress)) return;
            if (pullingCrewImage && torn && tornNetPullingFrame)
            {
                pullingCrewImage.sprite = tornNetPullingFrame;
                pullingNet.gameObject.SetActive(false);
            }
            else if (pullingCrewImage && pullingFrames is { Length: > 0 })
            {
                int frame = Mathf.FloorToInt(pullingAnimationTime * Mathf.Max(1, pullingFramesPerSecond)) % pullingFrames.Length;
                pullingCrewImage.sprite = pullingFrames[frame];
                pullingNet.gameObject.SetActive(false);
            }

            ShowFishInNet(progress);
            if (!caughtFishInNet || !CurrentFish) return;
            var fish = caughtFishInNet.rectTransform;
            Vector2 start = pullingCrew.rect.min + Vector2.Scale(pullingCrew.rect.size, caughtFishNetPosition);
            Vector2 exit = torn
                ? pullingCrew.rect.min + Vector2.Scale(pullingCrew.rect.size, tornNetGapPosition)
                : start + new Vector2(24f, 58f);
            float through = Mathf.InverseLerp(0, .48f, progress);
            float swim = Mathf.InverseLerp(.48f, 1, progress);
            Vector2 local = Vector2.Lerp(start, exit, through) + new Vector2(-110, -100) * swim;
            if (!torn) local += Vector2.up * (Mathf.Sin(through * Mathf.PI) * 30f);
            fish.position = pullingCrew.TransformPoint(local);
            fish.sizeDelta = Vector2.Lerp(fishInNetSize, fishInNetSize * .42f, Mathf.SmoothStep(0, 1, progress));
            float escapeAngle = Mathf.Atan2(-100f, -110f) * Mathf.Rad2Deg;
            float angle = torn ? 145f : escapeAngle;
            fish.localRotation = Quaternion.Euler(0, 0, angle + Mathf.Sin(progress * 24) * (torn ? 14f : 8f));
            fish.localScale = torn ? Vector3.one : new Vector3(1f, -1f, 1f);
            if (swim > 0 || (!torn && through > .2f)) fish.SetAsLastSibling();
            caughtFishInNet.color = new Color(1, 1, 1, 1 - Mathf.InverseLerp(.7f, 1, progress));
        }
        void LateUpdate()
        {
            if(Session==null)return;
            for(int i=0;i<spotBubbles.Length;i++)if(spotBubbles[i]){bool active=i==ActiveSpot&&Session.State!=NetFishingSession.Phase.Complete;spotBubbles[i].gameObject.SetActive(active);if(active){float wave=Mathf.Sin(Time.time*3)*.12f;spotBubbles[i].transform.localScale=Vector3.one*(1+wave);spotBubbles[i].color=new Color(.75f,.96f,1,.7f+wave);}}
            bool netInWater = Session.State is NetFishingSession.Phase.Waiting or NetFishingSession.Phase.Bite;
            if (bubbleSortingOrders != null)
                for (int i = 0; i < spotBubbles.Length; i++)
                    if (spotBubbles[i]) spotBubbles[i].sortingOrder = netInWater && i == ActiveSpot && crewBody
                        ? crewBody.sortingOrder + 1 : bubbleSortingOrders[i];
            if(bubbleFrames!=null&&bubbleFrames.Length>0&&ActiveSpot<spotBubbles.Length&&spotBubbles[ActiveSpot])
                spotBubbles[ActiveSpot].sprite=bubbleFrames[Mathf.FloorToInt(Time.time*9)%bubbleFrames.Length];
            if (Session.State is NetFishingSession.Phase.TornNetEscape or NetFishingSession.Phase.FishEscape)
            {
                ShowFishEscape(Session.State == NetFishingSession.Phase.TornNetEscape);
                return;
            }
            if (Session.State == NetFishingSession.Phase.CatchReveal)
            {
                ShowCatchReveal();
                return;
            }
            if (caughtFishInNet && Session.State != NetFishingSession.Phase.Fighting) caughtFishInNet.gameObject.SetActive(false);
            if(Session.State==NetFishingSession.Phase.Fighting)
            {
                bool animatePull = Session.Inside && !Paused;
                if (animatePull) pullingAnimationTime += Time.deltaTime;
                if(pullingCrewImage&&pullingFrames!=null&&pullingFrames.Length>0)
                {
                    int frame=Mathf.FloorToInt(pullingAnimationTime*Mathf.Max(1,pullingFramesPerSecond))%pullingFrames.Length;
                    pullingCrewImage.sprite=pullingFrames[frame];
                    pullingCrew.anchoredPosition=(Vector2)pullRest;
                    pullingCrew.localRotation=Quaternion.identity;
                    pullingNet.gameObject.SetActive(false);
                }
                else if (animatePull)
                {
                    float pull=Mathf.Exp(-Mathf.Max(0,Time.unscaledTime-LastTapTime)*10);
                    pullingCrew.anchoredPosition=(Vector2)pullRest+new Vector2(-pull*9,Mathf.Sin(Time.time*4)*2);
                    pullingCrew.localRotation=Quaternion.Euler(0,0,pull*2);
                    pullingNet.anchoredPosition=(Vector2)netRest+new Vector2(-pull*15,pull*5);
                    pullingNetImage.color=Color.Lerp(new Color(.78f,.94f,1),new Color(.95f,.38f,.28f),1-Session.Integrity);
                }
                if(Session.Integrity<=.33f&&animatePull)
                    pullingCrew.anchoredPosition+=new Vector2(Mathf.Sin(Session.FightTime*65)*3,0);
                ShowFishInNet(Session.PhaseTime * .8f);
            }
        }
    }
}
