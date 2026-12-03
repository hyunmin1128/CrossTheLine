using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CrossTheLine.Minigames.Nonogram
{
    [RequireComponent(typeof(Canvas))]
    public sealed class NonogramPuzzle : MonoBehaviour
    {
        enum Mark { Empty, Filled, Crossed }
        enum DragAxis { Undecided, Horizontal, Vertical }

        const int Size = 15;
        static readonly Color32 GivenCrossColor = new(172, 50, 50, 255);

        [SerializeField] PuzzleCompletion completion;

        [Header("Artwork")]
        [SerializeField] Sprite solutionMask;
        [SerializeField, Tooltip("Position of the trimmed mask within the 15×15 canvas, from the top left.")]
        Vector2Int maskOffset = new(1, 0);
        [SerializeField] Sprite completedArtwork;

        [Header("Board")]
        [SerializeField] TMP_FontAsset silverFont;
        [SerializeField, Min(12)] float cellSize = 24;
        [SerializeField, Min(1)] float thinLine = 1;
        [SerializeField, Min(2)] float thickLine = 3;
        [SerializeField] Color emptyColor = new Color32(247, 244, 230, 255);
        [SerializeField] Color filledColor = new Color32(41, 49, 59, 255);
        [SerializeField] Color crossColor = new Color32(155, 63, 52, 255);
        [SerializeField] Color completedClueColor = new Color32(105, 109, 116, 255);
        [SerializeField] Color lineColor = new Color32(71, 78, 87, 255);

        [Header("Sound")]
        [SerializeField] AudioClip cellSound;
        [SerializeField, Range(0, 1)] float cellSoundVolume = .3f;
        [SerializeField, Range(.1f, 3)] float dragPitchMin = 1;
        [SerializeField, Range(.1f, 3)] float dragPitchMax = 1.5f;
        [SerializeField, Min(.02f)] float dragSoundSpacing = .035f;

        readonly bool[,] solution = new bool[Size, Size];
        readonly bool[,] givenCrosses = new bool[Size, Size];
        readonly Mark[,] marks = new Mark[Size, Size];
        readonly UnityEngine.UI.Image[,] cells = new UnityEngine.UI.Image[Size, Size];
        readonly RectTransform[,] crosses = new RectTransform[Size, Size];

        readonly int[][] rows = new int[Size][];
        readonly int[][] columns = new int[Size][];
        readonly TextMeshProUGUI[][] rowLabels = new TextMeshProUGUI[Size][];
        readonly TextMeshProUGUI[][] columnLabels = new TextMeshProUGUI[Size][];
        readonly bool[] completedRows = new bool[Size];
        readonly bool[] completedColumns = new bool[Size];

        readonly RectTransform[] verticalLines = new RectTransform[Size + 1];
        readonly RectTransform[] horizontalLines = new RectTransform[Size + 1];

        RectTransform board;
        Canvas canvas;
        MinigameAudio audioPlayback;
        float previousScale;
        TextMeshProUGUI instructions;
        Mark stroke;
        int dragButton = -1;
        DragAxis dragAxis;
        Vector2 dragStartPoint;
        Vector2Int dragStartCell;
        Vector2Int dragLastCell;
        bool cleared;

        void Awake()
        {
            if (!silverFont || !completedArtwork || !ReadSolution())
            {
                Debug.LogError("Nonogram requires Silver, completed artwork and a readable 15×15 solution mask.", this);
                enabled = false;
                return;
            }

            canvas = GetComponent<Canvas>();
            audioPlayback = new MinigameAudio(gameObject);
            audioPlayback.PrepareResponsiveEffects(32, cellSound);
            BuildBoard();
            RefreshBoard();
            Debug.Log("Minigame5: 15×15 nonogram ready.", this);
        }

        bool ReadSolution()
        {
            if (!solutionMask || !solutionMask.texture.isReadable)
                return false;

            RectInt rect = new(Vector2Int.RoundToInt(solutionMask.rect.position),
                Vector2Int.RoundToInt(solutionMask.rect.size));
            if (maskOffset.x < 0 || maskOffset.y < 0 ||
                maskOffset.x + rect.width > Size || maskOffset.y + rect.height > Size)
                return false;

            Texture2D texture = solutionMask.texture;
            Color32[] pixels = texture.GetPixels32();
            for (int y = 0; y < rect.height; y++)
            for (int x = 0; x < rect.width; x++)
            {
                // The source texture stores rows bottom-up. The grid starts at the top left.
                int pixel = (rect.yMax - 1 - y) * texture.width + rect.x + x;
                int row = y + maskOffset.y;
                int column = x + maskOffset.x;
                Color32 color = pixels[pixel];
                // The play frame uses #AC3232 to mark a given empty cell.
                bool given = color.a != 0 && color.r == GivenCrossColor.r &&
                    color.g == GivenCrossColor.g && color.b == GivenCrossColor.b;
                givenCrosses[row, column] = given;
                solution[row, column] = color.a != 0 && !given;
            }
            return true;
        }

        void BuildBoard()
        {
            float length = Size * cellSize;
            int rowDepth = 0;
            int columnDepth = 0;
            for (int i = 0; i < Size; i++)
            {
                rows[i] = GetClues(i, true);
                columns[i] = GetClues(i, false);
                rowDepth = Mathf.Max(rowDepth, rows[i].Length);
                columnDepth = Mathf.Max(columnDepth, columns[i].Length);
            }

            const float footer = 32;
            var root = MakeRect(transform, "Puzzle Layout",
                new Vector2(length + rowDepth * cellSize, length + columnDepth * cellSize + footer), Vector2.zero);
            var boardOffset = new Vector2(0, (footer - columnDepth * cellSize) / 2);
            board = MakeRect(root, "Grid", Vector2.one * length, boardOffset);

            for (int row = 0; row < Size; row++)
            for (int column = 0; column < Size; column++)
            {
                var center = new Vector2(CellCenter(column), -CellCenter(row));
                var cell = MakeImage(board, $"Cell {row + 1}, {column + 1}", Vector2.one * cellSize, center, emptyColor);
                var cross = MakeRect(cell.transform, "Cross", Vector2.one * cellSize, Vector2.zero);
                MakeImage(cross, "Stroke", new Vector2(cellSize * .55f, 2), Vector2.zero, crossColor)
                    .rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
                MakeImage(cross, "Stroke", new Vector2(cellSize * .55f, 2), Vector2.zero, crossColor)
                    .rectTransform.localRotation = Quaternion.Euler(0, 0, -45);
                cross.gameObject.SetActive(false);
                cells[row, column] = cell;
                crosses[row, column] = cross;
            }

            for (int i = 0; i <= Size; i++)
            {
                float edge = i * cellSize - length / 2;
                verticalLines[i] = MakeImage(board, $"Vertical Line {i}", Vector2.zero, new Vector2(edge, 0), lineColor).rectTransform;
                horizontalLines[i] = MakeImage(board, $"Horizontal Line {i}", Vector2.zero, new Vector2(0, -edge), lineColor).rectTransform;
            }

            for (int i = 0; i < Size; i++)
            {
                float clueEdge = length / 2 + cellSize * .68f;
                rowLabels[i] = new TextMeshProUGUI[rows[i].Length];
                columnLabels[i] = new TextMeshProUGUI[columns[i].Length];
                for (int j = 0; j < rows[i].Length; j++)
                    rowLabels[i][j] = AddClue(rows[i][j], new Vector2(-clueEdge - (rows[i].Length - 1 - j) * cellSize, -CellCenter(i)));
                for (int j = 0; j < columns[i].Length; j++)
                    columnLabels[i][j] = AddClue(columns[i][j], new Vector2(CellCenter(i), clueEdge + (columns[i].Length - 1 - j) * cellSize));
            }

            instructions = MakeLabel(root, "Controls", new Vector2(root.rect.width, footer),
                new Vector2(0, -root.rect.height / 2 + footer / 2), 21);
            instructions.text = "Left click: Fill    Right click: Cross    R: Reset";
        }

        float CellCenter(int index) => (index + .5f - Size / 2f) * cellSize;

        int[] GetClues(int index, bool isRow, bool usePlayerMarks = false)
        {
            var clues = new List<int>();
            int count = 0;
            for (int i = 0; i < Size; i++)
            {
                int row = isRow ? index : i;
                int column = isRow ? i : index;
                bool filled = usePlayerMarks ? marks[row, column] == Mark.Filled : solution[row, column];
                if (filled)
                {
                    count++;
                }
                else if (count > 0)
                {
                    clues.Add(count);
                    count = 0;
                }
            }
            if (count > 0)
                clues.Add(count);
            if (clues.Count == 0)
                clues.Add(0);
            return clues.ToArray();
        }

        void UpdateLineWidths()
        {
            float scale = canvas.scaleFactor;
            if (scale == previousScale)
                return;

            previousScale = scale;
            // Subpixel rules can disappear entirely in the 320 × 180 Game view.
            float thin = Mathf.Max(thinLine, 1.05f / scale);
            float thick = Mathf.Max(thickLine, thin + 1 / scale);
            float length = Size * cellSize + thick;
            for (int i = 0; i <= Size; i++)
            {
                float width = i % 5 == 0 ? thick : thin;
                verticalLines[i].sizeDelta = new Vector2(width, length);
                horizontalLines[i].sizeDelta = new Vector2(length, width);
            }
        }

        void Update()
        {
            UpdateLineWidths();
            Keyboard keyboard = Keyboard.current;
            if (cleared)
                return;
            if (PuzzleCompletion.ClearPressed)
            {
                ShowCompletedArtwork();
                return;
            }
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
            {
                ResetBoard();
                return;
            }

            Mouse mouse = Mouse.current;
            if (cleared || mouse == null)
                return;

            bool leftPressed = mouse.leftButton.wasPressedThisFrame;
            bool rightPressed = mouse.rightButton.wasPressedThisFrame;
            if (dragButton < 0 && !leftPressed && !rightPressed)
                return;

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(board, mouse.position.ReadValue(), null, out Vector2 point))
            {
                int column = Mathf.FloorToInt((point.x - board.rect.xMin) / cellSize);
                int row = Mathf.FloorToInt((board.rect.yMax - point.y) / cellSize);
                if (dragButton < 0)
                {
                    if (row < 0 || row >= Size || column < 0 || column >= Size)
                        return;

                    Mark chosen = rightPressed ? Mark.Crossed : Mark.Filled;
                    stroke = GetVisibleMark(row, column) == chosen ? Mark.Empty : chosen;
                    dragButton = rightPressed ? 1 : 0;
                    dragAxis = DragAxis.Undecided;
                    dragStartPoint = point;
                    dragLastCell = dragStartCell = new Vector2Int(column, row);
                    audioPlayback.PlayResponsiveEffect(cellSound, cellSoundVolume, dragPitchMin);
                    RenderCells();
                }
                else
                {
                    DragTo(new Vector2Int(Mathf.Clamp(column, 0, Size - 1), Mathf.Clamp(row, 0, Size - 1)), point);
                }
            }

            if ((dragButton == 0 && !mouse.leftButton.isPressed) ||
                (dragButton == 1 && !mouse.rightButton.isPressed))
                CommitDrag();
        }

        void DragTo(Vector2Int cell, Vector2 point)
        {
            if (dragAxis == DragAxis.Undecided)
            {
                if (cell == dragStartCell)
                    return;

                Vector2 displacement = point - dragStartPoint;
                if (cell.y == dragStartCell.y)
                    dragAxis = DragAxis.Horizontal;
                else if (cell.x == dragStartCell.x)
                    dragAxis = DragAxis.Vertical;
                else
                    dragAxis = Mathf.Abs(displacement.x) >= Mathf.Abs(displacement.y)
                        ? DragAxis.Horizontal : DragAxis.Vertical;
            }

            if (dragAxis == DragAxis.Horizontal)
                cell.y = dragStartCell.y;
            else
                cell.x = dragStartCell.x;

            if (cell == dragLastCell)
                return;
            PlayDragGrowth(cell);
            dragLastCell = cell;
            RenderCells();
        }

        void PlayDragGrowth(Vector2Int end)
        {
            int previous = dragAxis == DragAxis.Horizontal
                ? dragLastCell.x - dragStartCell.x : dragLastCell.y - dragStartCell.y;
            int current = dragAxis == DragAxis.Horizontal
                ? end.x - dragStartCell.x : end.y - dragStartCell.y;
            int firstNew = System.Math.Sign(previous) == System.Math.Sign(current) ? Mathf.Abs(previous) + 1 : 1;
            double now = AudioSettings.dspTime;
            for (int distance = firstNew; distance <= Mathf.Abs(current); distance++)
            {
                float pitch = Mathf.Lerp(dragPitchMin, Mathf.Max(dragPitchMin, dragPitchMax), distance / (Size - 1f));
                double scheduledTime = distance == firstNew ? 0 : now + (distance - firstNew) * dragSoundSpacing;
                audioPlayback.PlayResponsiveEffect(cellSound, cellSoundVolume, pitch, scheduledTime: scheduledTime);
            }
        }

        void CommitDrag()
        {
            dragButton = -1;
            for (int row = Mathf.Min(dragStartCell.y, dragLastCell.y); row <= Mathf.Max(dragStartCell.y, dragLastCell.y); row++)
            for (int column = Mathf.Min(dragStartCell.x, dragLastCell.x); column <= Mathf.Max(dragStartCell.x, dragLastCell.x); column++)
                if (!givenCrosses[row, column])
                    marks[row, column] = stroke;
            RefreshBoard();
        }

        void RenderCells()
        {
            int firstRow = Mathf.Min(dragStartCell.y, dragLastCell.y);
            int lastRow = Mathf.Max(dragStartCell.y, dragLastCell.y);
            int firstColumn = Mathf.Min(dragStartCell.x, dragLastCell.x);
            int lastColumn = Mathf.Max(dragStartCell.x, dragLastCell.x);
            for (int row = 0; row < Size; row++)
            for (int column = 0; column < Size; column++)
            {
                bool preview = dragButton >= 0 && !givenCrosses[row, column] && row >= firstRow && row <= lastRow &&
                    column >= firstColumn && column <= lastColumn;
                Mark mark = preview ? stroke : GetVisibleMark(row, column);
                cells[row, column].color = mark == Mark.Filled ? filledColor : emptyColor;
                crosses[row, column].gameObject.SetActive(mark == Mark.Crossed);
            }
        }

        Mark GetVisibleMark(int row, int column)
        {
            if (givenCrosses[row, column])
                return Mark.Crossed;

            Mark mark = marks[row, column];
            // Derived crosses disappear when a line is reopened. Manual crosses remain.
            return mark == Mark.Empty && (completedRows[row] || completedColumns[column]) ? Mark.Crossed : mark;
        }

        void RefreshBoard()
        {
            bool allComplete = true;
            for (int i = 0; i < Size; i++)
            {
                completedRows[i] = rows[i].SequenceEqual(GetClues(i, true, usePlayerMarks: true));
                completedColumns[i] = columns[i].SequenceEqual(GetClues(i, false, usePlayerMarks: true));
                allComplete &= completedRows[i] && completedColumns[i];
            }

            RenderCells();

            for (int i = 0; i < Size; i++)
            {
                RefreshClues(i, true, rows[i], rowLabels[i], completedRows[i]);
                RefreshClues(i, false, columns[i], columnLabels[i], completedColumns[i]);
            }

            if (allComplete)
                ShowCompletedArtwork();
        }

        void RefreshClues(int index, bool isRow, int[] clues, TextMeshProUGUI[] labels, bool lineComplete)
        {
            foreach (var label in labels)
                label.color = lineComplete ? completedClueColor : Color.white;
            if (lineComplete)
                return;

            int filled = 0;
            int crossed = 0;
            for (int offset = 0; offset < Size; offset++)
            {
                Mark mark = LineMark(index, offset, isRow);
                if (mark == Mark.Filled)
                    filled |= 1 << offset;
                else if (mark == Mark.Crossed)
                    crossed |= 1 << offset;
            }

            for (int start = 0; start < Size; start++)
            {
                if ((filled & (1 << start)) == 0)
                    continue;

                int end = start + 1;
                while (end < Size && (filled & (1 << end)) != 0)
                    end++;

                bool closedBefore = start == 0 || (crossed & (1 << (start - 1))) != 0;
                bool closedAfter = end == Size || (crossed & (1 << end)) != 0;
                if (closedBefore && closedAfter)
                {
                    int length = end - start;
                    int candidates = 0;
                    for (int clue = 0; clue < clues.Length; clue++)
                        if (clues[clue] == length)
                            candidates |= 1 << clue;

                    // Repeated lengths need positional evidence. Keep the number white if
                    // the sealed group can belong to more than one clue in a legal line.
                    if ((candidates & (candidates - 1)) != 0)
                        candidates = FindRunClues(clues, 0, 0, filled, crossed, start, 0);

                    if (candidates != 0 && (candidates & (candidates - 1)) == 0)
                    {
                        for (int clue = 0; clue < clues.Length; clue++)
                            if (candidates == (1 << clue))
                                labels[clue].color = completedClueColor;
                    }
                }
                start = end - 1;
            }
        }

        static int FindRunClues(int[] clues, int clue, int cursor, int filled, int crossed, int runStart, int match)
        {
            if (clue == clues.Length)
                return filled == 0 ? match : 0;

            int possible = 0;
            int length = clues[clue];
            for (int start = cursor; start + length <= Size; start++)
            {
                int before = (1 << start) - 1;
                if ((filled & before) != 0)
                    break;

                int run = ((1 << length) - 1) << start;
                int end = start + length;
                if ((crossed & run) != 0 || (filled & (1 << end)) != 0)
                    continue;

                possible |= FindRunClues(clues, clue + 1, end + 1, filled & ~run, crossed,
                    runStart, start == runStart ? 1 << clue : match);
            }
            return possible;
        }

        Mark LineMark(int index, int offset, bool isRow)
        {
            return isRow ? GetVisibleMark(index, offset) : GetVisibleMark(offset, index);
        }

        void ShowCompletedArtwork()
        {
            cleared = true;
            dragButton = -1;
            audioPlayback.StopTransientEffects();
            completion.Show(completedArtwork);
            canvas.enabled = false;
            Debug.Log("Minigame5: nonogram solved.", this);
        }

        void ResetBoard()
        {
            cleared = false;
            dragButton = -1;
            instructions.text = "Left click: Fill    Right click: Cross    R: Reset";
            System.Array.Clear(marks, 0, marks.Length);
            RefreshBoard();
        }

        TextMeshProUGUI AddClue(int number, Vector2 position)
        {
            var label = MakeLabel(board, "Clue", Vector2.one * cellSize, position, cellSize);
            label.text = number.ToString();
            return label;
        }

        TextMeshProUGUI MakeLabel(Transform parent, string objectName, Vector2 size, Vector2 position, float fontSize)
        {
            var label = MakeRect(parent, objectName, size, position).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = silverFont;
            label.fontSize = fontSize;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            return label;
        }

        static UnityEngine.UI.Image MakeImage(Transform parent, string objectName, Vector2 size, Vector2 position, Color color)
        {
            var image = MakeRect(parent, objectName, size, position).gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static RectTransform MakeRect(Transform parent, string objectName, Vector2 size, Vector2 position)
        {
            var rect = (RectTransform)new GameObject(objectName, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }
    }
}
