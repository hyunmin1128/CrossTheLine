using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

namespace CrossTheLine.Minigames
{
    public sealed class SlidingPuzzle : MonoBehaviour
    {
        const int GridSize = 4;
        const int Empty = GridSize * GridSize - 1;
        const int BorderPixels = 1;

        [SerializeField] Camera puzzleCamera;
        [SerializeField] SpriteRenderer background;
        [SerializeField, Tooltip("Playable rectangle in background pixels, measured from its bottom-left corner.")]
        RectInt boardPixels = new(95, 25, 129, 129);
        [SerializeField, Tooltip("The 15 sprites in solution order, from top left to bottom right.")]
        Sprite[] pieceFrames;
        [SerializeField] Sprite completedArtwork;
        [SerializeField] PuzzleCompletion completion;
        [SerializeField, Min(1)] int shuffleMoves = 48;
        [SerializeField, Min(.01f)] float slideSeconds = .12f;
        [SerializeField] AudioClip[] knockClips = System.Array.Empty<AudioClip>();
        [SerializeField] AudioClip blockedClickSound;
        [SerializeField, FormerlySerializedAs("knockVolume"), Range(0, 1)] float clickVolume = .65f;

        readonly int[] board = new int[Empty + 1];
        readonly RectInt[] cells = new RectInt[Empty + 1];
        readonly SpriteRenderer[] pieces = new SpriteRenderer[Empty];
        int emptyCell = Empty;
        MinigameAudio audioPlayback;
        bool sliding;
        bool cleared;

        void Awake()
        {
            if (!puzzleCamera || !background || !background.sprite || !completedArtwork || !completion ||
                pieceFrames == null || pieceFrames.Length != Empty || System.Array.Exists(pieceFrames, frame => !frame) ||
                !BuildCells())
            {
                Debug.LogError("Sliding Puzzle needs a camera, board, 15 piece sprites and completion artwork.", this);
                enabled = false;
                return;
            }

            audioPlayback = new MinigameAudio(gameObject);
            audioPlayback.PrepareResponsiveEffects(3, knockClips.Append(blockedClickSound).ToArray());
            for (int index = 0; index <= Empty; index++)
                board[index] = index;
            Shuffle();
            for (int cell = 0; cell <= Empty; cell++)
            {
                if (board[cell] != Empty)
                    CreatePiece(board[cell], cell);
            }
            Debug.Log("Minigame5: 4×4 sliding puzzle ready.", this);
        }

        void OnDestroy()
        {
            foreach (SpriteRenderer piece in pieces)
                if (piece)
                    Destroy(piece.sprite);
        }

        void Update()
        {
            if (cleared)
                return;

            if (PuzzleCompletion.ClearPressed)
            {
                ShowClear();
                return;
            }

            if (sliding)
                return;

            Mouse mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame)
                return;

            Vector2 screen = mouse.position.ReadValue();
            if (!puzzleCamera.pixelRect.Contains(screen))
                return;

            Transform surface = background.transform;
            float depth = Vector3.Dot(surface.position - puzzleCamera.transform.position, puzzleCamera.transform.forward);
            Vector3 world = puzzleCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, depth));
            Sprite art = background.sprite;
            Vector2Int pixel = Vector2Int.FloorToInt((Vector2)surface.InverseTransformPoint(world) * art.pixelsPerUnit + art.pivot);
            int cell = FindPieceAt(pixel);
            if (cell < 0)
                return;

            if (!IsAdjacent(cell, emptyCell))
            {
                audioPlayback.PlayResponsiveEffect(blockedClickSound, clickVolume);
                return;
            }

            if (knockClips.Length > 0)
                audioPlayback.PlayResponsiveEffect(knockClips[Random.Range(0, knockClips.Length)], clickVolume);
            StartCoroutine(Slide(cell));
        }

        int FindPieceAt(Vector2Int pixel)
        {
            for (int cell = 0; cell < cells.Length; cell++)
                if (cell != emptyCell && cells[cell].Contains(pixel))
                    return cell;
            return -1;
        }

        bool BuildCells()
        {
            var xEdges = new int[GridSize + 1];
            var yEdges = new int[GridSize + 1];
            // The first row and column preserve the Aseprite grid divisions. Each pair shares its edge pixel.
            for (int i = 0; i < GridSize; i++)
            {
                xEdges[i + 1] = xEdges[i] + Mathf.RoundToInt(pieceFrames[i].rect.width) - BorderPixels;
                yEdges[i + 1] = yEdges[i] + Mathf.RoundToInt(pieceFrames[i * GridSize].rect.height) - BorderPixels;
            }

            float xScale = (boardPixels.width - BorderPixels) / (float)xEdges[GridSize];
            float yScale = (boardPixels.height - BorderPixels) / (float)yEdges[GridSize];
            for (int i = 1; i <= GridSize; i++)
            {
                xEdges[i] = Mathf.RoundToInt(xEdges[i] * xScale);
                yEdges[i] = Mathf.RoundToInt(yEdges[i] * yScale);
            }

            for (int row = 0; row < GridSize; row++)
            for (int column = 0; column < GridSize; column++)
            {
                int width = xEdges[column + 1] - xEdges[column] + BorderPixels;
                int height = yEdges[row + 1] - yEdges[row] + BorderPixels;
                if (width <= BorderPixels * 2 || height <= BorderPixels * 2)
                    return false;

                cells[row * GridSize + column] = new RectInt(boardPixels.xMin + xEdges[column],
                    boardPixels.yMax - BorderPixels - yEdges[row + 1], width, height);
            }
            return true;
        }

        void Shuffle()
        {
            int previous = -1;
            int[] neighbors = new int[4];
            int moves = shuffleMoves + Random.Range(0, 2);
            for (int move = 0; move < moves || IsSolved(); move++)
            {
                int count = 0;
                for (int cell = 0; cell <= Empty; cell++)
                    if (cell != previous && IsAdjacent(cell, emptyCell))
                        neighbors[count++] = cell;

                // Legal slides keep every starting layout solvable. Skip immediate reversals.
                previous = emptyCell;
                MoveIntoEmpty(neighbors[Random.Range(0, count)]);
            }
        }

        void CreatePiece(int index, int cell)
        {
            Sprite frame = pieceFrames[index];
            var piece = new GameObject($"Piece {index + 1:00}");
            piece.transform.SetParent(background.transform, false);

            // A bottom-left pivot lands on the art grid. Nine-slicing keeps the outline one pixel wide.
            Sprite outlined = Sprite.Create(frame.texture, frame.rect, Vector2.zero,
                background.sprite.pixelsPerUnit, 0, SpriteMeshType.FullRect, Vector4.one * BorderPixels);
            outlined.name = frame.name;
            var renderer = piece.AddComponent<SpriteRenderer>();
            renderer.sprite = outlined;
            renderer.drawMode = SpriteDrawMode.Sliced;
            renderer.sortingLayerID = background.sortingLayerID;
            renderer.sortingOrder = background.sortingOrder + 1;
            SetPieceRect(renderer, cells[cell].min, cells[cell].max);
            pieces[index] = renderer;
        }

        IEnumerator Slide(int cell)
        {
            sliding = true;
            SpriteRenderer piece = pieces[board[cell]];
            RectInt start = cells[cell];
            RectInt end = cells[emptyCell];
            for (float elapsed = 0; elapsed < slideSeconds; elapsed += Time.unscaledDeltaTime)
            {
                float progress = Mathf.SmoothStep(0, 1, elapsed / slideSeconds);
                Vector2Int min = Vector2Int.RoundToInt(Vector2.Lerp(start.min, end.min, progress));
                Vector2Int max = Vector2Int.RoundToInt(Vector2.Lerp(start.max, end.max, progress));
                SetPieceRect(piece, min, max);
                yield return null;
            }
            SetPieceRect(piece, end.min, end.max);
            MoveIntoEmpty(cell);
            sliding = false;

            if (!cleared && IsSolved())
                ShowClear();
        }

        void ShowClear()
        {
            cleared = true;
            completion.Show(completedArtwork);
            Debug.Log("Minigame5: sliding puzzle cleared.", this);
        }

        void SetPieceRect(SpriteRenderer piece, Vector2Int min, Vector2Int max)
        {
            Sprite art = background.sprite;
            piece.transform.localPosition = (min - art.pivot) / art.pixelsPerUnit;
            piece.size = (Vector2)(max - min) / art.pixelsPerUnit;
        }

        void MoveIntoEmpty(int cell)
        {
            board[emptyCell] = board[cell];
            board[cell] = Empty;
            emptyCell = cell;
        }

        bool IsSolved()
        {
            for (int cell = 0; cell <= Empty; cell++)
                if (board[cell] != cell)
                    return false;
            return true;
        }

        static bool IsAdjacent(int first, int second) =>
            Mathf.Abs(first % GridSize - second % GridSize) + Mathf.Abs(first / GridSize - second / GridSize) == 1;
    }
}
