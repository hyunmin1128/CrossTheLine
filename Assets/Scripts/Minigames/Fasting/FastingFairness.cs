using UnityEngine;
namespace CrossTheLine.Minigames
{
    public sealed partial class FastingTopDownGame
    {
        public Vector2 SpawnRoadRange
        {
            get
            {
                var edges=spawnSettings&&spawnSettings.stages!=null&&StageIndex<spawnSettings.stages.Length
                    ? spawnSettings.stages[StageIndex].roadEdges : new Vector2(.18f,.82f);
                float halfWidth=gameCamera.orthographicSize*gameCamera.aspect;
                float left=gameCamera.transform.position.x-halfWidth, right=left+2*halfWidth;
                if(backgrounds!=null&&backgrounds.Length>0&&backgrounds[0])
                {
                    var bounds=backgrounds[0].bounds;
                    left=bounds.min.x;
                    right=bounds.max.x;
                }
                return new Vector2(Mathf.Lerp(left,right,Mathf.Clamp(edges.x,0,.45f)),Mathf.Lerp(left,right,Mathf.Clamp(edges.y,.55f,1)));
            }
        }
        public int SpawnLaneCount=>Mathf.Max(5,Mathf.FloorToInt((SpawnRoadRange.y-SpawnRoadRange.x)/settings.laneSpacing));
        public float SpawnLaneCenter=>(SpawnLaneCount-1)*.5f;
        public float SpawnLaneX(float lane)=>(SpawnRoadRange.x+SpawnRoadRange.y)*.5f+(lane-SpawnLaneCenter)*settings.laneSpacing;
        public bool FitsSpawnRoad(FastingTopDownHazard h)
        {
            var range=SpawnRoadRange;
            float center=h.transform.position.x;
            return center>=range.x-.01f&&center<=range.y+.01f;
        }
        public float SlowStatusRemaining=>Mathf.Max(slow,thornSlow);
        public float RootStatusRemaining=>root;
        public float BurnStatusRemaining=>prayerLock;
        public float ReverseStatusRemaining=>reverse;
    }
}
