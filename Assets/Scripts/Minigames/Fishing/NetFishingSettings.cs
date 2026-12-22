using UnityEngine;

namespace CrossTheLine.Minigames.Fishing
{
    [CreateAssetMenu(menuName="CrossTheLine/Minigames/Net Fishing Settings")]
    public sealed class NetFishingSettings : ScriptableObject
    {
        [System.Serializable]
        public sealed class FishTuning
        {
            public string name;
            [Tooltip("어획 구간 1, 2, 3의 상대 출현 가중치입니다. 0이면 해당 구간에서 제외됩니다.")]
            public Vector3Int spawnWeights;
            [Min(.05f)] public float moveSpeed = .27f;
            [Min(0)] public float netDamageMultiplier = 1;
        }

        [Header("Fish 1–9 · 스프라이트 배열과 같은 순서")]
        public FishTuning[] fishTuning;

        public FishTuning TuningFor(int fishIndex) =>
            fishTuning != null && fishIndex >= 0 && fishIndex < fishTuning.Length ? fishTuning[fishIndex] : null;

        [Header("목표와 포획 수")]
        [Min(1)] public int goalFish=150;
        [Min(.1f)] public float catchRevealSeconds = .65f;
        [Min(1)] public int minimumCatch=1,maximumCatch=8;
        [Header("배와 스팟")]
        [Min(.1f)] public float boatSpeed=3.2f;
        public Rect boatBounds=new Rect(-7.3f,-2.6f,14.6f,5.7f);
        [Min(.1f), Tooltip("Maximum horizontal casting distance from the boat to a spot on the right.")] public float castRadius=4.25f;
        [Min(0)] public float castMinimumHorizontalDistance = .25f;
        [Min(.1f)] public float castVerticalTolerance = 1.2f;
        [Min(.1f)] public float castAlignmentRadius = 1.4f;
        [Min(.1f)] public float castAlignmentSpeed = 4.5f;
        [Min(1)] public float spotLifetimeSeconds=15f;
        [Tooltip("Normalized camera area in which fishing spots may appear.")]
        public Rect spotViewportBounds = new Rect(.08f, .12f, .84f, .68f);
        [Min(0)] public float minimumSpotSeparation = .9f;
        [Min(0)] public float castSeconds=1.1f;
        public Vector2 biteDelay=new Vector2(1,10);
        [Min(.1f)] public float biteNoticeSeconds=3f;
        [Min(.1f)] public float bitePullSeconds = .36f;
        [Header("물고기와 연타 조작")]
        [Min(1),Tooltip("Fish1~4의 그물 당기기 제한 시간")] public float maximumCatchSeconds=40;
        [Range(.05f,.8f)] public float catchZoneHeight=.34f;
        [Min(.01f)] public float tapLift=.2f;
        [Min(.01f)] public float tapSlideSeconds=.10f;
        [Min(.01f)] public float zoneFallSpeed=.52f;
        [Min(.03f)] public float minimumTapInterval=.1f;
        [Range(.01f,.9f)] public float startingProgress=.28f;
        [Min(0)] public float progressGainPerSecond=0.054f, fastProgressGainPerSecond=0.049f, expertProgressGainPerSecond=0.045f, legendProgressGainPerSecond=0.040f;
        [Min(0)] public float progressLossPerSecond=.035f;
        [Min(.05f)] public float fishSpeed=.27f;
        [Min(1)] public float fastCatchSeconds=35, expertCatchSeconds=30, legendCatchSeconds=30;
        public Vector2Int fastCatchReward=new Vector2Int(9,16), expertCatchReward=new Vector2Int(17,24);
        [Range(0,1)] public float normalTravelWidth=0.48f, fastTravelWidth=0.76f, expertTravelWidth=0.92f, legendTravelWidth=0.99f;
        [Min(.05f)] public float fastFishSpeed=.43f, expertFishSpeed=.60f;
        public Vector2 fishRetargetSeconds=new Vector2(.7f,1.5f);
        [Header("물고기 회피 반응")]
        [Min(.05f)] public float normalEscapeReactionSeconds = .50f, fastEscapeReactionSeconds = .33f, expertEscapeReactionSeconds = .22f;
        [Min(1)] public float escapeSpeedMultiplier = 1.27f;
        [Min(1)] public float legendDashSpeedMultiplier = 1.82f;
        [Header("Legend 물고기")]
        [Range(0,1)] public float legendChance=.01f;

        [Min(1)] public int middleFishingStartsAt = 30;
        [Min(2)] public int lateFishingStartsAt = 90;
        [Tooltip("Relative weight per fish in the normal, fast and expert groups. Legend chance is rolled separately.")]
        public Vector3Int earlyFishWeights = new Vector3Int(1, 0, 0);
        public Vector3Int middleFishWeights = new Vector3Int(20, 79, 0);
        public Vector3Int lateFishWeights = new Vector3Int(10, 79, 40);
        [Range(0, 1)] public float normalFishNetDamageMultiplier = .55f;
        [Min(1)] public int legendCatch=25;
        [Min(1)] public float legendFishSpeedMultiplier=3.1f;
        [Min(.1f)] public float legendProgressRequired=1f;
        [Min(.1f)] public float normalProgressRequired=.90f;
        [Header("그물 손상과 교체")]
        [Min(0)] public float netDamagePerSecond=.035f;
        [Min(0)] public float fastFishNetDamageMultiplier = 1, expertFishNetDamageMultiplier = 1, legendFishNetDamageMultiplier = 1;
        [Min(0)] public float badTapNetDamage=.012f;
        [Min(0)] public float replacementSeconds=6;
        [Min(.1f)] public float tornNetEscapeSeconds = 2.2f;
        [Min(.1f)] public float fishEscapeSeconds = .85f;

        public int FishingLeg(int fishCaught)
        {
            if (fishCaught < middleFishingStartsAt) return 1;
            return fishCaught < Mathf.Max(middleFishingStartsAt + 1, lateFishingStartsAt) ? 2 : 3;
        }
    }
}
