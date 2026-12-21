using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
namespace CrossTheLine.Minigames
{
    public sealed partial class FastingTopDownGame : MonoBehaviour
    {
        [Header("배경음 · 공통 효과음")]
        [SerializeField, HideInInspector] AudioClip desertMusic, caveMusic, ruinsMusic, finalMusic, alternateFinalMusic;
        [SerializeField, HideInInspector, Range(0,1)] float stageMusicVolume = .42f;
        [SerializeField, HideInInspector] AudioClip stage1Music, stage2Music, stage3Music, stage4Music;
        [SerializeField, HideInInspector, Range(0,1), UnityEngine.Serialization.FormerlySerializedAs("stageMusicLayerVolume"),
            UnityEngine.Serialization.FormerlySerializedAs("stage1MusicVolume")] float stage1MusicVolume = .25f;
        [SerializeField, HideInInspector, Range(0,1)] float stage2MusicVolume = .25f;
        [SerializeField, HideInInspector, Range(0,1)] float stage3MusicVolume = .25f;
        [SerializeField, HideInInspector, Range(0,1)] float stage4MusicVolume = .25f;
        [Header("공통 효과음")]
        [SerializeField] AudioClip waterDrink, shieldBreak, ruinsWallBreak;
        [SerializeField, Range(0, 1)] float waterDrinkVolume = .65f;
        [SerializeField, Range(0, 1)] float ruinsWallBreakVolume = .8f;
        [SerializeField, Min(.01f)] float batAppearanceSoundSeconds = .45f;
        [SerializeField, Min(.01f)] float batHitSoundSeconds = .25f;
        [SerializeField, Min(.01f)] float sandHitSoundSeconds = .8f;

        [Header("수통과 이동")]
        [SerializeField, Min(0)] float waterHeal = 1f;
        [SerializeField, Min(0)] float waterBoostSeconds = 3f;
        [SerializeField, Min(0)] float waterSpeedMultiplier = 1.3f;
        [SerializeField, Min(0)] float waterUseProtectionSeconds = .5f;
        [SerializeField, Min(0)] float waterRefillProtectionSeconds = .15f;
        [SerializeField, Range(0, 1)] float slowMoveMultiplier = .55f;
        [Header("미니게임 진행 효과음")]
        [SerializeField] AudioClip successStage, changeStage, completeMinigame, getItem, feverLoop;
        [SerializeField, Range(0f, 1f)] float getItemVolume = .65f;
        [SerializeField] AudioClip prayerLoop;
        [SerializeField, Range(0,1)] float prayerLoopVolume = .43f;
        [SerializeField, Range(0,1)] float feverLoopVolume = .24f;
        [SerializeField, Range(0,1)] float shieldBreakVolume = .4f;
        [Header("Background mix clarity")]
        [SerializeField, Range(.1f, 1f)] float combinedMusicGainLimit = .9f;
        [SerializeField, Range(0, 1)] float backgroundGainWhilePraying = .72f;
        [SerializeField, Range(0, 1)] float musicGainWhilePraying = .65f;
        [SerializeField, Range(0, 1)] float musicGainWhileFever = .75f;
        [SerializeField, Range(0, 1)] float musicGainDuringEffects = .82f;
        [SerializeField, Min(.01f)] float musicDuckAttackSeconds = .18f, musicDuckReleaseSeconds = .55f;
        float backgroundBaseGain, layerBaseGain, backgroundDuck = 1, layerDuck = 1;
        bool useAlternateFinalMusic, useAlternateLaugh;
        MinigameAudio audioPlayback, stageMusicLayerPlayback;
        MinigameAudio AudioPlayback => audioPlayback ??= new MinigameAudio(gameObject);

        AudioSource prayerAudio;
        float prayerFadeStart, prayerFadeTarget, prayerFadeElapsed;


        void OnDisable()
        {
            UnsubscribeArtworkRendering();
            pillarShakeRemaining = 0f;
            if (gameCamera) gameCamera.ResetWorldToCameraMatrix();
            if (prayerAudio) prayerAudio.Stop();
            prayerFadeStart = prayerFadeTarget = prayerFadeElapsed = 0;
            backgroundDuck = layerDuck = 1;
            audioPlayback?.Stop();
            stageMusicLayerPlayback?.Stop();
        }

        void SyncPrayerAudio(float deltaTime)
        {
            bool shouldPlay = Running && Praying && swap <= 0 && Prayer < PrayerTarget && prayerLoop;
            if (!prayerAudio)
            {
                if (!shouldPlay) return;
                prayerAudio = gameObject.AddComponent<AudioSource>();
                prayerAudio.playOnAwake = false;
                prayerAudio.spatialBlend = 0;
                prayerAudio.loop = true;
            }
            if (shouldPlay)
            {
                if (prayerAudio.clip != prayerLoop) prayerAudio.clip = prayerLoop;
                if (!prayerAudio.isPlaying)
                {
                    prayerAudio.volume = 0;
                    prayerAudio.Play();
                }
            }

            float target = shouldPlay ? prayerLoopVolume : 0;
            if (!Mathf.Approximately(target, prayerFadeTarget))
            {
                prayerFadeStart = prayerAudio.volume;
                prayerFadeTarget = target;
                prayerFadeElapsed = 0;
            }

            float duration = shouldPlay ? MinigameFadeVoice.AtmosphereFadeIn : MinigameFadeVoice.AtmosphereFadeOut;
            prayerFadeElapsed = Mathf.Min(duration, prayerFadeElapsed + deltaTime);
            prayerAudio.volume = Mathf.SmoothStep(prayerFadeStart, prayerFadeTarget, prayerFadeElapsed / duration);
            if (!shouldPlay && prayerAudio.volume <= 0 && prayerAudio.isPlaying) prayerAudio.Stop();
        }
        void SyncStageAudioMix(float dt)
        {
            if (!Running) return;
            bool prayer = (Praying || PrayerPreparing) && Prayer < PrayerTarget && swap <= 0 && prayerLoop;
            bool effects = audioPlayback != null && audioPlayback.HasActiveTransient;
            if (!effects)
                foreach (var h in hazards)
                    if (h && h.HasActiveAppearanceSound) { effects = true; break; }

            float common = FeverActive ? musicGainWhileFever : effects ? musicGainDuringEffects : 1;
            if (effects) common = Mathf.Min(common, musicGainDuringEffects);
            float backgroundTarget = prayer ? Mathf.Min(common, backgroundGainWhilePraying) : common;
            float layerTarget = prayer ? Mathf.Min(common, musicGainWhilePraying) : common;
            backgroundDuck = Mathf.MoveTowards(backgroundDuck, backgroundTarget,
                dt / Mathf.Max(.01f, backgroundTarget < backgroundDuck ? musicDuckAttackSeconds : musicDuckReleaseSeconds));
            layerDuck = Mathf.MoveTowards(layerDuck, layerTarget,
                dt / Mathf.Max(.01f, layerTarget < layerDuck ? musicDuckAttackSeconds : musicDuckReleaseSeconds));
            audioPlayback?.SetMusicGain(backgroundBaseGain * backgroundDuck);
            stageMusicLayerPlayback?.SetMusicGain(layerBaseGain * layerDuck);
        }

        internal void PlayReaperLaugh(FastingReaperSweep reaper)
        {
            var clip = useAlternateLaugh && reaper.alternatePreparationSound
                ? reaper.alternatePreparationSound : reaper.preparationSound;
            PlayObstacleSound(clip, reaper.preparationSoundVolume);
            useAlternateLaugh = !useAlternateLaugh;
        }

        internal void PlayObstacleSound(AudioClip clip, float volume)
        {
            if (clip) AudioPlayback.PlayEffect(clip, volume);
        }

        public FastingTopDownSettings settings;
        public FastingSpawnSettings spawnSettings;
        public bool TryChooseObstacle(out FastingTopDownHazard.Kind kind){if(spawnSettings){bool chosen=spawnSettings.TryPick(StageIndex,out kind);if(chosen)CurrentBalance.selected[(int)kind]++;return chosen;}kind=ChooseKind();CurrentBalance.selected[(int)kind]++;return true;}
        public Transform player,world,hazardRoot,gate;
        public Camera gameCamera;
        public SpriteRenderer playerBody,feet;
        public Sprite idle,prayingSprite;
        public FastingTopDownEntity[] entities;
        public FastingTopDownHazard hazardPrefab;
        public FastingDesertObstacleArt desertArt;
        public FastingEffectSprites effectSprites;
        public FastingPlayArea playArea;
        public FastingHitFeedback hitFeedback;
        public FastingScreenHitFeedback screenHitFeedback;
        public SpriteRenderer[] backgrounds,laneGuides;
        public TMP_Text heading,status,items,help,result;
        public UnityEngine.UI.Image prayerFill,transition;
        public UnityEngine.UI.Image[] hearts,visionPanels;
        public Sprite fullHeart,halfHeart,emptyHeart;
        public FastingVisionMask caveVisionMask;
        public GameObject introduction,resultPanel;
        public UnityEngine.UI.Button startButton,retryButton;
        public int StageIndex{get;private set;}
        public float Health{get;private set;}
        public float Prayer{get;private set;} public float PrayerTarget=>settings.GetPrayerTarget(StageIndex);
        public float Elapsed{get;private set;}
        public bool Running{get;private set;}
        public bool Complete{get;private set;}
        public bool Shielded=>ShieldCount>0;
        public bool HasWater{get;private set;}
        public string Message{get;private set;}="";
        public bool Praying{get;private set;}
        float prayerHeldFor;
        float batDragRemaining, batDragStartY;
        FastingTopDownHazard caveOpeningBat;
        float caveOpeningSeconds;
        bool caveOpeningSpawned;
        FastingTopDownHazard carryingBat;
        public float SlowRemaining=>slow; public float PrayerBlockRemaining=>Mathf.Max(prayerLock,root);
        public float VisionRemaining=>vision;
        public IReadOnlyList<FastingTopDownHazard> Hazards=>hazards;
        readonly List<FastingTopDownHazard> hazards=new List<FastingTopDownHazard>();
        float thornSlow;float wave,grace,slow,root,prayerLock,vision,buff,fever,swap,waterGrace,restart,waterNotice;
        int flames,waveNumber,lastVisionWave; float cameraY; public float CurrentSpeed=>settings.StageSpeed(StageIndex)*settings.scrollSpeedMultiplier; public int FlameStacks=>flames; public bool FeverActive=>fever>0; public float FeverRemaining=>fever; public float FireGauge=>FeverActive?Mathf.Clamp01(fever/settings.feverSeconds):Mathf.Clamp01((float)flames/Mathf.Max(1,settings.flamesForFever));
        bool failed; float waterBoost,reverse; bool gateArmed; Vector3[] entityStarts,backgroundStarts; public bool GateVisible=>gateArmed;
        static string beginOnArrivalScene;
        bool beginAfterArrivalFade;
        [SerializeField] FastingTutorial tutorial;

        public static void BeginOnArrival(string sceneName) => beginOnArrivalScene = sceneName;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetArrival() => beginOnArrivalScene = null;

        void ConfigureOriginalArtwork()
        {
            const int pixelsPerUnit=10;
            var pixelCamera=gameCamera.GetComponent<UnityEngine.Rendering.Universal.PixelPerfectCamera>();
            if(pixelCamera){pixelCamera.assetsPPU=pixelsPerUnit;pixelCamera.refResolutionX=320;pixelCamera.refResolutionY=180;}
            gameCamera.orthographicSize=180f/(2f*pixelsPerUnit);
            for(int i=0;i<backgrounds.Length;i++)
            {
                var tile=backgrounds[i];if(!tile||!tile.sprite)continue;
                tile.transform.localScale=Vector3.one;
                Vector3 center=new Vector3(0,-2+i*tile.sprite.bounds.size.y,tile.transform.position.z);
                tile.transform.position=center-tile.sprite.bounds.center;
            }
            if(playerBody&&playerBody.sprite)
            {
                var sprite=playerBody.sprite;
                playerBody.transform.localScale=Vector3.one;
                var position=playerBody.transform.localPosition;
                position.y=-.11875f-sprite.bounds.min.y;
                playerBody.transform.localPosition=position;
                if(playArea)playArea.visibleSpriteRect=new Rect(sprite.bounds.min,sprite.bounds.size);
                if(hitFeedback)hitFeedback.CaptureRestPose();
            }
            foreach(var entity in entities)if(entity)entity.UseOriginalArtwork();
        }

        void Start()
        {
            InitializeStageConfigurations();
            ConfigureOriginalArtwork();
            CacheMapStarts();
            Application.runInBackground = true;
            JourneyRuntimeFonts.Apply(gameObject.scene);
            startButton.onClick.AddListener(Begin);
            retryButton.onClick.AddListener(Begin);
            ResetState();
            beginAfterArrivalFade = gameObject.scene.name == beginOnArrivalScene;
            if (beginAfterArrivalFade) beginOnArrivalScene = null;
            introduction.SetActive(!beginAfterArrivalFade);
            Running = false;
            Refresh();
        }
        void OnDestroy(){ReleaseStageConfigurations();if(startButton)startButton.onClick.RemoveListener(Begin);if(retryButton)retryButton.onClick.RemoveListener(Begin);}
        int testStartStage;
        GameOverMenu defeatMenu;
        public void BeginStageForTesting(int stage){testStartStage=Mathf.Clamp(stage,0,3);PrepareRun(false);}
        public void Begin() => PrepareRun(true);

        void PrepareRun(bool showTutorial)
        {
            CloseDefeatMenu();
            if (tutorial && tutorial.gameObject.activeSelf) tutorial.gameObject.SetActive(false);
            ResetState();
            if (testStartStage > 0)
            {
                StageIndex = testStartStage;
                ApplyStage(true);
            }
            introduction.SetActive(false);
            Running = false;
            if (showTutorial && StageIndex == 0 && tutorial && tutorial.TryOpen(this))
            {
                Refresh();
                return;
            }
            StartGameplay();
        }

        void StartGameplay()
        {
            Running = true;
            UpdateStageMusic();
            Refresh();
        }
        float pillarShakeRemaining;
        void ClearHazards(){ReleaseCarryingBat();foreach(var h in hazards)if(h)Destroy(h.gameObject);hazards.Clear();pillarShakeRemaining=0;if(gameCamera)gameCamera.ResetWorldToCameraMatrix();}
        void ResetState(){lastMazePage=-1;audioPlayback?.SetEffectLoop(null);ResetBalance();if(caveVisionMask)caveVisionMask.Clear();thornSlow=0;ResetRunStatistics();if(endingView)endingView.gameObject.SetActive(false);if(hitVignette)hitVignette.Clear();prayerHeldFor=0;grace=0;RefreshInvulnerability();if(screenHitFeedback)screenHitFeedback.Clear();if(hitFeedback)hitFeedback.Clear();ClearHazards();StageIndex=0;ApplyStageConfiguration();Health=settings.maximumHealth;Prayer=0;Elapsed=0;ResetShields();HasWater=true;Complete=false;failed=false;Praying=false;restart=0;flames=0;waveNumber=0;buff=fever=grace=slow=root=prayerLock=vision=swap=waterGrace=0;waterBoost=reverse=0;wave=2;Message="WASD 이동 · Space 기도 · E 수통";resultPanel.SetActive(false);player.position=Vector3.zero;ApplyStage(true);}
        void Update()
        {
            if (beginAfterArrivalFade)
            {
                if (SceneFadeTransition.IsTransitioning) return;
                beginAfterArrivalFade = false;
                Begin();
                return;
            }

            if (Complete) return;

            if (PuzzleCompletion.ClearPressed)
            {
                CompleteRun();
                return;
            }

            if (failed && defeatMenu) return;

            var keyboard = Keyboard.current;
            if (tutorial && tutorial.isActiveAndEnabled)
            {
                if (InteractionInput.ConfirmPressed(keyboard) && tutorial.AdvanceStep())
                    StartGameplay();
                return;
            }

            if (keyboard != null)
            {
                int stage = ReadStageShortcut(keyboard);
                if (stage >= 0)
                {
                    BeginStageForTesting(stage);
                    return;
                }

                if (keyboard.rKey.wasPressedThisFrame ||
                    (!Running && introduction.activeSelf && keyboard.enterKey.wasPressedThisFrame))
                {
                    Begin();
                    return;
                }
            }

            if (!Running) return;

            Vector2 direction = Vector2.zero;
            if (keyboard != null)
            {
                direction.x = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1 : 0)
                    - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1 : 0);
                direction.y = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1 : 0)
                    - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1 : 0);
                if (keyboard.eKey.wasPressedThisFrame) UseWater();
            }

            Tick(Time.deltaTime, direction, keyboard != null && keyboard.spaceKey.isPressed);
        }

        static int ReadStageShortcut(Keyboard keyboard)
        {
            if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame) return 0;
            if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame) return 1;
            if (keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame) return 2;
            if (keyboard.digit4Key.wasPressedThisFrame || keyboard.numpad4Key.wasPressedThisFrame) return 3;
            return -1;
        }
        public bool CanMove(Vector2 p)=>playArea?playArea.Contains(p):Mathf.Abs(p.x)<=6.7f&&p.y>=0;
        public void Tick(float dt,Vector2 direction,bool legacyPrayerInput=false)
        {
            if(!Running)return;dt=Mathf.Clamp(dt,0,.1f);Elapsed+=dt;CurrentBalance.seconds+=dt;grace=Mathf.Max(0,grace-dt);RefreshInvulnerability();
            pillarShakeRemaining = Mathf.Max(0f, pillarShakeRemaining - dt);
            if(caveVisionMask)caveVisionMask.Advance(dt);if(failed)return;
            if (swap > 0) { AdvanceStageBlink(dt); return; }
            thornSlow=Mathf.Max(0,thornSlow-dt);slow=Mathf.Max(0,slow-dt);root=Mathf.Max(0,root-dt);prayerLock=Mathf.Max(0,prayerLock-dt);vision=Mathf.Max(0,vision-dt);buff=Mathf.Max(0,buff-dt);waterGrace=Mathf.Max(0,waterGrace-dt);waterNotice=Mathf.Max(0,waterNotice-dt);waterBoost=Mathf.Max(0,waterBoost-dt);reverse=Mathf.Max(0,reverse-dt);if(reverse>0)direction=-direction;
            Vector2 from=player.position;
            bool prayerEngaged=legacyPrayerInput&&Prayer<PrayerTarget&&PrayerBlockRemaining<=0;
            float previousHold=prayerHeldFor;
            prayerHeldFor=prayerEngaged?prayerHeldFor+dt:0;
            float readyAfter=Mathf.Max(0,settings.prayerPreparationSeconds);
            Praying=prayerEngaged&&prayerHeldFor>=readyAfter;
            float chargingTime=prayerEngaged?Mathf.Max(0,prayerHeldFor-Mathf.Max(previousHold,readyAfter)):0;
            if(Praying){DirectPrayerSeconds+=chargingTime;float boostedTime=fever>0?Mathf.Clamp(fever-(dt-chargingTime),0,chargingTime):0;float beforePrayer=Prayer;Prayer=Mathf.Min(PrayerTarget,Prayer+settings.prayerPerSecond*(buff>0?1.5f:1)*(chargingTime+boostedTime));CurrentBalance.directPrayer+=Prayer-beforePrayer;}
            ConsumeFever(dt);
            cameraY+=CurrentSpeed*dt;
            if(playArea)
            {
                Follow();
                // Scrolling moves the valid rectangle before input is applied. Bring both
                // coordinates inside it first so the new bottom edge cannot reject lateral input.
                player.position=playArea.Clamp(player.position);
            }
            if (batDragRemaining > 0)
            {
                batDragRemaining = Mathf.Max(0, batDragRemaining - dt);
                float bottom = playArea ? playArea.RootArea.yMin : Mathf.Max(0, cameraY-3.8f);
                float t = 1 - batDragRemaining / Mathf.Max(.1f, settings.batDragSeconds);
                var position = player.position;
                position.y = Mathf.Lerp(batDragStartY, bottom, 1-(1-t)*(1-t));
                player.position = position;
            }
            else if(root<=0)
            {
                Vector2 input = Vector2.ClampMagnitude(direction, 1);
                Vector2 motion = input * settings.manualMoveSpeed;
                // Offset the automatic advance when the player moves backward.
                if (input.y < 0)
                    motion.y += input.y * (CurrentSpeed - settings.manualMoveSpeed * .1f);
                motion *= (prayerEngaged ? settings.prayerMoveMultiplier : 1)
                    * (slow > 0 ? slowMoveMultiplier : thornSlow > 0 ? settings.thornMoveMultiplier : 1)
                    * (waterBoost > 0 ? waterSpeedMultiplier : 1) * dt;
                Vector2 target=player.position;target.x=playArea?playArea.Clamp(target+new Vector2(motion.x,0)).x:Mathf.Clamp(target.x+motion.x,-6.7f,6.7f);
                if(CanMove(target))player.position=target;else Message="바위에 막힘 · 다른 방향으로 피하세요";
                target=player.position;target.y=playArea?playArea.Clamp(target+new Vector2(0,CurrentSpeed*dt+motion.y)).y:Mathf.Max(0,target.y+CurrentSpeed*dt+motion.y);
                if(CanMove(target))player.position=target;else Message="앞이 막힘 · 좌우로 피하세요";
            }
            BlockRuinsWalls(from);KeepInsideCamera();
            UpdateCarryingBat(dt);
            RefreshInvulnerability();
            Vector2 to=player.position;
            foreach(var e in entities){if(!e||!e.gameObject.activeSelf)continue;if(e.kind==FastingTopDownEntity.Kind.Cover)continue;if(e.consumed||!e.Contains(to))continue;
                if(e.kind==FastingTopDownEntity.Kind.Water){if(StageIndex<3&&!HasWater){HasWater=true;waterGrace=waterRefillProtectionSeconds;e.SetUsed(true);AudioPlayback.PlayEffect(getItem,getItemVolume);CurrentBalance.pickups[(int)e.kind]++;Message="수통 충전 · 이 우물은 사용 완료";}}
                else Collect(e);
            }
            for (int i = hazards.Count - 1; i >= 0; i--)
            {
                var h = hazards[i];
                if (!h) { hazards.RemoveAt(i); continue; }
                h.UpdateApproach(to);
                if (h.TrackVisibility(gameCamera, dt)) PlayHazardAppearance(h);
                bool contact = h.Advance(dt, from, to, out _);
                if (h.PillarEruptedThisStep)
                {
                    if (pillarShakeRemaining <= 0f)
                        AudioPlayback.PlayCue(h.hitSound, .24f, .28f, replace: false);
                    pillarShakeRemaining = .13f;
                }
                if (contact && h.ReadyToHit && !(StageIndex == 2 && h.kind == FastingTopDownHazard.Kind.Wall))
                {
                    int shieldsBefore = ShieldCount;
                    bool damaged = TryDamage(h.kind.ToString(), h);
                    if (damaged && Running && h.kind == FastingTopDownHazard.Kind.Bat)
                    {
                        ApplyEffect(h.kind);
                        BeginBatCarry(h);
                        hazards.RemoveAt(i);
                        continue;
                    }
                    if (damaged || ShieldCount < shieldsBefore)
                    {
                        if (h.riseTriggerDistance > 0 || h.kind == FastingTopDownHazard.Kind.Pillar)
                            h.ConsumeRiseHit();
                        else if (h.kind != FastingTopDownHazard.Kind.Reaper &&
                            (StageIndex != 2 || h.kind != FastingTopDownHazard.Kind.Wall))
                        {
                            h.spent = true;
                            h.gameObject.SetActive(false);
                        }
                        if (damaged) ApplyEffect(h.kind);
                    }
                }
                float screenBottom = cameraY - gameCamera.orthographicSize;
                bool passedScreen = h.kind == FastingTopDownHazard.Kind.Pillar
                    ? h.body.bounds.max.y < screenBottom
                    : h.transform.position.y < screenBottom - 3;
                if (passedScreen || SideHazardExited(h))
                {
                    if (!h.spent && !h.RiseHitConsumed) AvoidedHazards++;
                    h.spent = true;
                    h.gameObject.SetActive(false);
                }
                if (h.spent) { Destroy(h.gameObject); hazards.RemoveAt(i); }
            }
            if (!TickCaveOpening(dt))
            {
                if(encounterDirector)encounterDirector.Tick(dt);else{wave-=dt;if(wave<=0){SpawnWave();wave=settings.NextSpawnInterval(StageIndex);}}
            }
            if(StageIndex>0&&waveNumber>0&&waveNumber%4==0&&lastVisionWave!=waveNumber){vision=settings.visionSeconds;lastVisionWave=waveNumber;}
            ArmGateIfReady();RecycleMap();
            if (!failed && gateArmed && player.position.y >= gate.position.y - .05f && Prayer >= PrayerTarget)
            {
                if (StageIndex == 3)
                    CompleteRun();
                else
                {
                    AudioPlayback.PlayEffect(changeStage);
                    swap = StageBlinkSeconds;
                    ClearHazards();
                    Message = "기도 완료 · 다음 장소로 이동";
                }
            }
            Follow();Refresh();
        }

        void CompleteRun()
        {
            CloseDefeatMenu();
            Complete = true;
            Running = false;
            introduction.SetActive(false);
            if (tutorial) tutorial.gameObject.SetActive(false);
            resultPanel.SetActive(false);
            AudioPlayback.SetEffectLoop(null);
            AudioPlayback.SetMusic(null);
            stageMusicLayerPlayback?.SetMusic(null);
            AudioPlayback.PlayEffect(completeMinigame);
            ShowCompletedRun();
        }

        public bool TryDamage(string cause) => TryDamage(cause, null);

        bool TryDamage(string cause, FastingTopDownHazard hazard)
        {
            if (!Running || Invulnerable || failed) return false;
            if (Shielded)
            {
                bool isReaper = hazard
                    ? hazard.kind == FastingTopDownHazard.Kind.Reaper
                    : cause == nameof(FastingTopDownHazard.Kind.Reaper);
                BreakShield(consumeAll: isReaper);
                return false;
            }

            prayerHeldFor = 0;
            Praying = false;
            float previousHealth = Health;
            float amount = DamageFor(cause);
            Health = Mathf.Max(0, Health - amount);
            if (Health < previousHealth)
            {
                RecordDamage(cause, hazard);
                PlayObstacleHit(cause, hazard);
                if (hitVignette) hitVignette.PlayDamage(cause);
            }
            grace = settings.hitGrace;
            RefreshInvulnerability();
            Message = $"피해 -{amount:0.#}칸 · {cause}";
            if (Health <= 0) FailRun();
            return true;
        }

        void FailRun()
        {
            failed = true;
            Running = false;
            AudioPlayback.SetEffectLoop(null);
            AudioPlayback.SetMusic(null);
            stageMusicLayerPlayback?.SetMusic(null);
            result.text = BuildRunResult(false);
            Message = "지침 소진";
            defeatMenu = GameOverMenu.Open(RetryRun, resourcePath: "UI/Minigame1GameOver");
            if (defeatMenu)
                defeatMenu.EnableChoices();
            else
                resultPanel.SetActive(true);
        }

        void RetryRun() => PrepareRun(false);

        void CloseDefeatMenu()
        {
            if (!defeatMenu) return;
            defeatMenu.Close();
            defeatMenu = null;
        }
        void ApplyEffect(FastingTopDownHazard.Kind k){if(screenHitFeedback)screenHitFeedback.Play(k);if(hitFeedback){bool stalagmite=StageIndex==1&&k==FastingTopDownHazard.Kind.Rock;hitFeedback.Play(k,stalagmite);if(stalagmite)root=Mathf.Max(root,hitFeedback.stalagmiteAirSeconds);}if(k==FastingTopDownHazard.Kind.Sand&&hitFeedback){grace=Mathf.Max(grace,hitFeedback.sandAirSeconds);root=Mathf.Max(root,.35f);}if(k==FastingTopDownHazard.Kind.Sand||k==FastingTopDownHazard.Kind.Bat)slow=1.2f;if(k==FastingTopDownHazard.Kind.Thorns)thornSlow=settings.thornSlowSeconds;if(k==FastingTopDownHazard.Kind.Quicksand)root=settings.quicksandStunSeconds;if(k==FastingTopDownHazard.Kind.Reaper)root=.4f;if(k==FastingTopDownHazard.Kind.Crack){root=hitFeedback?hitFeedback.crackFallSeconds:.9f;grace=Mathf.Max(grace,hitFeedback?hitFeedback.crackFallSeconds+hitFeedback.crackBlinkSeconds:1.7f);}if(k==FastingTopDownHazard.Kind.Bat){slow=settings.batSlowSeconds;vision=settings.batVisionSeconds;batDragStartY=player.position.y;batDragRemaining=Mathf.Max(.1f,settings.batDragSeconds);root=Mathf.Max(root,batDragRemaining);}if(k==FastingTopDownHazard.Kind.Fire||k==FastingTopDownHazard.Kind.Pillar)prayerLock=settings.burnPrayerBlockSeconds;if(k==FastingTopDownHazard.Kind.Pillar){root=hitFeedback?hitFeedback.pillarAirSeconds:1.5f;grace=Mathf.Max(grace,hitFeedback?hitFeedback.pillarProtectionSeconds:3);}if(k==FastingTopDownHazard.Kind.Tomb)prayerLock=settings.tombPrayerBlockSeconds;if(k==FastingTopDownHazard.Kind.Reaper)vision=settings.visionSeconds;if(k==FastingTopDownHazard.Kind.Poison){reverse=settings.poisonReverseSeconds;Message="오염된 물 · 방향 반전 / E 수통으로 정화";}grace=Mathf.Max(grace,root+.45f);}
        public void UseWater(){if(!HasWater||!Running||failed||swap>0)return;AudioPlayback.PlayEffect(waterDrink, waterDrinkVolume);HasWater=false;thornSlow=0;slow=root=prayerLock=vision=reverse=0;waterBoost=waterBoostSeconds;Health=Mathf.Min(settings.maximumHealth,Health+waterHeal);grace=Mathf.Max(grace,waterUseProtectionSeconds);Message=$"수통 사용 · 정화 / 지침 +{waterHeal:0.#} / 이동 가속 {waterBoostSeconds:0.#}초";}
        public void Collect(FastingTopDownEntity e){AudioPlayback.PlayEffect(getItem,getItemVolume);float beforeItemPrayer=Prayer;CurrentBalance.pickups[(int)e.kind]++;switch(e.kind){case FastingTopDownEntity.Kind.Shield:CollectShield(e);break;case FastingTopDownEntity.Kind.Flame:CollectSpiritFlame();break;default:float amount=PrayerTarget*(e.kind==FastingTopDownEntity.Kind.Book?(CurrentStageConfiguration?Mathf.Clamp01(CurrentStageConfiguration.bibleCharge):1f):settings.ScriptureFraction(StageIndex,e.kind==FastingTopDownEntity.Kind.Page));Prayer=Mathf.Min(PrayerTarget,Prayer+amount);Message=$"말씀 수집 · 기도 +{amount}";break;}CurrentBalance.itemPrayer+=Prayer-beforeItemPrayer;e.consumed=true;e.gameObject.SetActive(false);ArmGateIfReady();}
        void ResetCaveOpening()
        {
            caveOpeningBat = null;
            caveOpeningSeconds = 0;
            caveOpeningSpawned = StageIndex != 1;
        }

        bool TickCaveOpening(float dt)
        {
            if (!caveOpeningSpawned)
            {
                caveOpeningSpawned = true;
                if (spawnSettings && spawnSettings.Frequency(StageIndex) <= 0) return false;

                // Let the player see a single bat approaching in an adjacent lane.
                int lane = Mathf.Clamp(Mathf.RoundToInt(SpawnLaneCenter) + 1, 0, SpawnLaneCount - 1);
                int previousCount = hazards.Count;
                SpawnAbove(FastingTopDownHazard.Kind.Bat, lane, 1, caveFormation: false);
                if (hazards.Count == previousCount) return false;
                caveOpeningBat = hazards[previousCount];
                caveOpeningSeconds = 3.5f;
                return true;
            }

            if (caveOpeningSeconds <= 0) return false;
            caveOpeningSeconds = Mathf.Max(0, caveOpeningSeconds - dt);
            if (caveOpeningSeconds > 0 && caveOpeningBat && !caveOpeningBat.spent &&
                caveOpeningBat.transform.position.y > player.position.y - caveOpeningBat.size.y * .5f)
                return true;

            caveOpeningSeconds = 0;
            caveOpeningBat = null;
            vision = Mathf.Max(vision, settings.visionSeconds);
            return true;
        }

        public void SpawnWave()
        {
            waveNumber++;if(obstaclePatterns&&obstaclePatterns.Spawn(this))return;if(!TryChooseObstacle(out var kind))return;
            if(kind==FastingTopDownHazard.Kind.Sand){int origin=UnityEngine.Random.Range(0,3);if(origin>0){SpawnSideSand(origin==1);return;}}
            if(StageIndex==0){int lanes=kind==FastingTopDownHazard.Kind.Sand?UnityEngine.Random.Range(1,3):1;int first=UnityEngine.Random.value<.6f?Mathf.Clamp(Mathf.RoundToInt(player.position.x/settings.laneSpacing+SpawnLaneCenter),0,SpawnLaneCount-lanes):UnityEngine.Random.Range(0,SpawnLaneCount+1-lanes);SpawnAbove(kind,first,lanes);return;}
            if(StageIndex==3&&trialArt){SpawnAbove(kind,UnityEngine.Random.Range(0,SpawnLaneCount),1);return;}
            int safe=Mathf.Clamp(Mathf.RoundToInt(player.position.x/settings.laneSpacing+SpawnLaneCenter)+UnityEngine.Random.Range(-1,2),0,SpawnLaneCount-1);
            int count=StageIndex==3&&kind==FastingTopDownHazard.Kind.Reaper?4:2;
            for(int i=0;i<count;i++)SpawnAbove(kind,(safe+1+i)%SpawnLaneCount,1);
        }
        public void SpawnRandomObstacle()
        {
            if(!TryChooseObstacle(out var kind))return;
            if(kind==FastingTopDownHazard.Kind.Sand&&UnityEngine.Random.value<.4f){SpawnSideSand(UnityEngine.Random.value<.5f);return;}
            int lanes=kind==FastingTopDownHazard.Kind.Sand?UnityEngine.Random.Range(1,3):1;
            // No player tracking or pattern sequence: choose the type, column and spacing independently.
            SpawnAbove(kind,UnityEngine.Random.Range(0,SpawnLaneCount+1-lanes),lanes,UnityEngine.Random.Range(0,1.8f));
        }
        void SpawnAbove(FastingTopDownHazard.Kind kind,int firstLane,int lanes,float heightOffset=0,bool keepLane=false,bool caveFormation=true,int formationId=0,int formationCount=1)
        {
            if (StageIndex == 2 && AuthoredMazeActive()) return;
            if(StageIndex==3&&trialArt&&caveFormation&&(kind==FastingTopDownHazard.Kind.Thorns||kind==FastingTopDownHazard.Kind.Pillar||kind==FastingTopDownHazard.Kind.Reaper)){SpawnTrialFormation(kind,firstLane,heightOffset);return;}
            if(StageIndex==2&&ruinsArt&&caveFormation&&(kind==FastingTopDownHazard.Kind.Tomb||kind==FastingTopDownHazard.Kind.Wall)){SpawnRuinsFormation(kind,firstLane,heightOffset);return;}
            if(StageIndex==1&&caveArt&&caveFormation&&(kind==FastingTopDownHazard.Kind.Bat||kind==FastingTopDownHazard.Kind.Rock||kind==FastingTopDownHazard.Kind.Collapse)){SpawnCaveFormation(kind,firstLane,heightOffset);return;}
            var prefab=StageIndex==0&&desertArt?desertArt.PrefabFor(kind,hazardPrefab):hazardPrefab;
            if(StageIndex==1&&caveArt)prefab=caveArt.PrefabFor(kind,prefab);
            if(StageIndex==2&&ruinsArt)prefab=ruinsArt.PrefabFor(kind,prefab);
            if(StageIndex==3&&trialArt)prefab=trialArt.PrefabFor(kind,prefab);
            var configuredPrefab=ConfiguredObstacle(kind,null);
            var h=Instantiate(configuredPrefab?configuredPrefab:prefab,hazardRoot);h.kind=kind;h.formationId=formationId;h.formationCount=formationCount;h.name=$"Stage{StageIndex+1}_{kind}_Lanes{lanes}";
            h.warning=0;h.lifetime=30;
            h.transform.position=new Vector3(SpawnLaneX(firstLane+(lanes-1)*.5f),cameraY+gameCamera.orthographicSize+2.5f);
            bool moving=kind==FastingTopDownHazard.Kind.Rock||kind==FastingTopDownHazard.Kind.Sand||kind==FastingTopDownHazard.Kind.Bat||kind==FastingTopDownHazard.Kind.Collapse||kind==FastingTopDownHazard.Kind.Reaper;
            float downwardSpeed=kind==FastingTopDownHazard.Kind.Sand?settings.topSandSpeed:3.1f+StageIndex*.45f;
            if (kind == FastingTopDownHazard.Kind.Bat) downwardSpeed *= settings.batSpeedMultiplier;
            h.velocity=moving&&!h.scrollOnly?Vector2.down*(downwardSpeed*settings.hazardSpeedMultiplier):Vector2.zero;
            if(!configuredPrefab)h.body.color=StageIndex==3?new Color(1,.4f,.13f):StageIndex==1?new Color(.55f,.48f,.75f):new Color(.84f,.66f,.34f);
            if(!configuredPrefab&&StageIndex==0&&desertArt)desertArt.Apply(h);
            if(!configuredPrefab&&StageIndex==1&&caveArt)caveArt.Apply(h);
            if(!configuredPrefab&&StageIndex==2&&ruinsArt)h.body.color=Color.white;
            if(!configuredPrefab&&StageIndex==3&&trialArt)h.body.color=Color.white;
            if(StageIndex==2&&ruinsArt)h.collisionHeight*=ruinsArt.obstacleScale;
            h.ConfigureLanes(lanes,StageIndex==2&&ruinsArt?settings.laneSpacing*ruinsArt.obstacleScale:StageIndex==3&&(kind==FastingTopDownHazard.Kind.Thorns||kind==FastingTopDownHazard.Kind.Pillar)?settings.laneSpacing/.75f:settings.laneSpacing);h.transform.position=new Vector3(h.transform.position.x,cameraY+gameCamera.orthographicSize+Mathf.Max(2.5f,h.body.bounds.extents.y+1)+Mathf.Max(0,heightOffset),0);if(!AcceptHazard(h,keepLane)){Destroy(h.gameObject);return;}RegisterHazard(h);
        }
        FastingTopDownHazard ConfiguredObstacle(FastingTopDownHazard.Kind kind, FastingTopDownHazard fallback, bool vertical = false)
        {
            return CurrentStageConfiguration ? CurrentStageConfiguration.PrefabFor(kind, fallback, vertical) : fallback;
        }

        void SpawnSideSand(bool fromLeft)
        {
            var prefab=desertArt?desertArt.PrefabFor(FastingTopDownHazard.Kind.Sand,hazardPrefab):hazardPrefab;
            var configuredPrefab=ConfiguredObstacle(FastingTopDownHazard.Kind.Sand,null);
            var h=Instantiate(configuredPrefab?configuredPrefab:prefab,hazardRoot);h.kind=FastingTopDownHazard.Kind.Sand;
            h.name=fromLeft?"Sand_LeftToRight":"Sand_RightToLeft";h.warning=0;h.lifetime=30;
            if(!configuredPrefab&&desertArt)desertArt.Apply(h);
            h.ConfigureLanes(1,settings.laneSpacing);
            var road=SpawnRoadRange;
            float x=fromLeft?road.x:road.y;
            float y=cameraY+UnityEngine.Random.Range(-gameCamera.orthographicSize*.65f,gameCamera.orthographicSize*.55f);
            h.transform.position=new Vector3(x,y,0);
            // Match camera scrolling vertically so the visible trajectory is horizontal.
            float screenSpeed = CurrentSpeed + (h.scrollOnly ? 0 : settings.topSandSpeed * settings.hazardSpeedMultiplier);
            h.velocity=new Vector2(fromLeft?screenSpeed:-screenSpeed,CurrentSpeed);h.body.flipX=!fromLeft;
            if(!AcceptHazard(h)){Destroy(h.gameObject);return;}RegisterHazard(h);
        }
        bool SideHazardExited(FastingTopDownHazard h)
        {
            if(h.kind!=FastingTopDownHazard.Kind.Sand||Mathf.Abs(h.velocity.x)<.01f)return false;
            float edge=gameCamera.orthographicSize*gameCamera.aspect+Mathf.Max(2,h.body.bounds.extents.x+1);
            float x=h.transform.position.x-gameCamera.transform.position.x;
            return h.velocity.x>0?x>edge:x< -edge;
        }
        public void RefreshHealthHearts()
        {
            for(int i=0;i<hearts.Length;i++)
            {
                var heart=hearts[i];if(!heart)continue;
                if(fullHeart&&emptyHeart){heart.sprite=Health>=i+1?fullHeart:Health>i?(halfHeart?halfHeart:fullHeart):emptyHeart;heart.type=UnityEngine.UI.Image.Type.Simple;heart.preserveAspect=true;heart.fillAmount=1;heart.color=Color.white;}
                else heart.fillAmount=Mathf.Clamp01(Health-i);
            }
        }
        FastingTopDownHazard.Kind ChooseKind()
        {
            FastingTopDownHazard.Kind[][] kinds={
                new[]{FastingTopDownHazard.Kind.Rock,FastingTopDownHazard.Kind.Sand,FastingTopDownHazard.Kind.Cactus,FastingTopDownHazard.Kind.Quicksand},
                new[]{FastingTopDownHazard.Kind.Rock,FastingTopDownHazard.Kind.Bat,FastingTopDownHazard.Kind.Collapse,FastingTopDownHazard.Kind.Crack},
                new[]{FastingTopDownHazard.Kind.Rock,FastingTopDownHazard.Kind.Tomb,FastingTopDownHazard.Kind.Wall,FastingTopDownHazard.Kind.Poison},
                new[]{FastingTopDownHazard.Kind.Fire,FastingTopDownHazard.Kind.Thorns,FastingTopDownHazard.Kind.Pillar,FastingTopDownHazard.Kind.Reaper}};

            var list=kinds[Mathf.Clamp(StageIndex,0,kinds.Length-1)];return list[UnityEngine.Random.Range(0,list.Length)];
        }
        void BeginBatCarry(FastingTopDownHazard bat)
        {
            ReleaseCarryingBat();
            carryingBat = bat;
            carryingBat.velocity = Vector2.zero;
            carryingBat.body.sortingOrder = playerBody.sortingOrder + 1;
            UpdateCarryingBat(0);
        }

        void UpdateCarryingBat(float dt)
        {
            if (!carryingBat) return;
            Bounds batBounds = carryingBat.body.bounds;
            Bounds playerBounds = playerBody.bounds;
            carryingBat.transform.position += new Vector3(
                playerBounds.center.x - batBounds.center.x,
                playerBounds.max.y - .18f - batBounds.min.y);
            carryingBat.Advance(dt, Vector2.zero, Vector2.zero, out _);
            if (batDragRemaining <= 0) ReleaseCarryingBat();
        }

        void ReleaseCarryingBat()
        {
            if (!carryingBat) return;
            carryingBat.gameObject.SetActive(false);
            Destroy(carryingBat.gameObject);
            carryingBat = null;
        }

        void PlayHazardAppearance(FastingTopDownHazard hazard)
        {
            if (hazard.stopAppearanceSoundOffscreen) return;
            if (hazard.kind == FastingTopDownHazard.Kind.Bat) AudioPlayback.PlayCue(hazard.appearanceSound, batAppearanceSoundSeconds, hazard.appearanceSoundVolume, replace:false);
            else PlayObstacleSound(hazard.appearanceSound, hazard.appearanceSoundVolume);
        }

        void PlayObstacleHit(string cause, FastingTopDownHazard hazard)
        {
            if (!hazard && Enum.TryParse(cause, out FastingTopDownHazard.Kind kind))
                hazard = ConfiguredObstacle(kind, null);
            if (!hazard) return;
            if (hazard.kind == FastingTopDownHazard.Kind.Bat)
                AudioPlayback.PlayCue(hazard.hitSound, batHitSoundSeconds, hazard.hitSoundVolume);
            else if (hazard.kind == FastingTopDownHazard.Kind.Sand)
                AudioPlayback.PlayCue(hazard.hitSound, sandHitSoundSeconds, hazard.hitSoundVolume);
            else PlayObstacleSound(hazard.hitSound, hazard.hitSoundVolume);
        }

        void UpdateStageMusic()
        {
            var stage = CurrentStageConfiguration;
            if (stage && stage.useStageAudio)
            {
                var background = useAlternateFinalMusic && stage.alternateBackgroundAudio
                    ? stage.alternateBackgroundAudio : stage.backgroundAudio;
                if (StageIndex == 3) useAlternateFinalMusic = !useAlternateFinalMusic;
                PlayStageMusic(background, stage.backgroundVolume, stage.musicLayer, stage.musicLayerVolume);
                return;
            }

            AudioClip clip = StageIndex switch
            {
                0 => desertMusic,
                1 => caveMusic,
                2 => ruinsMusic,
                _ => useAlternateFinalMusic && alternateFinalMusic ? alternateFinalMusic : finalMusic
            };
            if (StageIndex == 3) useAlternateFinalMusic = !useAlternateFinalMusic;

            var (layer, volume) = StageIndex switch
            {
                0 => (stage1Music, stage1MusicVolume),
                1 => (stage2Music, stage2MusicVolume),
                2 => (stage3Music, stage3MusicVolume),
                _ => (stage4Music, stage4MusicVolume)
            };
            PlayStageMusic(clip, stageMusicVolume, layer, volume);
        }

        void PlayStageMusic(AudioClip background, float backgroundVolume, AudioClip layer, float volume)
        {
            float combined = (background ? Mathf.Clamp01(backgroundVolume) : 0) + (layer ? Mathf.Clamp01(volume) : 0);
            float scale = combined > combinedMusicGainLimit ? combinedMusicGainLimit / combined : 1;
            backgroundBaseGain = background ? Mathf.Clamp01(backgroundVolume) * scale : 0;
            layerBaseGain = layer ? Mathf.Clamp01(volume) * scale : 0;
            AudioPlayback.SetMusic(background, backgroundBaseGain * backgroundDuck);
            if (layer || stageMusicLayerPlayback != null)
                (stageMusicLayerPlayback ??= new MinigameAudio(gameObject)).SetMusic(layer, layerBaseGain * layerDuck);
        }

        void ApplyStage(bool first){ApplyStageConfiguration();batDragRemaining=0;ResetCaveOpening();if(!first)UpdateStageMusic();if(caveVisionMask)caveVisionMask.Clear();thornSlow=0;prayerHeldFor=0;Praying=false;CacheMapStarts();gateArmed=false;gate.gameObject.SetActive(false);for(int n=0;n<entities.Length;n++)if(entities[n])entities[n].transform.position=entityStarts[n];for(int n=0;n<backgrounds.Length;n++)if(backgrounds[n])backgrounds[n].transform.position=backgroundStarts[n];ClearHazards();cameraY=2.5f;wave=1.5f;waveNumber=lastVisionWave=0;slow=root=prayerLock=vision=0;SetStageEyelids(0);gate.position=new Vector3(0,settings.stageLength);foreach(var e in entities){if(!e)continue;e.SetUsed(false);e.gameObject.SetActive(false);if(e.stage==StageIndex)PlaceEntity(e,true);}if(encounterDirector)encounterDirector.ResetEncounter();Color[] colors={Color.white,new Color(.4f,.45f,.62f),new Color(.65f,.59f,.55f),new Color(.75f,.37f,.28f)};ApplyStageBackgrounds(colors[StageIndex]);Message=first?"WASD 이동 · Space 기도 · E 수통":$"{settings.places[StageIndex]} · 지침 1칸 회복";Follow();}
        void CacheMapStarts()
        {
            if(entityStarts==null){entityStarts=new Vector3[entities.Length];for(int i=0;i<entities.Length;i++)if(entities[i])entityStarts[i]=entities[i].transform.position;}
            if(backgroundStarts==null){backgroundStarts=new Vector3[backgrounds.Length];for(int i=0;i<backgrounds.Length;i++)if(backgrounds[i])backgroundStarts[i]=backgrounds[i].transform.position;}
        }
        [Header("스테이지 전환")]
        [SerializeField, Min(.01f)] float closeEyesSeconds = .36f;
        [SerializeField, Min(0)] float eyesClosedSeconds = .12f;
        [SerializeField, Min(.01f)] float openEyesSeconds = .47f;
        [SerializeField, Min(0)] float stageClearHeal = 1f;

        float StageBlinkClosedAt => Mathf.Max(.01f, closeEyesSeconds);
        float StageBlinkOpenAt => StageBlinkClosedAt + Mathf.Max(0, eyesClosedSeconds);
        float StageBlinkSeconds => StageBlinkOpenAt + Mathf.Max(.01f, openEyesSeconds);
        RectTransform upperStageLid, lowerStageLid;

        void AdvanceStageBlink(float dt)
        {
            ConsumeFever(dt);
            float previous = StageBlinkSeconds - swap;
            swap = Mathf.Max(0, swap - dt);
            float elapsed = StageBlinkSeconds - swap;
            if (previous < StageBlinkClosedAt && elapsed >= StageBlinkClosedAt)
            {
                AdvanceTransitionWalk(StageBlinkClosedAt - previous);
                var cameraOffset = player.position.y - cameraY;
                var position = player.position;

                StageIndex++;
                Health = Mathf.Min(settings.maximumHealth, Health + stageClearHeal);
                Prayer = 0;
                ApplyStage(false);
                position.y = Mathf.Max(0, cameraY + cameraOffset);
                player.position = position;
                KeepInsideCamera();
                AdvanceTransitionWalk(elapsed - StageBlinkClosedAt);
            }
            else
            {
                AdvanceTransitionWalk(elapsed - previous);
            }

            float closed = elapsed <= StageBlinkClosedAt
                ? Mathf.InverseLerp(0, StageBlinkClosedAt, elapsed)
                : 1 - Mathf.InverseLerp(StageBlinkOpenAt, StageBlinkSeconds, elapsed);
            SetStageEyelids(Mathf.SmoothStep(0, 1, closed));
            Refresh();
        }

        void AdvanceTransitionWalk(float dt)
        {
            float distance = CurrentSpeed * dt;
            cameraY += distance;
            player.position += Vector3.up * distance;
            Follow();
            RecycleMap();
        }

        void SetStageEyelids(float closed)
        {
            if (!transition) return;
            transition.color = Color.clear;
            if (!upperStageLid)
            {
                if (closed <= 0) return;
                upperStageLid = CreateStageLid("Upper Eyelid");
                lowerStageLid = CreateStageLid("Lower Eyelid");
            }

            transition.transform.SetAsLastSibling();
            float half = closed * .5f;
            upperStageLid.anchorMin = new Vector2(0, 1 - half);
            lowerStageLid.anchorMax = new Vector2(1, half);
            upperStageLid.gameObject.SetActive(closed > 0);
            lowerStageLid.gameObject.SetActive(closed > 0);
        }

        RectTransform CreateStageLid(string lidName)
        {
            var lid = new GameObject(lidName, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            var image = lid.GetComponent<UnityEngine.UI.Image>();
            image.color = Color.black;
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.SetParent(transition.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        void ArmGateIfReady()
        {
            if(gateArmed||Prayer<PrayerTarget)return;
            gateArmed=true;gate.position=new Vector3(0,player.position.y+Mathf.Max(2,settings.finishLineDistance),0);Message="기도 목표 완료 · 앞으로 이동하세요";
            AudioPlayback.PlayEffect(successStage);
        }
        void RecycleMap()
        {
            if(backgrounds.Length>0){float height=backgrounds[0].bounds.size.y;foreach(var bg in backgrounds){if(!bg)continue;while(bg.bounds.max.y<gameCamera.transform.position.y-gameCamera.orthographicSize)bg.transform.position+=Vector3.up*(height*backgrounds.Length);}}
            foreach(var e in entities){if(!e||e.stage!=StageIndex||e.kind==FastingTopDownEntity.Kind.Cover)continue;if(e.transform.position.y<player.position.y-7)PlaceEntity(e,false);}
        }
        void KeepInsideCamera()
        {
            if(playArea){player.position=playArea.Clamp(player.position);return;}
            float minY=Mathf.Max(0,cameraY-3.8f),maxY=cameraY+4.5f;Vector2 p=player.position;float y=Mathf.Clamp(p.y,minY,maxY);
            if(Mathf.Abs(y-p.y)<.0001f)return;
            var desired=new Vector2(p.x,y);
            if(CanMove(desired)){player.position=desired;return;}
            for(float offset=.25f;offset<=2;offset+=.25f)foreach(int side in new[]{-1,1}){var alternate=new Vector2(Mathf.Clamp(p.x+side*offset,-6.7f,6.7f),y);if(CanMove(alternate)){player.position=alternate;return;}}
        }
        void Follow()
        {
            gameCamera.transform.position = new Vector3(0, cameraY, -10);
            gameCamera.ResetWorldToCameraMatrix();
            if (Running && pillarShakeRemaining > 0f)
            {
                float strength = pillarShakeRemaining / .13f;
                float offset = Mathf.Sin(strength * Mathf.PI * 4f) * .055f * strength;
                gameCamera.worldToCameraMatrix = gameCamera.worldToCameraMatrix * Matrix4x4.Translate(Vector3.right * offset);
            }
            foreach (var lane in laneGuides)
                if (lane) lane.transform.position = new Vector3(lane.transform.position.x, cameraY, lane.transform.position.z);
        }
        public void Refresh(){if(!heading)return;int day=CurrentDay;heading.text=$"{settings.places[StageIndex]}\nDay {day}/40";prayerFill.fillAmount=Mathf.Clamp01(Prayer/PrayerTarget);status.text="";items.text="";help.text="";RefreshHealthHearts();feet.color=new Color(1,1,1,.75f);float opacity=StageIndex>0&&vision>0&&!caveVisionMask?settings.visionOpacity:0;foreach(var p in visionPanels)p.color=new Color(.03f,.025f,.06f,opacity);float halfHeight=gameCamera.orthographicSize,halfWidth=halfHeight*gameCamera.aspect;Vector3 screen=gameCamera.orthographic?new Vector3(.5f+(player.position.x-gameCamera.transform.position.x)/(2*halfWidth),.5f+(player.position.y-gameCamera.transform.position.y)/(2*halfHeight)):gameCamera.WorldToViewportPoint(player.position);float cx=Mathf.Clamp01(screen.x),cy=Mathf.Clamp01(screen.y),halfX=.11f,halfY=.22f;if(caveVisionMask){var at=playerBody.bounds.center;caveVisionMask.Set(StageIndex>0&&vision>0?1:0,new Vector2(.5f+(at.x-gameCamera.transform.position.x)/(2*halfWidth),.5f+(at.y-gameCamera.transform.position.y)/(2*halfHeight)),gameCamera);}SetPanel(0,new Vector2(0,0),new Vector2(Mathf.Max(0,cx-halfX),1));SetPanel(1,new Vector2(Mathf.Min(1,cx+halfX),0),Vector2.one);SetPanel(2,new Vector2(cx-halfX,0),new Vector2(cx+halfX,Mathf.Max(0,cy-halfY)));SetPanel(3,new Vector2(cx-halfX,Mathf.Min(1,cy+halfY)),new Vector2(cx+halfX,1));}
        MaterialPropertyBlock flashProperties;
        void RefreshInvulnerability(){if(!playerBody)return;if(flashProperties==null)flashProperties=new MaterialPropertyBlock();playerBody.color=new Color(1,1,1,hitFeedback?hitFeedback.ArtworkOpacity:1);playerBody.GetPropertyBlock(flashProperties);flashProperties.SetFloat("_Flash",grace>0&&Mathf.FloorToInt(Elapsed*12)%2==0?1:0);playerBody.SetPropertyBlock(flashProperties);}
        bool PickupPathClear(FastingTopDownHazard h){foreach(var e in entities)if(e&&e.stage==StageIndex&&e.gameObject.activeSelf&&!e.consumed&&e.kind!=FastingTopDownEntity.Kind.Cover&&PathOverlaps(h,e))return false;return true;}
        bool PickupPositionClear(FastingTopDownEntity e){foreach(var h in hazards)if(h&&!h.spent&&PathOverlaps(h,e))return false;return true;}
        bool PathOverlaps(FastingTopDownHazard h,FastingTopDownEntity e)
        {
            Bounds pickup = e.PickupBounds;
            Bounds obstacle = h.RoadVisualBounds;
            obstacle.Encapsulate(new Bounds(h.CollisionCenter,h.size*h.MaximumApproachScale));
            if (h.riseTriggerDistance > 0)
                obstacle.Encapsulate(new Vector3(obstacle.center.x,h.CollisionCenter.y+obstacle.extents.y,0));
            pickup.Expand(new Vector3(1.2f,1.2f,0));
            var sweep=h.GetComponent<FastingReaperSweep>();
            if (sweep && sweep.Choreographed && sweep.CurrentPhase != FastingReaperSweep.AttackPhase.Dashing)
            {
                var range=sweep.TrackingXRange;
                float left=range.x+obstacle.min.x-h.transform.position.x;
                float right=range.y+obstacle.max.x-h.transform.position.x;
                float bottom=gameCamera.transform.position.y-gameCamera.orthographicSize-3;
                float top=obstacle.max.y+CurrentSpeed*sweep.TrackingSeconds;
                return pickup.max.x>=left&&pickup.min.x<=right&&pickup.max.y>=bottom&&pickup.min.y<=top;
            }
            float duration=Mathf.Clamp((pickup.max.y-player.position.y+8)/Mathf.Max(.1f,CurrentSpeed),0,h.lifetime);
            Vector2 half=(Vector2)obstacle.extents+(Vector2)pickup.extents;
            Vector2 relative=pickup.center-obstacle.center,d=h.velocity*duration;
            float enter=0,leave=1;
            for(int axis=0;axis<2;axis++){if(Mathf.Abs(d[axis])<.0001f){if(Mathf.Abs(relative[axis])>half[axis])return false;}else{float lo=(relative[axis]-half[axis])/d[axis],hi=(relative[axis]+half[axis])/d[axis];if(lo>hi){float temp=lo;lo=hi;hi=temp;}enter=Mathf.Max(enter,lo);leave=Mathf.Min(leave,hi);if(enter>leave)return false;}}return true;
        }
        void SetPanel(int i,Vector2 min,Vector2 max){var r=visionPanels[i].rectTransform;r.anchorMin=min;r.anchorMax=max;r.offsetMin=r.offsetMax=Vector2.zero;}
    }
}
