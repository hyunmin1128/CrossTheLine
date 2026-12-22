using System;
using System.Collections.Generic;
using UnityEngine;

namespace CrossTheLine.Minigames.Fishing
{
    // The same simulation is used by live input and seeded balance tests.
    public sealed class NetFishingSession
    {
        public enum Phase { Introduction, Exploring, Casting, Waiting, Bite, Fighting, Result, Replacing, Complete, CatchReveal, BitePull, TornNetEscape, FishEscape }
        readonly NetFishingSettings settings;
        readonly System.Random random;
        public Phase State { get; private set; }=Phase.Introduction;
        public int FishCaught { get; private set; }
        public int LastCatch { get; private set; }
        public const int LegendStatisticsIndex = -1;
        readonly Dictionary<int,int> catchesByFish = new();
        readonly Dictionary<int,int> escapesByFish = new();
        public int? MostCaughtFish => MostFrequent(catchesByFish);
        public int CatchCount(int? fishIndex) =>
            fishIndex.HasValue && catchesByFish.TryGetValue(fishIndex.Value, out int count) ? count : 0;
        public int? MostEscapedFish => MostFrequent(escapesByFish);
        int StatisticsIndex => IsLegend ? LegendStatisticsIndex : FishType;

        static int? MostFrequent(Dictionary<int,int> totals)
        {
            int? best = null;
            int count = 0;
            foreach (var pair in totals)
            {
                if (pair.Value <= count) continue;
                best = pair.Key;
                count = pair.Value;
            }
            return best;
        }

        void RecordEscape()
        {
            Escapes++;
            escapesByFish.TryGetValue(StatisticsIndex, out int total);
            escapesByFish[StatisticsIndex] = total+1;
        }

        public int Escapes { get; private set; }
        public int BrokenNets { get; private set; }
        public int Casts { get; private set; }
        public float Elapsed { get; private set; }
        public float PhaseTime { get; private set; }
        public float FightTime { get; private set; }
        public float CastElapsed { get; private set; }
        public float Progress { get; private set; }
        public float Integrity { get; private set; }=1;
        public float Zone { get; private set; }=.5f;
        public float Fish { get; private set; }=.5f;
        public bool IsLegend { get; private set; }
        public int FishType { get; private set; }
        public bool LegendWarning { get; private set; }
        public int JourneyLeg => settings.FishingLeg(FishCaught);
        public bool ReachedMilestone { get; private set; }
        public float ZoneHeight=>settings.catchZoneHeight;
        public float ProgressRequired=>IsLegend?settings.legendProgressRequired:settings.normalProgressRequired;
        bool ExpertFish => FishType >= 8;
        bool FastFish => FishType >= 4;
        public float ProgressGainPerSecond => IsLegend ? settings.legendProgressGainPerSecond : ExpertFish ? settings.expertProgressGainPerSecond : FastFish ? settings.fastProgressGainPerSecond : settings.progressGainPerSecond;
        public float CatchLimitSeconds => IsLegend ? settings.legendCatchSeconds : ExpertFish ? settings.expertCatchSeconds : FastFish ? settings.fastCatchSeconds : settings.maximumCatchSeconds;
        float TravelWidth => IsLegend ? settings.legendTravelWidth : ExpertFish ? settings.expertTravelWidth : FastFish ? settings.fastTravelWidth : settings.normalTravelWidth;
        float TravelTarget(float fraction) => .5f + (fraction - .5f) * TravelWidth;
        public float FishTrackInset { get; set; }
        float TrackPosition(float position)
        {
            float inset = Mathf.Clamp(FishTrackInset,0,.5f);
            return Mathf.Lerp(inset,1-inset,position);
        }
        public float FishTrackPosition => TrackPosition(Fish);
        public bool Inside=>Mathf.Abs(FishTrackPosition-Zone)<=ZoneHeight*.5f;
        public string ResultMessage { get; private set; }="";
        static readonly float[][] SwimPatterns =
        {
            new[]{.75f,.38f,0f,.32f,.68f,1f,.45f},
            new[]{.22f,.55f,1f,.82f,.36f,0f,.6f},
            new[]{.12f,.48f,.28f,0f,.5f,1f,.72f},
            new[]{1f,.6f,.18f,.44f,.8f,.25f,0f}
        };
        float duration,fishTarget,retarget,tapClock=100,pendingZoneLift,swimSpeed;
        int swimPatternStep;
        bool reverseSwimPattern;
        float timeInZone, escapeCooldown, legendDashTarget;
        int legendDashCycle;
        public NetFishingSession(NetFishingSettings configuration,int seed){settings=configuration;random=new System.Random(seed);}
        float Range(float low,float high)=>low+(high-low)*(float)random.NextDouble();
        void Change(Phase phase){State=phase;PhaseTime=0;}
        public void Start(){if(State==Phase.Introduction)Change(Phase.Exploring);}
        internal void ClearForTesting()
        {
            FishCaught = Mathf.Max(FishCaught, settings.goalFish);
            Change(Phase.Complete);
        }
        public bool Cast(bool isLegend=false, int fishType=0)
        {
            if(State!=Phase.Exploring)return false;
            IsLegend=isLegend;
            FishType=fishType;
            LegendWarning=false;
            ReachedMilestone=false;
            Casts++;LastCatch=0;CastElapsed=0;Change(Phase.Casting);return true;
        }
        public void Step(float dt,bool tap,bool advance=false)
        {
            if(State==Phase.Introduction||State==Phase.Complete)return;
            dt=Mathf.Clamp(dt,0,.1f);Elapsed+=dt;PhaseTime+=dt;tapClock+=dt;
            if(State==Phase.Casting||State==Phase.Waiting||State==Phase.Bite||State==Phase.Fighting)
            {
                CastElapsed+=dt;
            }
            switch(State)
            {
                case Phase.Casting:
                    if(PhaseTime>=settings.castSeconds){duration=Range(settings.biteDelay.x,settings.biteDelay.y);Change(Phase.Waiting);}break;
                case Phase.Waiting:
                    if(PhaseTime>=duration)Change(Phase.Bite);break;
                case Phase.Bite:
                    if (PhaseTime >= settings.biteNoticeSeconds)
                    {
                        RecordEscape();
                        ResultMessage = "Missed the bite. The fish got away.";
                        Change(Phase.Result);
                    }
                    else if (advance) Change(Phase.BitePull);
                    break;
                case Phase.BitePull:
                    if (PhaseTime >= Mathf.Max(.1f, settings.bitePullSeconds))
                    {
                        Zone=Fish=.5f;fishTarget=Range(.15f,.85f);retarget=0;Progress=settings.startingProgress;FightTime=0;tapClock=100;pendingZoneLift=0;
                        swimPatternStep=random.Next(SwimPatterns[0].Length);reverseSwimPattern=random.Next(2)==0;
                        timeInZone=escapeCooldown=0;legendDashCycle=-1;
                        Change(Phase.Fighting);
                    }
                    break;
                case Phase.Fighting:Fight(dt,tap);break;
                case Phase.CatchReveal:
                    if (PhaseTime >= Mathf.Max(.1f, settings.catchRevealSeconds)) Change(Phase.Result);
                    break;
                case Phase.FishEscape:
                    if (PhaseTime >= Mathf.Max(.1f, settings.fishEscapeSeconds)) Change(Phase.Result);
                    break;
                case Phase.Result:
                    if (advance) Change(FishCaught >= settings.goalFish ? Phase.Complete : Phase.Exploring);
                    break;
                case Phase.TornNetEscape:
                    if (PhaseTime >= Mathf.Max(.1f, settings.tornNetEscapeSeconds)) Change(Phase.Replacing);
                    break;
                case Phase.Replacing:
                    if (PhaseTime >= settings.replacementSeconds && advance)
                    {
                        Integrity = 1;
                        Change(Phase.Exploring);
                    }
                    break;
            }
        }
        internal void RestoreNetForTesting()
        {
            Integrity = 1;
            if (State == Phase.Replacing || State == Phase.TornNetEscape) Change(Phase.Exploring);
        }

        void Fight(float dt,bool tap)
        {
            FightTime+=dt;
            if (FightTime >= CatchLimitSeconds)
            {
                RecordEscape();
                ResultMessage = "Time ran out. The fish got away.";
                Change(Phase.FishEscape);
                return;
            }
            UpdateFish(dt);
            float halfZone=ZoneHeight*.5f;
            bool acceptedTap=tap&&tapClock>=settings.minimumTapInterval;
            if(acceptedTap)
            {
                tapClock=0;
                pendingZoneLift=Mathf.Min(pendingZoneLift+settings.tapLift,1-halfZone-Zone);
            }
            float lift=Mathf.Min(pendingZoneLift,settings.tapLift*dt/settings.tapSlideSeconds);
            pendingZoneLift-=lift;
            float fall=lift>0?0:settings.zoneFallSpeed*dt;
            Zone=Mathf.Clamp(Zone+lift-fall,halfZone,1-halfZone);
            if (Inside) Progress += ProgressGainPerSecond * dt;
            else
            {
                Progress -= settings.progressLossPerSecond * dt;
                float damage = settings.netDamagePerSecond * dt;
                if (acceptedTap) damage += settings.badTapNetDamage;
                damage *= IsLegend ? settings.legendFishNetDamageMultiplier
                    : settings.TuningFor(FishType)?.netDamageMultiplier ?? (ExpertFish ? settings.expertFishNetDamageMultiplier
                    : FastFish ? settings.fastFishNetDamageMultiplier
                    : settings.normalFishNetDamageMultiplier);
                Integrity -= damage;
            }
            Progress=Mathf.Clamp(Progress,0,ProgressRequired);Integrity=Mathf.Clamp01(Integrity);
            if(Integrity<=0){BrokenNets++;ResultMessage="Your net tore. Replacing it…";Change(Phase.TornNetEscape);}
            else if(Progress>=ProgressRequired)
            {
                var reward = ExpertFish ? settings.expertCatchReward : FastFish ? settings.fastCatchReward : new Vector2Int(settings.minimumCatch,settings.maximumCatch);
                int low=Mathf.Max(1,reward.x),high=Mathf.Max(low,reward.y);
                LastCatch=IsLegend?settings.legendCatch:random.Next(low,high+1);
                int previousLeg = JourneyLeg;
                FishCaught += LastCatch;
                catchesByFish[StatisticsIndex] = CatchCount(StatisticsIndex) + 1;
                ReachedMilestone = JourneyLeg > previousLeg && FishCaught < settings.goalFish;
                ResultMessage=IsLegend?$"Legendary catch! +{LastCatch} fish":$"Catch: +{LastCatch} fish";
                Change(Phase.CatchReveal);
            }
            else if(Progress<=0)
            {
                RecordEscape();ResultMessage="The fish got away.";Change(Phase.FishEscape);
            }
        }

        void UpdateFish(float dt)
        {
            float speed=settings.fishSpeed;
            if(IsLegend)
            {
                float phase=Mathf.Repeat(FightTime,2.8f);
                LegendWarning=phase>=1.4f&&phase<1.95f;
                int cycle = Mathf.FloorToInt(FightTime/2.8f);
                int turn = (cycle + swimPatternStep) % 7;
                bool up = turn == 0 || turn >= 4;
                if (reverseSwimPattern) up = !up;
                if (phase >= 1.4f && legendDashCycle != cycle)
                {
                    legendDashCycle = cycle;
                    legendDashTarget = Inside ? EscapeTarget() : TravelTarget(up ? 1 : 0);
                }
                if (LegendWarning) return;
                float target = phase < 1.4f ? TravelTarget(up ? .12f : .88f) : legendDashTarget;
                speed*=settings.legendFishSpeedMultiplier*(phase>=1.95f?settings.legendDashSpeedMultiplier:1f);
                Fish=Mathf.MoveTowards(Fish,target,speed*dt);
                return;
            }

            float baseSpeed = settings.TuningFor(FishType)?.moveSpeed ?? (ExpertFish ? settings.expertFishSpeed : FastFish ? settings.fastFishSpeed : settings.fishSpeed);
            timeInZone = Inside ? timeInZone + dt : 0;
            escapeCooldown = Mathf.Max(0, escapeCooldown - dt);
            retarget -= dt;
            float reactionTime = ExpertFish ? settings.expertEscapeReactionSeconds
                : FastFish ? settings.fastEscapeReactionSeconds : settings.normalEscapeReactionSeconds;
            if (escapeCooldown <= 0 && timeInZone >= reactionTime)
            {
                float escape = EscapeTarget();
                if (Mathf.Abs(escape - Fish) > .02f)
                {
                    fishTarget = escape;
                    swimSpeed = baseSpeed * settings.escapeSpeedMultiplier;
                    retarget = Mathf.Abs(fishTarget - Fish) / swimSpeed + .2f;
                    escapeCooldown = retarget + (FastFish ? 1f : 1.55f);
                    timeInZone = 0;
                }
            }
            if (retarget <= 0)
            {
                var pattern = SwimPatterns[FishType % SwimPatterns.Length];
                float next = pattern[swimPatternStep];
                swimPatternStep = (swimPatternStep + 1) % pattern.Length;
                fishTarget = TravelTarget(reverseSwimPattern ? 1-next : next);
                swimSpeed = baseSpeed * Range(.85f, 1.15f);
                float pause = Range(settings.fishRetargetSeconds.x,settings.fishRetargetSeconds.y) * (FastFish ? .18f : .27f);
                retarget = Mathf.Abs(fishTarget - Fish) / swimSpeed + pause;
            }
            Fish = Mathf.MoveTowards(Fish, fishTarget, swimSpeed * dt);
        }

        float EscapeTarget()
        {
            float low = TravelTarget(0), high = TravelTarget(1);
            float below = Zone - ZoneHeight * .5f - TrackPosition(low);
            float above = TrackPosition(high) - Zone - ZoneHeight * .5f;
            if (below > 0 && above > 0) return FishTrackPosition < Zone ? low : high;
            return above > below ? high : low;
        }
    }
}
