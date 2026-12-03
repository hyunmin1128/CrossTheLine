using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CrossTheLine.Minigames.Jigsaw
{
    public sealed class JigsawPuzzle : MonoBehaviour
    {
        const int GridSize = 8;
        const int CellStep = 16;
        const int PieceCount = GridSize * GridSize;
        const int MaxRattledNeighbors = 3;
        const float PixelsPerUnit = 16;
        static readonly Vector2Int ArtworkSize = new(320, 180);
        static readonly Vector2Int[] CutCornerPixels = { new(0, 0), new(1, 0), new(0, 1) };

        [Serializable]
        struct PieceDefinition
        {
            public Sprite sprite;
            public Vector2Int solutionPixel;
        }

        [SerializeField] Camera puzzleCamera;
        [SerializeField] RectInt board = new(25, 26, 129, 129);
        [SerializeField] RectInt tray = new(171, 46, 133, 89);
        [SerializeField, Min(0)] int snapRadius = 3;
        [SerializeField] PieceDefinition[] pieces;
        [SerializeField] AudioClip pick;
        [SerializeField] AudioClip place;
        [SerializeField, Min(0)] float pickStartSeconds = .045f;
        [SerializeField, Min(0)] float placeStartSeconds = .068f;
        [SerializeField] AudioClip[] falls;
        [SerializeField, Min(.01f)] float trayRattleDuration = .15f;
        [SerializeField] PuzzleCompletion completion;
        [SerializeField] Sprite completedArtwork;

        sealed class Piece
        {
            public int index;
            public RectInt bounds;
            public bool[] opaque;
            public SpriteRenderer renderer;
            public Group group;
            public Vector2Int rattleDirection;
            public float rattleStartedAt;
        }

        // All pieces in a group share one offset from their original canvas positions.
        sealed class Group
        {
            public readonly List<Piece> pieces = new();
            public RectInt bounds;
            public Vector2Int offset;
            public bool onBoard;
            public bool hasCorner;
        }

        readonly Piece[] byIndex = new Piece[PieceCount];
        readonly List<Group> drawOrder = new();
        readonly List<Sprite> pixelAlignedSprites = new();
        readonly List<Piece> rattlingPieces = new();
        Group held;
        Vector2Int grabOffset;
        Vector2Int dragDirection;
        bool cleared;
        MinigameAudio audioPlayback;

        void Awake()
        {
            if (!puzzleCamera || pieces == null || pieces.Length != PieceCount)
            {
                Debug.LogError("Jigsaw needs a camera and 64 piece definitions.", this);
                enabled = false;
                return;
            }

            audioPlayback = new MinigameAudio(gameObject);
            audioPlayback.PrepareResponsiveEffects(4, pick, place);
            var texturePixels = new Dictionary<Texture2D, Color32[]>();
            for (int index = 0; index < pieces.Length; index++)
            {
                PieceDefinition definition = pieces[index];
                Sprite sprite = definition.sprite;
                var size = new Vector2Int((int)sprite.rect.width, (int)sprite.rect.height);
                var bounds = new RectInt(definition.solutionPixel, size);
                var obj = new GameObject(sprite.name);
                obj.transform.SetParent(transform, false);
                var renderer = obj.AddComponent<SpriteRenderer>();
                renderer.sprite = GetRenderSprite(sprite);
                var group = new Group { bounds = bounds, hasCorner = IsCorner(index) };
                var piece = new Piece
                {
                    index = index,
                    bounds = bounds,
                    opaque = BuildMask(sprite, size, texturePixels),
                    renderer = renderer,
                    group = group
                };
                group.pieces.Add(piece);
                byIndex[index] = piece;
                drawOrder.Add(group);
            }

            ShuffleTray();
        }

        Sprite GetRenderSprite(Sprite source)
        {
            if (source.pivot == (Vector2)Vector2Int.RoundToInt(source.pivot))
                return source;

            // Pixel Perfect Camera rounds the renderer transform. A half-pixel pivot
            // can move the artwork off its integer board position after that rounding.
            Sprite aligned = Sprite.Create(source.texture, source.rect, Vector2.zero,
                source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            aligned.name = source.name;
            pixelAlignedSprites.Add(aligned);
            return aligned;
        }

        void OnDestroy()
        {
            foreach (Sprite sprite in pixelAlignedSprites)
                Destroy(sprite);
        }

        void Update()
        {
            UpdateTrayRattles();
            if (cleared) return;
            if (PuzzleCompletion.ClearPressed)
            {
                ShowClear();
                return;
            }
            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            Rect viewport = puzzleCamera.pixelRect;
            Vector2 screen = mouse.position.ReadValue();
            Vector2 art = (screen - viewport.position) * ((Vector2)ArtworkSize / viewport.size);
            var pixel = Vector2Int.FloorToInt(art);

            if (held != null)
            {
                Vector2Int offset = pixel + grabOffset;
                if (BoardContains(pixel))
                    offset = FindSnapOffset(held, offset);
                if (held.pieces.Count > 1)
                    offset = ClampToBoard(held, offset);
                if (offset != held.offset)
                    dragDirection = CardinalDirection(offset - held.offset);
                held.offset = offset;
                UpdatePositions(held);
            }

            if (!mouse.leftButton.wasPressedThisFrame) return;
            if (held == null)
            {
                if (viewport.Contains(screen))
                    PickAt(pixel);
            }
            else if (new Rect(0, 0, Screen.width, Screen.height).Contains(screen))
                DropAt(pixel);
        }

        void ShuffleTray()
        {
            for (int i = drawOrder.Count - 1; i > 0; i--)
            {
                int swap = UnityEngine.Random.Range(0, i + 1);
                (drawOrder[i], drawOrder[swap]) = (drawOrder[swap], drawOrder[i]);
            }

            // The tray is smaller than 64 pieces. Eight piles leave multiple selectable pieces exposed.
            const int columns = 4;
            const int rows = 2;
            for (int i = 0; i < drawOrder.Count; i++)
            {
                Group group = drawOrder[i];
                int slot = i % (columns * rows);
                var center = tray.position + new Vector2Int(
                    tray.width * (2 * (slot % columns) + 1) / (2 * columns),
                    tray.height * (2 * (slot / columns) + 1) / (2 * rows));
                Vector2Int offset = center - group.bounds.position - group.bounds.size / 2;
                group.offset = ClampOffset(group.bounds, tray, offset);
                UpdatePositions(group);
            }
            UpdateSorting();
        }

        void PickAt(Vector2Int pixel)
        {
            int fallback = -1;
            int selected = -1;
            for (int i = drawOrder.Count - 1; i >= 0; i--)
            {
                Group group = drawOrder[i];
                Vector2Int originalPixel = pixel - group.offset;
                if (!group.bounds.Contains(originalPixel)) continue;
                if (HitsPiece(group, originalPixel))
                {
                    selected = i;
                    break;
                }
                if (fallback < 0 && HitsCell(group, originalPixel))
                    fallback = i;
            }

            if (selected < 0) selected = fallback;
            if (selected < 0) return;
            held = drawOrder[selected];
            grabOffset = held.offset - pixel;
            dragDirection = Vector2Int.zero;
            foreach (Piece piece in held.pieces)
            {
                if (rattlingPieces.Remove(piece))
                    SetPiecePosition(piece, Vector2Int.zero);
            }
            drawOrder.RemoveAt(selected);
            drawOrder.Add(held);
            UpdateSorting();
            audioPlayback.PlayResponsiveEffect(pick, .65f, startSeconds: pickStartSeconds);
        }

        void DropAt(Vector2Int pixel)
        {
            bool onBoard = BoardContains(pixel) || held.pieces.Count > 1;
            if (!onBoard && !tray.Contains(pixel)) return;

            Group group = held;
            held = null;
            group.onBoard = onBoard;
            if (!onBoard)
            {
                group.offset = ClampOffset(group.bounds, tray, group.offset);
                UpdatePositions(group);
                if (RattleTrayOnContact(group) && falls.Length > 0)
                    audioPlayback.PlayEffect(falls[UnityEngine.Random.Range(0, falls.Length)]);
                return;
            }

            group.offset = ClampToBoard(group, group.offset);
            bool joined = JoinAtOffset(group);
            bool inSolutionPosition = group.offset == board.position;
            bool validPlacement = joined || (inSolutionPosition && (group.hasCorner || group.pieces.Count > 1));
            if (inSolutionPosition && validPlacement)
            {
                drawOrder.Remove(group);
                drawOrder.Insert(0, group);
            }

            UpdatePositions(group);
            UpdateSorting();
            if (validPlacement)
                audioPlayback.PlayResponsiveEffect(place, .65f, startSeconds: placeStartSeconds);
            if (inSolutionPosition && group.pieces.Count == PieceCount)
                ShowClear();
        }

        void ShowClear()
        {
            cleared = true;
            completion.Show(completedArtwork);
        }

        bool RattleTrayOnContact(Group dropped)
        {
            RectInt footprint = new(dropped.bounds.position + dropped.offset, dropped.bounds.size);
            RectInt contactArea = new(footprint.position - Vector2Int.one, footprint.size + Vector2Int.one * 2);
            var coveredContactPixels = new HashSet<Vector2Int>();
            int neighbors = 0;
            for (int i = drawOrder.Count - 1; i >= 0 && neighbors < MaxRattledNeighbors; i--)
            {
                Group other = drawOrder[i];
                if (other == dropped || other.onBoard) continue;

                RectInt bounds = new(other.bounds.position + other.offset, other.bounds.size);
                if (!contactArea.Overlaps(bounds)) continue;

                // Check front to back so buried pieces don't react through the visible ones.
                bool visibleContact = false;
                for (int x = Mathf.Max(contactArea.xMin, bounds.xMin); x < Mathf.Min(contactArea.xMax, bounds.xMax); x++)
                {
                    for (int y = Mathf.Max(contactArea.yMin, bounds.yMin); y < Mathf.Min(contactArea.yMax, bounds.yMax); y++)
                    {
                        Vector2Int pixel = new(x, y);
                        if (!HitsPiece(other, pixel - other.offset)) continue;
                        Vector2Int local = pixel - dropped.offset;
                        bool touching = HitsPiece(dropped, local) ||
                            HitsPiece(dropped, local + Vector2Int.left) || HitsPiece(dropped, local + Vector2Int.right) ||
                            HitsPiece(dropped, local + Vector2Int.up) || HitsPiece(dropped, local + Vector2Int.down);
                        if (touching && coveredContactPixels.Add(pixel))
                            visibleContact = true;
                    }
                }

                if (!visibleContact) continue;
                StartTrayRattle(other.pieces[0], CardinalDirection(bounds.center - footprint.center));
                neighbors++;
            }

            if (neighbors == 0) return false;
            StartTrayRattle(dropped.pieces[0], dragDirection == Vector2Int.zero ? Vector2Int.up : dragDirection);
            return true;
        }

        static Vector2Int CardinalDirection(Vector2 delta)
        {
            if (Mathf.Abs(delta.x) > Mathf.Abs(delta.y))
                return delta.x < 0 ? Vector2Int.left : Vector2Int.right;
            return delta.y < 0 ? Vector2Int.down : Vector2Int.up;
        }

        void StartTrayRattle(Piece piece, Vector2Int direction)
        {
            piece.rattleDirection = direction;
            piece.rattleStartedAt = Time.time;
            if (!rattlingPieces.Contains(piece))
                rattlingPieces.Add(piece);
            SetTrayRattlePosition(piece, direction);
        }

        void UpdateTrayRattles()
        {
            for (int i = rattlingPieces.Count - 1; i >= 0; i--)
            {
                Piece piece = rattlingPieces[i];
                float progress = (Time.time - piece.rattleStartedAt) / trayRattleDuration;
                if (progress >= 1f)
                {
                    SetPiecePosition(piece, Vector2Int.zero);
                    rattlingPieces.RemoveAt(i);
                    continue;
                }

                Vector2Int nudge = progress < .4f ? piece.rattleDirection :
                    progress < .62f ? Vector2Int.zero : -piece.rattleDirection;
                SetTrayRattlePosition(piece, nudge);
            }
        }

        void SetTrayRattlePosition(Piece piece, Vector2Int nudge)
        {
            Vector2Int offset = piece.group.offset;
            SetPiecePosition(piece, ClampOffset(piece.bounds, tray, offset + nudge) - offset);
        }

        Vector2Int FindSnapOffset(Group group, Vector2Int suggested)
        {
            int bestDistance = snapRadius * snapRadius + 1;
            if (group.hasCorner && (board.position - suggested).sqrMagnitude < bestDistance)
                return board.position;

            Vector2Int bestOffset = suggested;
            foreach (Group other in drawOrder)
            {
                if (other == group || !other.onBoard) continue;
                int distance = (other.offset - suggested).sqrMagnitude;
                if (distance >= bestDistance || !AreNeighbors(group, other) || !FitsBoard(group, other.offset))
                    continue;
                bestDistance = distance;
                bestOffset = other.offset;
            }
            return bestOffset;
        }

        bool JoinAtOffset(Group group)
        {
            bool joined = false;
            // A single drop can connect more than two groups at the same position.
            for (int i = 0; i < drawOrder.Count;)
            {
                Group other = drawOrder[i];
                if (other == group || !other.onBoard || other.offset != group.offset || !AreNeighbors(group, other))
                {
                    i++;
                    continue;
                }

                foreach (Piece piece in other.pieces)
                    piece.group = group;
                group.pieces.AddRange(other.pieces);
                Vector2Int min = Vector2Int.Min(group.bounds.min, other.bounds.min);
                Vector2Int max = Vector2Int.Max(group.bounds.max, other.bounds.max);
                group.bounds = new RectInt(min, max - min);
                group.hasCorner |= other.hasCorner;
                drawOrder.RemoveAt(i);
                joined = true;
                i = 0;
            }
            return joined;
        }

        bool AreNeighbors(Group group, Group other)
        {
            foreach (Piece piece in group.pieces)
            {
                int index = piece.index;
                int column = index % GridSize;
                if (column > 0 && byIndex[index - 1].group == other) return true;
                if (column < GridSize - 1 && byIndex[index + 1].group == other) return true;
                if (index >= GridSize && byIndex[index - GridSize].group == other) return true;
                if (index < PieceCount - GridSize && byIndex[index + GridSize].group == other) return true;
            }
            return false;
        }

        static bool IsCorner(int index)
        {
            int row = index / GridSize;
            int column = index % GridSize;
            return (row == 0 || row == GridSize - 1) && (column == 0 || column == GridSize - 1);
        }

        bool BoardContains(Vector2Int pixel)
        {
            if (!board.Contains(pixel)) return false;
            int x = Mathf.Min(pixel.x - board.xMin, board.xMax - 1 - pixel.x);
            int y = Mathf.Min(pixel.y - board.yMin, board.yMax - 1 - pixel.y);
            return x + y >= 2;
        }

        bool FitsBoard(Group group, Vector2Int offset)
        {
            if (ClampOffset(group.bounds, board, offset) != offset) return false;
            // Each rounded corner excludes three pixels from the rectangular bounds.
            foreach (Vector2Int cut in CutCornerPixels)
            {
                int left = board.xMin + cut.x;
                int right = board.xMax - 1 - cut.x;
                int bottom = board.yMin + cut.y;
                int top = board.yMax - 1 - cut.y;
                if (HitsPiece(group, new Vector2Int(left, bottom) - offset) ||
                    HitsPiece(group, new Vector2Int(left, top) - offset) ||
                    HitsPiece(group, new Vector2Int(right, bottom) - offset) ||
                    HitsPiece(group, new Vector2Int(right, top) - offset))
                    return false;
            }
            return true;
        }

        Vector2Int ClampToBoard(Group group, Vector2Int offset)
        {
            Vector2Int clamped = ClampOffset(group.bounds, board, offset);
            if (FitsBoard(group, clamped)) return clamped;

            Vector2Int nearest = clamped;
            long bestDistance = long.MaxValue;
            for (int x = -2; x <= 2; x++)
            {
                for (int y = -2; y <= 2; y++)
                {
                    Vector2Int candidate = clamped + new Vector2Int(x, y);
                    Vector2Int delta = candidate - offset;
                    long distance = (long)delta.x * delta.x + (long)delta.y * delta.y;
                    if (distance >= bestDistance || !FitsBoard(group, candidate)) continue;
                    nearest = candidate;
                    bestDistance = distance;
                }
            }
            return nearest;
        }

        static bool HitsPiece(Group group, Vector2Int pixel)
        {
            if (!group.bounds.Contains(pixel)) return false;
            foreach (Piece piece in group.pieces)
            {
                if (!piece.bounds.Contains(pixel)) continue;
                Vector2Int local = pixel - piece.bounds.position;
                if (piece.opaque[local.x + local.y * piece.bounds.width]) return true;
            }
            return false;
        }

        static bool HitsCell(Group group, Vector2Int pixel)
        {
            // Fill recesses inside each piece's original square. Visible sprites still win hit tests.
            foreach (Piece piece in group.pieces)
            {
                int x = piece.index % GridSize * CellStep;
                int y = (GridSize - 1 - piece.index / GridSize) * CellStep;
                if (new RectInt(x, y, CellStep + 1, CellStep + 1).Contains(pixel))
                    return true;
            }
            return false;
        }

        static Vector2Int ClampOffset(RectInt bounds, RectInt region, Vector2Int offset)
        {
            return new Vector2Int(
                Mathf.Clamp(offset.x, region.xMin - bounds.xMin, region.xMax - bounds.xMax),
                Mathf.Clamp(offset.y, region.yMin - bounds.yMin, region.yMax - bounds.yMax));
        }

        static bool[] BuildMask(Sprite sprite, Vector2Int size, Dictionary<Texture2D, Color32[]> cache)
        {
            Texture2D texture = sprite.texture;
            if (!cache.TryGetValue(texture, out Color32[] pixels))
            {
                pixels = texture.GetPixels32();
                cache.Add(texture, pixels);
            }

            var mask = new bool[size.x * size.y];
            int xStart = (int)sprite.rect.x;
            int yStart = (int)sprite.rect.y;
            for (int y = 0; y < size.y; y++)
            {
                for (int x = 0; x < size.x; x++)
                    mask[x + y * size.x] = pixels[xStart + x + (yStart + y) * texture.width].a > 0;
            }
            return mask;
        }

        static void UpdatePositions(Group group)
        {
            foreach (Piece piece in group.pieces)
                SetPiecePosition(piece, Vector2Int.zero);
        }

        static void SetPiecePosition(Piece piece, Vector2Int visualOffset)
        {
            Vector2 pixel = (Vector2)(piece.bounds.position + piece.group.offset + visualOffset) + piece.renderer.sprite.pivot;
            piece.renderer.transform.localPosition = (pixel - (Vector2)ArtworkSize / 2f) / PixelsPerUnit;
        }

        void UpdateSorting()
        {
            int order = 0;
            foreach (Group group in drawOrder)
            {
                foreach (Piece piece in group.pieces)
                    piece.renderer.sortingOrder = ++order;
            }
        }
    }
}
