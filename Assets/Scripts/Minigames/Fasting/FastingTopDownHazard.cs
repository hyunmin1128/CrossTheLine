using UnityEngine;
namespace CrossTheLine.Minigames
{
    public sealed class FastingTopDownHazard : MonoBehaviour
    {
        public enum Kind { Rock, Sand, Cactus, Quicksand, Bat, Collapse, Crack, Tomb, Wall, Poison, Fire, Thorns, Pillar, Reaper }
        public Kind kind;
        [Header("장애물 사운드")]
        [Tooltip("처음 화면에 들어올 때 한 번 재생합니다.")]
        public AudioClip appearanceSound;
        [SerializeField, Min(0)] float appearanceFadeInSeconds = MinigameFadeVoice.AtmosphereFadeIn;
        [SerializeField, Min(0)] float appearanceFadeOutSeconds = MinigameFadeVoice.AtmosphereFadeOut;
        [Range(0,1)] public float appearanceSoundVolume = .35f;
        [Tooltip("장애물이 게임 화면에서 벗어나면 등장음을 서서히 줄입니다.")]
        public bool stopAppearanceSoundOffscreen;
        [Range(0,1)] public float appearanceExitFadeFraction;
        Camera appearanceCamera;
        MinigameFadeVoice appearanceFade;
        float visibleSoundVolume;


        bool appearancePlayed;
        public AudioClip hitSound;
        [Range(0,1)] public float hitSoundVolume = .65f;
        public Vector2 size=new Vector2(1.7f,1),velocity;
        public float warning,lifetime=30;
        public bool spent;
        public SpriteRenderer body;
        [HideInInspector] public SpriteRenderer footprint,arrow;
        public int occupiedLanes=1;
        public float artworkWidth;
        public Vector2 artworkCenter;
        public Vector2 collisionOffset;
        public Vector2 CollisionCenter=>(Vector2)transform.position+collisionOffset;
        [HideInInspector] public float minimumVisibleReactionSeconds;
        float visibleSeconds;
        public bool ReadyToHit=>visibleSeconds>=minimumVisibleReactionSeconds;
        public void HideOutsideRoad(){body.enabled=false;if(secondBody)secondBody.enabled=false;}
        public bool TrackVisibility(Camera camera,float dt)
        {
            if (stopAppearanceSoundOffscreen && dt > 0) appearanceCamera = camera;
            bool firstVisibleFrame = false;
            if (dt > 0 && OverlapsView(camera))
            {
                firstVisibleFrame = visibleSeconds == 0;
                visibleSeconds += dt;
            }
            var color=body.color;color.a=1;body.color=color;if(secondBody)secondBody.color=color;
            return firstVisibleFrame;
        }
        bool OverlapsView(Camera camera)
        {
            float hh=camera.orthographicSize,hw=hh*camera.aspect;var p=camera.transform.position;var b=body.bounds;
            if (kind == Kind.Pillar)
                return Mathf.Abs(CollisionCenter.x - p.x) <= hw + size.x * .5f &&
                    Mathf.Abs(CollisionCenter.y - p.y) <= hh;
            return b.max.x >= p.x-hw && b.min.x <= p.x+hw && b.max.y >= p.y-hh && b.min.y <= p.y+hh;
        }

        void LateUpdate()
        {
            if (!appearanceCamera) return;
            float gain = AppearanceGain(body);
            if (appearanceExitFadeFraction > 0 && secondBody)
                gain = Mathf.Max(gain, AppearanceGain(secondBody));
            if (gain <= 0)
            {
                FadeAppearanceSound();
                return;
            }
            if (appearanceFade)
            {
                // Fast sandstorms can cross the distance-based fade in a few frames.
                // Their volume follows the timed envelope instead.
                if (kind != Kind.Sand)
                    appearanceFade.Gain = Mathf.MoveTowards(appearanceFade.Gain, visibleSoundVolume * gain,
                        visibleSoundVolume * Time.unscaledDeltaTime / Mathf.Max(.01f, appearanceFadeOutSeconds));
                return;
            }
            if (appearancePlayed || !appearanceSound) return;

            PlayVisibleSound(appearanceCamera, appearanceSound, appearanceSoundVolume);
        }

        internal void PlayVisibleSound(Camera camera, AudioClip clip, float volume)
        {
            if (!clip || !camera) return;
            appearancePlayed = true;
            appearanceCamera = camera;
            FadeAppearanceSound();
            var audioObject = new GameObject(kind + " Appearance Audio");
            audioObject.transform.SetParent(camera.transform, false);
            var source = audioObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            appearanceFade = audioObject.AddComponent<MinigameFadeVoice>();
            appearanceFade.Bind(source);
            appearanceFade.DestroyAfterPlayback = true;
            visibleSoundVolume = volume;
            appearanceFade.Play(clip, kind == Kind.Sand ? volume : volume * AppearanceGain(body),
                fadeIn: appearanceFadeInSeconds,
                fadeOut: appearanceFadeOutSeconds);
        }

        void OnDisable() => FadeAppearanceSound();

        void FadeAppearanceSound()
        {
            if (appearanceFade) appearanceFade.FadeOut(appearanceFadeOutSeconds);
            appearanceFade = null;
        }

        float AppearanceGain(SpriteRenderer renderer)
        {
            if (!renderer.enabled) return 0;
            var bounds = renderer.bounds;
            var center = appearanceCamera.transform.position;
            float halfHeight = appearanceCamera.orthographicSize;
            float halfWidth = halfHeight * appearanceCamera.aspect;
            float left = bounds.max.x - (center.x - halfWidth);
            float right = center.x + halfWidth - bounds.min.x;
            float bottom = bounds.max.y - (center.y - halfHeight);
            float top = center.y + halfHeight - bounds.min.y;
            if (left <= 0 || right <= 0 || bottom <= 0 || top <= 0) return 0;
            if (appearanceExitFadeFraction <= 0) return 1;

            bool sideways = Mathf.Abs(velocity.x) > .01f;
            float remaining = sideways ? (velocity.x > 0 ? right : left) : bottom;
            float fadeDistance = (sideways ? bounds.size.x : bounds.size.y) * appearanceExitFadeFraction;
            return Mathf.SmoothStep(0, 1, remaining / Mathf.Max(.001f, fadeDistance));
        }
        public Bounds RoadVisualBounds
        {
            get
            {
                var bounds=body.sprite?body.sprite.bounds:new Bounds(Vector3.zero,Vector3.one);
                if(animationFrames!=null)foreach(var sprite in animationFrames)if(sprite)bounds.Encapsulate(sprite.bounds);
                if(reaperSweep&&reaperSweep.slashFrames!=null)foreach(var sprite in reaperSweep.slashFrames)if(sprite)bounds.Encapsulate(sprite.bounds);
                if(kind==Kind.Rock&&rotateRollingRock)
                {
                    float radius=new Vector2(Mathf.Abs(bounds.center.x)+bounds.extents.x,Mathf.Abs(bounds.center.y)+bounds.extents.y).magnitude;
                    bounds=new Bounds(Vector3.zero,new Vector3(radius*2,radius*2,0));
                }
                if (kind == Kind.Pillar)
                {
                    Vector3 scale = visualReady ? baseBodyScale : body.transform.localScale;
                    Vector3 dimensions = Vector3.Scale(bounds.size, scale);
                    return new Bounds(transform.position + Vector3.up * dimensions.y * .5f, dimensions);
                }
                var worldBounds=WorldBounds(body.transform,bounds);
                if(secondBody)worldBounds.Encapsulate(WorldBounds(secondBody.transform,bounds));
                return worldBounds;
            }
        }
        public Vector2 RoadVisualRange => new Vector2(RoadVisualBounds.min.x, RoadVisualBounds.max.x);
        static Bounds WorldBounds(Transform at,Bounds bounds)
        {
            Vector3 x=at.TransformVector(Vector3.right*bounds.extents.x);
            Vector3 y=at.TransformVector(Vector3.up*bounds.extents.y);
            return new Bounds(at.TransformPoint(bounds.center), new Vector3(
                Mathf.Abs(x.x)+Mathf.Abs(y.x), Mathf.Abs(x.y)+Mathf.Abs(y.y), 0)*2);
        }
        public float collisionHeight;
        public bool scrollOnly,rotateRollingRock=true;
        public bool expandsOnApproach;
        public bool fixedApproachScale;
        public bool authoredWallOrientation;
        [HideInInspector] public bool verticalWall;
        [HideInInspector] public int formationId,formationCount=1;
        public Sprite[] animationFrames;
        public float framesPerSecond=8;
        [Min(0)] public float riseTriggerDistance;
        [Min(0)] public float riseStartDepth;
        [Min(0)] public int firstHarmfulRiseFrame = 2;
        [Header("Flame pillar")]
        [SerializeField, Min(0f)] float pillarTriggerDistance = 3.6f;
        [SerializeField, Min(.05f)] float pillarWarningSeconds = .7f;
        [SerializeField, Min(.05f)] float pillarRiseSeconds = .15f;
        [SerializeField, Min(.05f)] float pillarBurnSeconds = 1.2f;
        [SerializeField, Min(.05f)] float pillarFadeSeconds = .4f;
        public bool PillarEruptedThisStep { get; private set; }
        public bool PillarFinished { get; private set; }
        bool pillarTriggered, pillarErupted;
        SpriteRenderer[] pillarEmbers;
        bool riseStarted;
        public bool RiseHitConsumed { get; private set; }
        public void ConsumeRiseHit() => RiseHitConsumed = true;
        float phase;Vector3 baseBodyScale,bodyLaneOffset,secondLaneOffset;bool visualReady;SpriteRenderer secondBody;
        FastingReaperSweep reaperSweep;
        void Awake(){reaperSweep=GetComponent<FastingReaperSweep>();}
        public float ApproachScale{get;private set;}=1;
        public float quicksandMaximumScale=2;
        [SerializeField, Min(.1f)] float laneSizeMultiplier = 1;
        public float MaximumApproachScale=>1;
        Vector2 baseSize;
        public bool Active=>warning<=0&&!spent;
        public void SetArtwork(Sprite sprite)
        {
            body.sprite=sprite;body.color=Color.white;body.transform.localScale=Vector3.one;
            body.transform.localPosition=-sprite.bounds.center;visualReady=false;
            animationFrames=null;
        }
        public void SetAnimation(Sprite[] frames,float speed){animationFrames=frames;framesPerSecond=Mathf.Max(1,speed);if(frames!=null&&frames.Length>0)body.sprite=frames[0];}
        public void ConfigureSweep(float laneWidth){ConfigureLanes(1,laneWidth);occupiedLanes=4;size=baseSize=new Vector2(laneWidth*4,1.6f);fixedApproachScale=true;}
        public void Enlarge(float factor,bool preserveSweepWidth=false)
        {
            body.transform.localScale*=factor;body.transform.localPosition*=factor;
            if(secondBody){secondBody.transform.localScale*=factor;secondBody.transform.localPosition*=factor;}
            bodyLaneOffset*=factor;secondLaneOffset*=factor;
            size=baseSize=Vector2.Scale(baseSize,new Vector2(preserveSweepWidth?1:factor,factor));visualReady=false;
        }
        Sprite mazeArtwork;
        float wallBreakRemaining;
        SpriteRenderer[] wallFragments;
        public bool WallBreaking => wallBreakRemaining > 0;
        public bool IsAuthoredMazeWall => mazeArtwork;

        public void ConfigureMazeArtwork(Texture2D texture, Rect pixels, float unitsPerPixel, float heightPerPixel)
        {
            mazeArtwork = Sprite.Create(texture, pixels, new Vector2(.5f,.5f), 1 / unitsPerPixel, 0, SpriteMeshType.FullRect);
            body.sprite = mazeArtwork;
            body.transform.localPosition = Vector3.zero;
            body.transform.localScale = baseBodyScale = new Vector3(1, heightPerPixel / unitsPerPixel, 1);
            body.transform.localRotation = Quaternion.identity;
            artworkCenter = bodyLaneOffset = Vector2.zero;
            var bounds = mazeArtwork.bounds;
            size = baseSize = Vector3.Scale(bounds.size, baseBodyScale);
            collisionOffset = Vector2.zero;
            kind = Kind.Wall;
            velocity = Vector2.zero;
            scrollOnly = visualReady = true;
            lifetime = 40;
        }

        public void BreakWall()
        {
            wallBreakRemaining = .24f;
            if (!mazeArtwork || mazeArtwork.rect.width < 3) return;
            wallFragments = new SpriteRenderer[3];
            Rect rect = mazeArtwork.rect;
            for (int i = 0; i < wallFragments.Length; i++)
            {
                var fragment = new GameObject("Wall Fragment").AddComponent<SpriteRenderer>();
                fragment.transform.SetParent(transform, false);
                float width = rect.width / wallFragments.Length;
                fragment.sprite = Sprite.Create(mazeArtwork.texture, new Rect(rect.x+i*width,rect.y,width,rect.height),
                    new Vector2(.5f,.5f),mazeArtwork.pixelsPerUnit,0,SpriteMeshType.FullRect);
                fragment.sharedMaterial = body.sharedMaterial;
                fragment.sortingLayerID = body.sortingLayerID;
                fragment.sortingOrder = body.sortingOrder;
                wallFragments[i] = fragment;
            }
        }

        void OnDestroy()
        {
            if (wallFragments != null) foreach (var fragment in wallFragments) if (fragment) Destroy(fragment.sprite);
            if (mazeArtwork) Destroy(mazeArtwork);
        }

        public void ConfigureWallSegment(bool vertical,float length,float thicknessMultiplier=1,float floorThickness=0)
        {
            verticalWall=vertical;
            // Slight overlap covers the transparent edge pixels in the authored wall sprite.
            length+=.16f;
            var bounds=body.sprite.bounds;bool tall=bounds.size.y>=bounds.size.x;
            body.transform.localRotation=Quaternion.Euler(0,0,authoredWallOrientation||vertical==tall?0:90);
            float scale=length/(authoredWallOrientation?(vertical?bounds.size.y:bounds.size.x):Mathf.Max(bounds.size.x,bounds.size.y));
            var wallScale=Vector3.one*scale;
            if(authoredWallOrientation){if(vertical)wallScale.x*=thicknessMultiplier;else wallScale.y*=thicknessMultiplier;}
            body.transform.localScale=baseBodyScale=wallScale;
            artworkCenter=bounds.center;bodyLaneOffset=Vector3.zero;
            body.transform.localPosition=-(body.transform.localRotation*Vector3.Scale(artworkCenter,wallScale));
            float thickness=(authoredWallOrientation?(vertical?bounds.size.x:bounds.size.y):Mathf.Min(bounds.size.x,bounds.size.y))*scale*(authoredWallOrientation?thicknessMultiplier:1);
            size=baseSize=vertical?new Vector2(thickness,length):new Vector2(length,thickness);
            collisionOffset=Vector2.zero;
            if(!vertical&&floorThickness>0){collisionOffset=Vector2.down*(thickness-floorThickness)*.5f;size=baseSize=new Vector2(length,floorThickness);}
            occupiedLanes=1;fixedApproachScale=true;visualReady=true;ApproachScale=1;
        }
        public void ConfigureLanes(int count,float laneWidth)
        {
            occupiedLanes=Mathf.Clamp(count,1,2);
            float desiredWidth=laneWidth*.75f;
            float visualWidth=artworkWidth>0?artworkWidth:body.sprite?body.sprite.bounds.size.x:1;
            float scale=desiredWidth/Mathf.Max(.01f,visualWidth);
            body.transform.localScale=Vector3.one*scale;
            bodyLaneOffset=occupiedLanes==2?new Vector3(-laneWidth*.45f,0):Vector3.zero;
            body.transform.localPosition=bodyLaneOffset-(Vector3)artworkCenter*scale;
            size=new Vector2((occupiedLanes-1)*laneWidth+desiredWidth,1.15f);
            if(kind==Kind.Sand)size.y=2.2f;
            if(collisionHeight>0)size.y=collisionHeight;
            baseSize=size;
            if(occupiedLanes==2){var o=new GameObject("SecondSandCloud");o.transform.SetParent(transform,false);secondLaneOffset=new Vector3(laneWidth*.45f,0);o.transform.localPosition=secondLaneOffset-(Vector3)artworkCenter*scale;o.transform.localScale=body.transform.localScale;secondBody=o.AddComponent<SpriteRenderer>();secondBody.sprite=body.sprite;secondBody.sharedMaterial=body.sharedMaterial;secondBody.color=body.color;secondBody.sortingOrder=body.sortingOrder;}
            if (!Mathf.Approximately(laneSizeMultiplier, 1)) Enlarge(laneSizeMultiplier);
            visualReady=false;
        }
        public void UpdateApproach(Vector2 player)
        {
            if(!body)return;if(!visualReady){baseBodyScale=body.transform.localScale;visualReady=true;}
            ApproachScale=1;size=baseSize;
            body.transform.localScale=baseBodyScale*ApproachScale;
            if(artworkCenter!=Vector2.zero)body.transform.localPosition=bodyLaneOffset-(kind==Kind.Wall?body.transform.localRotation:Quaternion.identity)*(Vector3.Scale(artworkCenter,baseBodyScale)*ApproachScale);
            if(secondBody)secondBody.transform.localScale=baseBodyScale*ApproachScale;
            if(secondBody&&artworkCenter!=Vector2.zero)secondBody.transform.localPosition=secondLaneOffset-(Vector3)artworkCenter*(baseBodyScale.x*ApproachScale);
            if (kind == Kind.Pillar) SetPillarHeight(1f);
        }

        void SetPillarHeight(float height)
        {
            if (!body.sprite) return;
            Vector3 scale = baseBodyScale;
            scale.y *= height;
            body.transform.localScale = scale;
            Bounds bounds = body.sprite.bounds;
            body.transform.localPosition = bodyLaneOffset - Vector3.Scale(
                new Vector3(artworkCenter.x, bounds.min.y, 0f), scale);
        }

        bool AdvancePillar(float dt, Vector2 player)
        {
            PillarEruptedThisStep = false;
            body.enabled = true;
            if (!pillarTriggered && visibleSeconds > 0f && CollisionCenter.y - player.y <= pillarTriggerDistance)
                pillarTriggered = true;
            if (pillarTriggered) phase += dt;

            float riseStart = pillarWarningSeconds;
            float burnStart = riseStart + pillarRiseSeconds;
            float fadeStart = burnStart + pillarBurnSeconds;
            float end = fadeStart + pillarFadeSeconds;
            if (!pillarTriggered || phase < riseStart)
            {
                float pulse = pillarTriggered ? Mathf.PingPong(phase * 8f, 1f) : 0f;
                body.color = new Color(1f, .26f + .38f * pulse, .08f, .7f + .3f * pulse);
                SetPillarHeight(.07f + .06f * pulse);
                return false;
            }

            if (!pillarErupted)
            {
                pillarErupted = true;
                PillarEruptedThisStep = true;
            }
            if (animationFrames != null && animationFrames.Length > 0)
            {
                int frame = Mathf.FloorToInt(Mathf.Max(0f, phase - riseStart) * framesPerSecond) % animationFrames.Length;
                body.sprite = animationFrames[frame];
            }
            body.color = Color.white;
            if (phase < burnStart)
            {
                float rise = Mathf.InverseLerp(riseStart, burnStart, phase);
                SetPillarHeight(Mathf.Lerp(.07f, 1f, 1f - (1f - rise) * (1f - rise)));
                return false;
            }
            if (phase < fadeStart)
            {
                SetPillarHeight(1f);
                return !RiseHitConsumed;
            }

            float fade = Mathf.InverseLerp(fadeStart, end, phase);
            SetPillarHeight(Mathf.Lerp(1f, .08f, fade));
            body.color = new Color(1f, .64f, .25f, 1f - fade);
            UpdatePillarEmbers(fade);
            if (phase >= end)
            {
                PillarFinished = true;
                spent = true;
                gameObject.SetActive(false);
            }
            return false;
        }

        void UpdatePillarEmbers(float progress)
        {
            if (pillarEmbers == null)
            {
                pillarEmbers = new SpriteRenderer[4];
                for (int i = 0; i < pillarEmbers.Length; i++)
                {
                    var ember = new GameObject("Flame Ember").AddComponent<SpriteRenderer>();
                    ember.transform.SetParent(transform, false);
                    ember.sprite = body.sprite;
                    ember.sharedMaterial = body.sharedMaterial;
                    ember.sortingLayerID = body.sortingLayerID;
                    ember.sortingOrder = body.sortingOrder + 1;
                    ember.transform.localScale = Vector3.one * (.085f / Mathf.Max(ember.sprite.bounds.size.y, .01f));
                    pillarEmbers[i] = ember;
                }
            }
            for (int i = 0; i < pillarEmbers.Length; i++)
            {
                float side = (i - 1.5f) / 1.5f;
                var ember = pillarEmbers[i];
                ember.transform.localPosition = new Vector3(side * (.16f + progress * .5f), .25f + progress * (.55f + .12f * i));
                ember.color = new Color(.75f, .32f, .09f, 1f - progress);
            }
        }

        public bool Advance(float dt,Vector2 from,Vector2 to,out float time)
        {
            time=0;if(spent)return false;
            if (WallBreaking)
            {
                wallBreakRemaining = Mathf.Max(0, wallBreakRemaining - dt);
                float remaining = wallBreakRemaining / .24f;
                body.transform.localScale = baseBodyScale * Mathf.Lerp(.65f, 1, remaining);
                var color = body.color;
                color.a = remaining;
                body.color = color;
                if (wallFragments != null)
                {
                    body.enabled = false;
                    float t = 1 - remaining;
                    for (int i = 0; i < wallFragments.Length; i++)
                    {
                        var part = wallFragments[i];
                        float side = i - 1;
                        part.transform.localPosition = new Vector3(side*(part.sprite.bounds.size.x+t*.45f), -.32f*t*t);
                        part.transform.localRotation = Quaternion.Euler(0,0,side*t*26);
                        part.color = color;
                    }
                }
                if (wallBreakRemaining <= 0) { spent = true; gameObject.SetActive(false); }
                return false;
            }
            if(reaperSweep&&reaperSweep.Choreographed)
            {
                float fullStep=dt;
                if(!reaperSweep.PrepareStep(dt,out dt))return false;
                from=Vector2.Lerp(from,to,fullStep>0?Mathf.Clamp01(1-dt/fullStep):0);
            }
            else if(warning>0){float before=warning;warning-=dt;body.enabled=true;if(secondBody)secondBody.enabled=true;if(warning>0)return false;from=Vector2.Lerp(from,to,Mathf.Clamp01(before/dt));dt=Mathf.Max(0,dt-before);}
            bool pillar = kind == Kind.Pillar;
            if (pillar)
            {
                lifetime -= dt;
                if (!AdvancePillar(dt, to) || lifetime <= 0f)
                {
                    if (lifetime <= 0f) { spent = true; gameObject.SetActive(false); }
                    return false;
                }
            }
            else
            {
                if (riseTriggerDistance > 0 && !riseStarted)
                    riseStarted = CollisionCenter.y - to.y <= riseTriggerDistance;
                if (riseTriggerDistance <= 0 || riseStarted) phase += dt;
                lifetime -= dt;
                if(reaperSweep)reaperSweep.AdvanceVisual(phase);
                if(animationFrames!=null&&animationFrames.Length>0){int frame=Mathf.FloorToInt(phase*framesPerSecond);if(riseTriggerDistance>0)frame=Mathf.Min(frame,animationFrames.Length-1);else frame%=animationFrames.Length;body.sprite=animationFrames[frame];if(secondBody){secondBody.sprite=body.sprite;secondBody.flipX=body.flipX;}}
                if (riseTriggerDistance > 0 && animationFrames != null && animationFrames.Length > 1)
                {
                    float progress = Mathf.Clamp01(phase * framesPerSecond / (animationFrames.Length - 1));
                    Vector3 rest = bodyLaneOffset - Vector3.Scale(artworkCenter, body.transform.localScale);
                    body.transform.localPosition = rest + Vector3.down * (riseStartDepth * (1-progress));
                }
                if(lifetime<=0){spent=true;gameObject.SetActive(false);return false;}
                bool damageWindowClosed=kind==Kind.Crack&&phase%2>1.1f;
                body.enabled=true;if(secondBody)secondBody.enabled=true;if(damageWindowClosed)return false;
                if (riseTriggerDistance > 0 && (RiseHitConsumed || !riseStarted || phase * framesPerSecond < firstHarmfulRiseFrame)) return false;
            }
            if(kind==Kind.Rock&&rotateRollingRock)body.transform.localRotation=Quaternion.Euler(0,0,(Mathf.FloorToInt(phase*10)%4)*90);
            // Speed surges stay on the authored path, preserving the reserved escape lane.
            float surge=!scrollOnly&&(kind==Kind.Rock||kind==Kind.Sand)?1+.18f*Mathf.Sin(phase*5+transform.position.x*.2f):1;
            Vector2 travel=velocity*surge;if(kind==Kind.Sand&&Mathf.Abs(velocity.x)>.01f)travel.y=velocity.y;
            Vector2 start=CollisionCenter;transform.position+=(Vector3)(travel*dt);
            Vector2 a=from-start,b=to-CollisionCenter,d=b-a,extent=size*.5f+new Vector2(.28f,.2f);
            if(kind==Kind.Sand)
            {
                // Swept ellipse: the moving cloud's opaque core, not the transparent corners.
                Vector2 na=a/extent,nd=d/extent;
                float closest=nd.sqrMagnitude>.000001f?Mathf.Clamp01(-Vector2.Dot(na,nd)/nd.sqrMagnitude):0;
                time=closest;return (na+nd*closest).sqrMagnitude<=1;
            }
            float enter=0,leave=1;
            for(int axis=0;axis<2;axis++){if(Mathf.Abs(d[axis])<.00001f){if(Mathf.Abs(a[axis])>extent[axis])return false;}else{float l=(-extent[axis]-a[axis])/d[axis],h=(extent[axis]-a[axis])/d[axis];if(l>h){float tmp=l;l=h;h=tmp;}enter=Mathf.Max(enter,l);leave=Mathf.Min(leave,h);if(enter>leave)return false;}}
            time=enter;return true;
        }
    }
}
