using System.Collections.Generic;
using UnityEngine;
namespace CrossTheLine.Minigames
{
    public sealed partial class FastingTopDownGame
    {
        bool mazeMirror;
        int lastMazePage = -1;
        float WallFloorThickness {get{var sprite=ConfiguredObstacle(FastingTopDownHazard.Kind.Wall,ruinsArt.verticalWall,true).body.sprite;return Mathf.Clamp(sprite.bounds.size.x/sprite.bounds.size.y*(settings.laneSpacing+.16f)*ruinsArt.wallThicknessScale*settings.laterStageObstacleScale,.3f,.8f);}}
        bool AuthoredMazeActive()
        {
            float bottom = gameCamera.transform.position.y - gameCamera.orthographicSize;
            foreach (var h in hazards)
                if (h && !h.spent && h.IsAuthoredMazeWall && h.body.bounds.max.y >= bottom)
                    return true;
            return false;
        }

        bool SpawnAuthoredRuinsMaze(float offset)
        {
            var pages = ruinsArt.mazePages;
            if (pages == null || pages.Length == 0) return false;
            foreach (var h in hazards)
            {
                if (h && !h.spent && h.kind == FastingTopDownHazard.Kind.Wall &&
                    h.transform.position.y > gameCamera.transform.position.y-gameCamera.orthographicSize)
                {
                    CurrentBalance.suppressedGroups++;
                    return true;
                }
            }

            bool excludeLast = pages.Length > 1 && lastMazePage >= 0 && lastMazePage < pages.Length;
            int pageIndex = Random.Range(0, pages.Length - (excludeLast ? 1 : 0));
            if (excludeLast && pageIndex >= lastMazePage) pageIndex++;
            var page = pages[pageIndex];
            if (page == null || !page.image || page.walls == null || page.walls.Length == 0) return false;
            var background = System.Array.Find(backgrounds, bg => bg);
            if (!background) return false;
            Bounds bounds = background.bounds;
            float unitsPerPixel = bounds.size.x / page.image.width;
            float heightPerPixel = bounds.size.y / page.image.height;
            float bottom = gameCamera.transform.position.y + gameCamera.orthographicSize + 1 + offset;
            foreach (var existing in hazards)
            {
                if (!existing || existing.spent || existing.kind == FastingTopDownHazard.Kind.Wall) continue;
                if (existing.body.bounds.max.y >= bottom - .75f)
                {
                    CurrentBalance.suppressedGroups++;
                    return true;
                }
            }
            int id = ++nextFormationId;
            var pending = new List<FastingTopDownHazard>();
            foreach (var wall in page.walls)
            {
                // A wide row breaks a tile at a time. The pieces still share the original image alignment.
                int count = wall.width > wall.height ? Mathf.CeilToInt(wall.width / 31f) : 1;
                for (int i = 0; i < count; i++)
                {
                    int x = wall.x + wall.width * i / count;
                    int right = wall.x + wall.width * (i+1) / count;
                    var pixels = new Rect(x, page.image.height - wall.yMax, right-x, wall.height);
                    var prefab = ConfiguredObstacle(FastingTopDownHazard.Kind.Wall, ruinsArt.wall);
                    var hazard = Instantiate(prefab,hazardRoot);
                    hazard.name = $"MazePage{pageIndex+1}_Wall";
                    hazard.formationId = id;
                    hazard.ConfigureMazeArtwork(page.image, pixels, unitsPerPixel, heightPerPixel);
                    hazard.transform.position = new Vector3(bounds.min.x + pixels.center.x*unitsPerPixel, bottom + pixels.center.y*heightPerPixel);
                    pending.Add(hazard);
                }
            }
            if (pending.Exists(wall => !PickupPathClear(wall)))
            {
                foreach (var wall in pending)
                {
                    RecordRejection(wall,"pickup");
                    Destroy(wall.gameObject);
                }
                return true;
            }
            lastMazePage = pageIndex;
            foreach (var wall in pending)
            {
                wall.formationCount = pending.Count;
                RegisterHazard(wall);
            }
            return true;
        }

        void SpawnLargeRuinsMaze(float offset)
        {
            if (SpawnAuthoredRuinsMaze(offset)) return;
            foreach(var h in hazards)if(h&&!h.spent&&h.kind==FastingTopDownHazard.Kind.Wall&&h.transform.position.y>player.position.y-2){CurrentBalance.suppressedGroups++;return;}
            var pending=new List<FastingTopDownHazard>();int id=++nextFormationId;
            float length=settings.laneSpacing,y=cameraY+gameCamera.orthographicSize+5+offset;
            int sign=mazeMirror?-1:1;mazeMirror=!mazeMirror;
            int escape=sign>0?SpawnLaneCount-1:0;float escapeX=SpawnLaneX(escape);
            foreach(var other in hazards)if(other&&!other.spent&&other.transform.position.y>player.position.y-2&&Mathf.Abs(other.transform.position.x-escapeX)<other.size.x*.5f+.65f){CurrentBalance.suppressedGroups++;return;}
            // One short-lived large roadblock with an open side, rather than a stage-wide maze.
            int segments=Mathf.Clamp(SpawnLaneCount-2,2,7);
            float roadCenter=(SpawnRoadRange.x+SpawnRoadRange.y)*.5f;
            for(int col=0;col<segments;col++)pending.Add(CreateMazeWall(false,roadCenter+sign*(SpawnLaneX(col)-roadCenter),y,id));
            // Connected vertical return makes an L rather than disconnected short blocks.
            float edge=sign>0?SpawnRoadRange.x+.5f:SpawnRoadRange.y-.5f;
            for(int i=1;i<=2;i++)pending.Add(CreateMazeWall(true,edge,y+i*length,id));
            bool clear=true;
            foreach(var h in pending)if(!FitsSpawnRoad(h)||!PickupPathClear(h)||SpawnOverlapsHazard(h)){clear=false;break;}
            foreach(var h in pending){if(clear){h.formationCount=pending.Count;RegisterHazard(h);}else {RecordRejection(h);Destroy(h.gameObject);}}
            if(clear&&encounterDirector)encounterDirector.ReserveSweepEscape(escape);
        }
        FastingTopDownHazard CreateMazeWall(bool vertical,float x,float y,int id)
        {
            var h=Instantiate(ConfiguredObstacle(FastingTopDownHazard.Kind.Wall,vertical&&ruinsArt.verticalWall?ruinsArt.verticalWall:ruinsArt.wall,vertical),hazardRoot);
            h.name=vertical?"MazeWall_Vertical":"MazeWall_Horizontal";h.formationId=id;
            h.ConfigureWallSegment(vertical,settings.laneSpacing,ruinsArt.wallThicknessScale*settings.laterStageObstacleScale,WallFloorThickness);
            h.transform.position=new Vector3(x,y);h.warning=0;h.velocity=Vector2.zero;h.scrollOnly=true;h.lifetime=40;return h;
        }
    }
}
