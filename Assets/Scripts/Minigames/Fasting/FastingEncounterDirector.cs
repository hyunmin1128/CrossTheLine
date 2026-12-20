using UnityEngine;

namespace CrossTheLine.Minigames
{
    public sealed class FastingEncounterDirector : MonoBehaviour
    {
        public FastingTopDownGame game;
        public enum Phase { Attack, Clearing, PrayerWindow }
        public Phase CurrentPhase{get;private set;}
        public int OpenLane{get;private set;}
        public void ReserveSweepEscape(int lane){OpenLane=Mathf.Clamp(lane,0,game.SpawnLaneCount-1);}
        float remaining,nextWave,reaperRetryWait;
        [Min(1)] public float patternIntervalMultiplier=1.8f;
        public Vector2 randomIntervals=new Vector2(.85f,1.65f);
        [Range(.3f,1)] public float desertSpawnIntervalMultiplier=.75f;
        public bool matchDesertSpawnRate=true;
        [Tooltip("Keep random and patterned obstacles spawning throughout gameplay, with a safe lane reserved.")]
        public bool continuousObstacles=true;
        float StageIntervalMultiplier=>game&&game.CurrentStageConfiguration?Mathf.Max(.01f,game.CurrentStageConfiguration.spawnIntervalScale):game&&(game.StageIndex==0||matchDesertSpawnRate)?desertSpawnIntervalMultiplier:1;
        float nextRandom;
        public float Frequency=>game&&game.spawnSettings?game.spawnSettings.Frequency(game.StageIndex):1;
        float ScaleInterval(float seconds)=>seconds/Mathf.Max(.01f,Frequency);
        public int SpawnAttempts{get;private set;}
        public int RandomSpawnAttempts{get;private set;}
        public int PatternSpawnAttempts{get;private set;}
        float RandomInterval()=>ScaleInterval(Random.Range(Mathf.Max(.35f,Mathf.Min(randomIntervals.x,randomIntervals.y)),Mathf.Max(.35f,Mathf.Max(randomIntervals.x,randomIntervals.y)))*StageIntervalMultiplier);
        public void ResetEncounter()
        {
            reaperRetryWait=0;game.ClearReaperRetry();CurrentPhase=Phase.Attack;OpenLane=Random.Range(0,game.SpawnLaneCount);remaining=game.settings.StageValue(game.settings.attackSeconds,game.StageIndex,5);nextWave=ScaleInterval(1.5f);nextRandom=RandomInterval();SpawnAttempts=RandomSpawnAttempts=PatternSpawnAttempts=0;if(game.obstaclePatterns)game.obstaclePatterns.BeginAttack();
        }
        public void Tick(float dt)
        {
            if(game.GateVisible)return;
            if(CurrentPhase==Phase.Attack)
            {
                remaining-=dt;
                if(remaining<=0)
                {
                    if(!continuousObstacles){CurrentPhase=Phase.Clearing;return;}
                    remaining=game.settings.StageValue(game.settings.attackSeconds,game.StageIndex,5);
                    RefreshSafeLane();
                    if(game.obstaclePatterns)game.obstaclePatterns.BeginAttack();
                }
                if(Frequency<=0)return;
                if(continuousObstacles && game.ReaperRetryPending)
                {
                    reaperRetryWait+=dt;
                    if(reaperRetryWait>=.65f)
                    {
                        reaperRetryWait=0;
                        game.RetryReaper();
                    }
                    return;
                }
                reaperRetryWait=0;
                // Separate clocks: random obstacles are not tied to the selected pattern or its beat.
                nextWave-=dt;if(nextWave<=0){SpawnAttempts++;PatternSpawnAttempts++;game.SpawnWave();nextWave=ScaleInterval(game.settings.NextSpawnInterval(game.CurrentStageConfiguration?game.StageIndex:matchDesertSpawnRate?0:game.StageIndex)*Mathf.Max(1,patternIntervalMultiplier)*StageIntervalMultiplier);}
                if(continuousObstacles&&game.ReaperRetryPending)return;
                nextRandom-=dt;
                if(nextRandom<=0)
                {
                    int before=game.Hazards.Count;
                    SpawnAttempts++;RandomSpawnAttempts++;game.SpawnRandomObstacle();
                    nextRandom=continuousObstacles&&game.Hazards.Count==before?Mathf.Min(.25f,RandomInterval()):RandomInterval();
                }
                return;
            }
            if(CurrentPhase==Phase.Clearing)
            {
                foreach(var h in game.Hazards)
                {
                    if(!h||h.spent)continue;
                    if(Mathf.Abs(h.velocity.x)>.01f)return;
                    if(h.transform.position.y+h.size.y*.5f+1>game.player.position.y)return;
                }
                CurrentPhase=Phase.PrayerWindow;remaining=game.settings.StageValue(game.settings.restSeconds,game.StageIndex,3);return;
            }
            remaining-=dt;if(remaining<=0){OpenLane=(OpenLane+Random.Range(1,game.SpawnLaneCount))%game.SpawnLaneCount;CurrentPhase=Phase.Attack;remaining=game.settings.StageValue(game.settings.attackSeconds,game.StageIndex,5);nextWave=ScaleInterval(Random.Range(.35f,.7f));nextRandom=RandomInterval();if(game.obstaclePatterns)game.obstaclePatterns.BeginAttack();}
        }
        void RefreshSafeLane()
        {
            foreach(var h in game.Hazards)
                if(h&&!h.spent&&h.kind==FastingTopDownHazard.Kind.Reaper) return;
            int start=Random.Range(0,game.SpawnLaneCount);
            for(int i=0;i<game.SpawnLaneCount;i++)
            {
                int lane=(start+i)%game.SpawnLaneCount;
                if(lane==OpenLane)continue;
                float x=game.SpawnLaneX(lane);
                bool clear=true;
                foreach(var h in game.Hazards)
                {
                    if(!h||h.spent||h.transform.position.y+h.size.y*.5f<game.player.position.y)continue;
                    if(Mathf.Abs(h.transform.position.x-x)<=h.size.x*.5f*h.MaximumApproachScale+.5f){clear=false;break;}
                }
                if(clear){OpenLane=lane;return;}
            }
        }

        public bool LeavesLaneOpen(FastingTopDownHazard h)
        {
            if(Mathf.Abs(h.velocity.x)>.01f)return true; // Side winds have vertical escape space.
            float half=h.size.x*.5f*h.MaximumApproachScale+.5f;
            return Mathf.Abs(h.transform.position.x-game.SpawnLaneX(OpenLane))>half;
        }
    }
}
