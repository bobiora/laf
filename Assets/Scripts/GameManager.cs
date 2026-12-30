using System;
using System.Collections;
using UnityEngine;
using System.Collections.Generic;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    public GameObject linePrefab;

    // Per-player colors are configured in the inspector and fed into the IPlayer
    // instances constructed in Awake.
    [SerializeField] private Color player1Color = new Color(0.839f, 0.271f, 0.271f);
    [SerializeField] private Color player2Color = new Color(0.180f, 0.620f, 0.357f);

    // Editor-tunable scoring (points + display names per shape type). Assign a
    // ShapeScoringConfig asset here to tune balance without editing code. If left empty
    // it is loaded from Resources/ShapeScoringConfig; if that is missing too, built-in
    // defaults are used (see ResolveScoringConfig / ShapeScoringConfig.Default*).
    [SerializeField] private ShapeScoringConfig scoringConfig;

    // Optional "+N" score popup shown at the center of a scorable shape when it is closed
    // (position/animation tuned in Resources/ScorePopupConfig). Assign the ScorePopupUI object
    // from the Game scene here. Left empty, scoring still works — the popup is simply skipped.
    [SerializeField] private ScorePopupUI scorePopup;

    // Player abstraction: index 0 = player 1, index 1 = player 2.
    private IPlayer[] players = new IPlayer[2];
    private int[] scores = new int[2];
    private int currentPlayerIndex = 0; // 0 or 1

    private IPlayer CurrentPlayer => players[currentPlayerIndex];
    private Color CurrentColor => CurrentPlayer.Color;

    // Read-only match state for the UI (BottomHud), thin delegates over the arrays.
    public int currentPlayer => currentPlayerIndex + 1; // 1 or 2
    public int player1Score => scores[0];
    public int player2Score => scores[1];
    public int MoveCount => edges.Count; // committed lines so far

    // Per-player UI data; id is 1 or 2.
    public string GetPlayerName(int id) => players[id - 1].DisplayName;
    public Color GetPlayerColor(int id) => players[id - 1].Color;
    public Sprite GetPlayerIcon(int id) => players[id - 1].Icon;

    // Who makes the first move (id is 1 or 2). Set by FirstPlayerToss before the match starts;
    // ignored once a line has been drawn.
    public void SetFirstPlayer(int id)
    {
        if (MoveCount > 0 || isGameOver) return;
        currentPlayerIndex = id - 1;
    }

    // True until the coin toss has decided who starts; the HUD shows no active player meanwhile.
    public bool IsFirstPlayerPending { get; set; }

    // ---- Hooks for the tutorial and the rule hints ----
    public enum RejectReason { NotAdjacent, EdgeExists, Crossing, InClaimed, NotAllowed }

    // A line was drawn; true if it closed at least one scoring shape.
    public event Action<bool> LineCommitted;
    public event Action<RejectReason> MoveRejected;
    // A line closed a region that is not a scoring shape (trapezoid, too large, ...).
    public event Action UnscoredShapeClosed;

    // Optional extra restriction on top of the rules (the tutorial allows one move per step).
    public Func<PointClick, PointClick, bool> MoveFilter;

    public GameOverUI gameOverUI;
    public bool isGameOver = false;

    [Tooltip("Pause between the end of the last score coin and the game-over screen, so the " +
             "last closed shape can be seen.")]
    [SerializeField, Min(0f)] private float gameOverDelay = 0.9f;
    // Safety cap: a very slow popup config must not hold back the end screen forever.
    private const float MaxPopupWaitSeconds = 4f;

    // Enable verbose console logs for the "any legal moves left?" check and face
    // diagnostics. OPT-IN (default false for shipping). When on, logging is kept O(1)
    // summaries per move — never O(all pairs) — so it does not flood the console or hitch
    // on large (10x10) boards. Keep this flag: it is the diagnostic infrastructure.
    public bool debugEndGame = false;

    private PointClick firstPoint = null;
    private List<GameObject> allLines = new List<GameObject>();

    // Frame in which a click was already handled. One physical click = one frame,
    // so OnPointClicked does not run multiple times per frame (several
    // PointClick.Update may dispatch the same click — see Bug 2).
    private int lastClickFrame = -1;

    // All edges: a point pair is one line
    private List<(PointClick, PointClick)> edges = new List<(PointClick, PointClick)>();

    // ---- Board query caches (perf: never scan the scene per move / per frame) ----
    // The dot grid is static once generated, so we cache it once and index it.
    private PointClick[] cachedPoints;                              // all board dots
    private Dictionary<(int, int), PointClick> gridLookup;          // (gridX,gridY) -> dot
    // O(1) "does this edge already exist" — keyed by the sorted grid-coord pair (each
    // (x,y) maps to exactly one dot, so coord keys are equivalent to point identity).
    private readonly HashSet<(int, int, int, int)> edgeSet = new HashSet<(int, int, int, int)>();
    // Incident-edge adjacency for O(deg) neighbor lookups (face tracing hot path).
    private readonly Dictionary<PointClick, List<PointClick>> adjacency = new Dictionary<PointClick, List<PointClick>>();
    // 8-neighbour grid offsets, reused by the legal-move scan and adjacency queries.
    private static readonly (int, int)[] NeighborOffsets =
    {
        (1, 0), (-1, 0), (0, 1), (0, -1),
        (1, 1), (1, -1), (-1, 1), (-1, -1)
    };
    // Fast-path for end-game detection: a move known to be legal last time. It is
    // re-validated cheaply before every full scan; while it stays legal we skip the scan.
    private PointClick cachedLegalA, cachedLegalB;

    // Closed shapes already filled (avoid scoring twice)
    private List<List<PointClick>> closedShapes = new List<List<PointClick>>();

    // Claimed (filled) regions — lines cannot pass through them.
    public class ClaimedRegion
    {
        public List<PointClick> boundaryPoints;   // perimeter order
        public List<Vector2> boundaryWorld;       // same vertices in world space
        public List<Vector2> boundaryGrid;        // same vertices in GRID coords (integer-valued)
        public int owner;                          // 1 or 2
        public GameObject visual;
    }
    private List<ClaimedRegion> claimedRegions = new List<ClaimedRegion>();

    void Awake()
    {
        Instance = this;

        // Construct the two human players. Colors come from the inspector fields.
        players[0] = new HumanPlayer(1, player1Color);
        players[1] = new HumanPlayer(2, player2Color);
        // TODO: AIPlayer — to add a computer opponent, replace one slot with
        //       new AIPlayer(id, color, ...) implementing IPlayer. No other GameManager
        //       change is required for turn/score/color handling.

        // Own the input state machine. Attaching it here means no manual scene wiring
        // is required — PointClick no longer reads input itself.
        if (GetComponent<InputController>() == null)
            gameObject.AddComponent<InputController>();

        // Haptic feedback (line/shape vibration). Auto-added with default durations so it
        // works without wiring; add HapticFeedback to this GameObject in the scene to make
        // its millisecond durations editable in the inspector.
        if (HapticFeedback.Instance == null && GetComponent<HapticFeedback>() == null)
            gameObject.AddComponent<HapticFeedback>();
    }

    void Start()
    {
        EnsurePreviewLine();
        if (debugEndGame) RunSegmentSelfTest();
    }

    // Resolves the scoring config with a graceful fallback chain so scoring always works:
    //   inspector-assigned asset  ->  Resources/ShapeScoringConfig  ->  built-in defaults.
    // The lookup result is cached in the field so Resources.Load runs at most once.
    private ShapeScoringConfig ResolveScoringConfig()
    {
        if (scoringConfig == null)
            scoringConfig = Resources.Load<ShapeScoringConfig>("ShapeScoringConfig");
        return scoringConfig;
    }

    // ============================================================================
    //  BOARD CACHE / INDEX  (perf: scan the scene ONCE, then use O(1) lookups)
    // ============================================================================

    // Populates the point cache and grid lookup exactly once. The grid is generated by
    // BoardGenerator.Start before any input can arrive, so lazy init on first use is safe.
    void EnsureBoardCached()
    {
        if (cachedPoints != null) return;
        cachedPoints = FindObjectsByType<PointClick>(FindObjectsSortMode.None);
        gridLookup = new Dictionary<(int, int), PointClick>(cachedPoints.Length);
        foreach (var p in cachedPoints)
            gridLookup[(p.gridX, p.gridY)] = p;
    }

    // All board dots (cached). Used instead of FindObjectsByType across the move pipeline.
    public PointClick[] BoardPoints
    {
        get { EnsureBoardCached(); return cachedPoints; }
    }

    // The dot at (x,y), or null if off-grid.
    public PointClick PointAt(int x, int y)
    {
        EnsureBoardCached();
        return gridLookup.TryGetValue((x, y), out var p) ? p : null;
    }

    // Normalized coordinate key for an undirected edge (sorted so a-b == b-a).
    static (int, int, int, int) EdgeKey(PointClick a, PointClick b)
    {
        int ax = a.gridX, ay = a.gridY, bx = b.gridX, by = b.gridY;
        bool aFirst = ax < bx || (ax == bx && ay <= by);
        return aFirst ? (ax, ay, bx, by) : (bx, by, ax, ay);
    }

    // Records a new edge into the fast-lookup structures (edge set + adjacency).
    void RegisterEdge(PointClick a, PointClick b)
    {
        edgeSet.Add(EdgeKey(a, b));
        AddAdjacency(a, b);
        AddAdjacency(b, a);
    }

    void AddAdjacency(PointClick from, PointClick to)
    {
        if (!adjacency.TryGetValue(from, out var list))
        {
            list = new List<PointClick>(8);
            adjacency[from] = list;
        }
        if (!list.Contains(to)) list.Add(to);
    }

    // ============================================================================
    //  INPUT / PREVIEW SUPPORT  (used by InputController for swipe drawing)
    // ============================================================================

    // Cached main camera for screen<->world conversions.
    private Camera cam;
    private Camera Cam
    {
        get
        {
            if (cam == null) cam = Camera.main;
            return cam;
        }
    }

    // Reused semi-transparent preview line shown while swiping. Instantiated once from
    // linePrefab, rendered above regular lines (0) but below points (10).
    private LineRenderer previewLine;
    public LineRenderer PreviewLine => previewLine;
    private const int PreviewSortingOrder = 5;

    void EnsurePreviewLine()
    {
        if (previewLine != null) return;
        if (linePrefab == null) return;

        GameObject obj = Instantiate(linePrefab);
        obj.name = "PreviewLine";
        previewLine = obj.GetComponent<LineRenderer>();
        previewLine.positionCount = 2;
        previewLine.sortingOrder = PreviewSortingOrder;
        obj.SetActive(false); // hidden until a swipe begins
    }

    // Converts a screen position to a world position on the board plane (z = 0).
    public Vector3 ScreenToWorld(Vector2 screenPos)
    {
        Vector3 w = Cam.ScreenToWorldPoint(screenPos);
        w.z = 0f;
        return w;
    }

    // Returns the point whose collider is under the given screen position, choosing the
    // nearest center when several oversized colliders overlap. Null if none.
    public PointClick GetPointAtScreenPos(Vector2 screenPos)
    {
        Vector2 world = ScreenToWorld(screenPos);
        Collider2D[] hits = Physics2D.OverlapPointAll(world);
        PointClick best = null;
        float bestSq = float.MaxValue;
        foreach (var h in hits)
        {
            PointClick pc = h.GetComponent<PointClick>();
            if (pc == null) continue;
            float d = ((Vector2)pc.transform.position - world).sqrMagnitude;
            if (d < bestSq) { bestSq = d; best = pc; }
        }
        return best;
    }

    // Enables the preview line (called when a swipe begins).
    public void ShowPreview()
    {
        EnsurePreviewLine();
        if (previewLine != null) previewLine.gameObject.SetActive(true);
    }

    // Disables the preview line (called on commit/cancel/game-over).
    public void HidePreview()
    {
        if (previewLine != null) previewLine.gameObject.SetActive(false);
    }

    // Updates the preview line endpoints and opacity. 'snapped' = endpoint locked onto a
    // valid target (more solid), otherwise it follows the raw cursor (more transparent).
    public void UpdatePreview(Vector3 from, Vector3 to, bool snapped)
    {
        EnsurePreviewLine();
        if (previewLine == null) return;

        Color c = GetCurrentColor();
        c.a = snapped ? 0.9f : 0.5f;
        previewLine.startColor = c;
        previewLine.endColor = c;
        previewLine.SetPosition(0, from);
        previewLine.SetPosition(1, to);
    }

    void RunSegmentSelfTest()
    {
        // 1) Diagonals (0,0)-(1,1) and (0,1)-(1,0) MUST intersect.
        bool t1 = SegmentsIntersect(new Vector2(0, 0), new Vector2(1, 1),
                                    new Vector2(0, 1), new Vector2(1, 0));
        Debug.Log($"[SelfTest] diagonal X-cross: {(t1 ? "PASS" : "FAIL")} (expected true)");

        // 2) Adjacent horizontals (0,0)-(1,0) and (1,0)-(2,0) — shared vertex, NOT intersection.
        bool t2 = SegmentsIntersect(new Vector2(0, 0), new Vector2(1, 0),
                                    new Vector2(1, 0), new Vector2(2, 0));
        Debug.Log($"[SelfTest] shared vertex: {(!t2 ? "PASS" : "FAIL")} (expected false)");

        // 3) Parallel non-adjacent (0,0)-(1,0) and (0,1)-(1,1) — do not intersect.
        bool t3 = SegmentsIntersect(new Vector2(0, 0), new Vector2(1, 0),
                                    new Vector2(0, 1), new Vector2(1, 1));
        Debug.Log($"[SelfTest] parallel separate: {(!t3 ? "PASS" : "FAIL")} (expected false)");
    }

    // Tap-tap entry point. Kept as a thin wrapper over the shared validation/commit
    // helpers so both tap-tap and swipe follow the exact same rules. The swipe input
    // path (InputController) calls TryCommitLine directly.
    //
    // Move validation order is strict (early exits). Adjacency is checked FIRST,
    // before draw/face detection/scoring — so a long line through an intermediate
    // grid point (e.g. (0,2)-(2,0) through (1,1)) cannot be added.
    public void OnPointClicked(PointClick point)
    {
        if (isGameOver) return;

        // Bug 2: at most one click processed per frame.
        if (Time.frameCount == lastClickFrame) return;
        lastClickFrame = Time.frameCount;

        // (a) first click — select a point.
        if (firstPoint == null)
        {
            firstPoint = point;
            point.SetSelected(true, GetCurrentColor());
            return;
        }

        // (b) second click on the same point — clear selection.
        if (firstPoint == point)
        {
            point.SetSelected(false, Color.white);
            firstPoint = null;
            return;
        }

        // (c)–(g) second click on a different point — validate + commit via shared path.
        // On both success and rejection the selection is cleared (start fresh next time).
        PointClick origin = firstPoint;
        firstPoint.SetSelected(false, Color.white);
        firstPoint = null;
        TryCommitLine(origin, point);
    }

    // Shared legality test (identical rules for tap-tap and swipe). Order matters —
    // adjacency first, then edge-exists, crossing, claimed-area — see LogRejection.
    public bool IsLegalMove(PointClick a, PointClick b)
    {
        if (a == null || b == null || a == b) return false;
        if (!AreAdjacent(a, b)) return false;
        if (EdgeExists(a, b)) return false;
        if (WouldCrossExistingEdge(a, b)) return false;
        if (IsInsideAnyClaimedArea(a, b)) return false;
        return true;
    }

    // Legal by the rules AND accepted by the current MoveFilter. Input uses this one.
    public bool CanPlay(PointClick a, PointClick b)
    {
        return IsLegalMove(a, b) && (MoveFilter == null || MoveFilter(a, b));
    }

    // Draws a ready-made line without scoring it or passing the turn (tutorial setup).
    public void SeedLine(PointClick a, PointClick b, Color color)
    {
        if (!IsLegalMove(a, b)) return;
        DrawLine(a, b, color);
        edges.Add((a, b));
        RegisterEdge(a, b);
    }

    RejectReason GetRejectReason(PointClick a, PointClick b)
    {
        if (!AreAdjacent(a, b)) return RejectReason.NotAdjacent;
        if (EdgeExists(a, b)) return RejectReason.EdgeExists;
        if (WouldCrossExistingEdge(a, b)) return RejectReason.Crossing;
        if (IsInsideAnyClaimedArea(a, b)) return RejectReason.InClaimed;
        return RejectReason.NotAllowed;
    }

    // Logs the specific rejection reason, preserving the original [Reject:*] prefixes.
    // Called only when IsLegalMove returned false.
    void LogRejection(PointClick a, PointClick b)
    {
        if (!AreAdjacent(a, b))
            Debug.Log($"[Reject:NotAdjacent] Points are not adjacent: ({a.gridX},{a.gridY})-({b.gridX},{b.gridY})");
        else if (EdgeExists(a, b))
            Debug.Log($"[Reject:EdgeExists] Line already exists: ({a.gridX},{a.gridY})-({b.gridX},{b.gridY})");
        else if (WouldCrossExistingEdge(a, b))
            Debug.Log($"[Reject:Crossing] Line crosses another: ({a.gridX},{a.gridY})-({b.gridX},{b.gridY})");
        else if (IsInsideAnyClaimedArea(a, b))
            Debug.Log($"[Reject:InClaimed] Line passes through claimed area: ({a.gridX},{a.gridY})-({b.gridX},{b.gridY})");
    }

    // Validates a→b and, if legal, commits it (draw, face detection, scoring, turn
    // switch, end-game check). Returns true if a line was committed. On rejection logs
    // the matching [Reject:*] message and returns false without changing turn/score.
    // Used by both the tap-tap wrapper and the swipe input path.
    public bool TryCommitLine(PointClick a, PointClick b)
    {
        if (isGameOver) return false;

        if (a == null || b == null || a == b) return false;

        if (!CanPlay(a, b))
        {
            LogRejection(a, b);
            MoveRejected?.Invoke(GetRejectReason(a, b));
            if (debugEndGame) DumpMoveDiagnostics(a, b); // focused, only on an actual reject
            return false;
        }

        CommitLine(a, b);
        return true;
    }

    // Focused, opt-in (debugEndGame) diagnostic for ONE rejected pair. Fires only when a
    // move was actually rejected — never across all 4950 pairs — so it can't flood. Prints
    // exactly why the pair failed: adjacency, edge-exists, every existing edge the crossing
    // test flags (with grid + world endpoints), and every claimed region whose samples fall
    // inside (and whether those samples merely sit on a border). Use it to tell a real rule
    // rejection apart from an input miss (an input miss produces NO [Reject:*] at all).
    public void DumpMoveDiagnostics(PointClick a, PointClick b)
    {
        Debug.Log($"[MoveDiag] pair ({a.gridX},{a.gridY})-({b.gridX},{b.gridY}): " +
                  $"adjacent={AreAdjacent(a, b)}, edgeExists={EdgeExists(a, b)}");

        // Crossing detail: which existing edges does the grid test report as crossings?
        int crossings = 0;
        foreach (var e in edges)
        {
            PointClick c = e.Item1, d = e.Item2;
            if (c == a || c == b || d == a || d == b) continue;
            if (SegmentsCrossGrid(a.gridX, a.gridY, b.gridX, b.gridY,
                                  c.gridX, c.gridY, d.gridX, d.gridY))
            {
                crossings++;
                Debug.Log($"[MoveDiag]   crosses existing edge grid ({c.gridX},{c.gridY})-({d.gridX},{d.gridY}) " +
                          $"world {(Vector2)c.transform.position}-{(Vector2)d.transform.position}");
            }
        }
        if (crossings == 0) Debug.Log("[MoveDiag]   no crossing edges");

        // Claimed-area detail: which regions swallow a sample, and is it a border graze?
        Vector2 ga = new Vector2(a.gridX, a.gridY);
        Vector2 gb = new Vector2(b.gridX, b.gridY);
        float[] ts = { 0.25f, 0.5f, 0.75f };
        int hits = 0;
        foreach (var region in claimedRegions)
        {
            bool onBorderEdge = IsEdgeOnBorder(a, b, region);
            foreach (float t in ts)
            {
                Vector2 s = Vector2.Lerp(ga, gb, t);
                bool border = IsPointOnPolygonBorder(s, region.boundaryGrid);
                bool inside = PolygonFill.PointInPolygon(s, region.boundaryGrid);
                if (inside && !border && !onBorderEdge)
                {
                    hits++;
                    Debug.Log($"[MoveDiag]   sample t={t} inside claimed region owner={region.owner} " +
                              $"{FormatFace(region.boundaryPoints)} (onBorder={border}, edgeIsBorderSide={onBorderEdge})");
                }
            }
        }
        if (hits == 0) Debug.Log("[MoveDiag]   not inside any claimed region");
    }

    // Cancels any pending tap-tap selection (used when a swipe takes over).
    public void CancelSelection()
    {
        if (firstPoint != null)
        {
            firstPoint.SetSelected(false, Color.white);
            firstPoint = null;
        }
    }

    // Legal move — draw edge, find new faces, award points. Caller must have already
    // validated via IsLegalMove/TryCommitLine.
    void CommitLine(PointClick a, PointClick b)
    {
        DrawLine(a, b, GetCurrentColor());
        edges.Add((a, b));
        RegisterEdge(a, b);

        // One line closes only NEW minimal faces of the planar graph
        // (at most two — one on each side of the edge). No composite cycles.
        List<List<PointClick>> awarded = FindAllNewClosedShapes(a, b);
        bool gotShape = false;
        foreach (var shape in awarded)
        {
            // A shape has at most 3–4 boundary points. Count ALL points on the face
            // boundary (shape.Count — before collinear simplification). If more than 4 —
            // a "large" shape stretched through intermediate grid points (e.g. a right
            // triangle with a 2-cell side through the middle point). Do NOT fill or score,
            // even if collinear simplification would reduce it to a triangle/quadrilateral.
            if (shape.Count > 4)
            {
                if (debugEndGame) Debug.Log($"[Face] too many dots ({shape.Count}), ignoring: {FormatFace(shape)}");
                continue;
            }

            // Shape is NOT complete if a free grid point lies strictly inside it.
            // E.g. diamond (1,1)-(2,2)-(1,3)-(0,2) with √2 side encloses center (1,2):
            // not a minimal game shape but an "unfinished" region that must be split by
            // connecting the inner point to vertices. Do not fill or score — like Unknown,
            // leave it splittable into valid shapes.
            if (EnclosesGridPoint(shape))
            {
                if (debugEndGame) Debug.Log($"[Face] encloses a free grid point, unfinished, ignoring: {FormatFace(shape)}");
                continue;
            }

            ShapeRecognizer.ShapeType type = ShapeRecognizer.Recognize(shape);

            // Fill and score ONLY shapes from the list:
            //   right/acute triangle, square, parallelogram.
            // Any other closed region (Unknown: trapezoid, etc.) is NOT a shape:
            // do not fill, score, or mark closed so it can still be split into valid shapes.
            if (type == ShapeRecognizer.ShapeType.Unknown)
            {
                if (debugEndGame) Debug.Log($"[Face] not a scorable figure, ignoring: {FormatFace(shape)}");
                continue;
            }

            // Idempotency: even if a face arrives twice, we won't score it again
            // (it is added to closedShapes immediately below).
            if (ShapeAlreadyClosed(shape))
            {
                if (debugEndGame) Debug.Log($"[Face] face already awarded this move, skipping: {FormatFace(shape)}");
                continue;
            }
            closedShapes.Add(shape);
            gotShape = true;

            // Points and display name come from the editor-tunable config (with a
            // built-in default fallback), not from hardcoded values.
            ShapeScoringConfig cfg = ResolveScoringConfig();
            int pts = cfg != null ? cfg.GetPoints(type) : ShapeScoringConfig.DefaultPoints(type);
            string name = cfg != null ? cfg.GetName(type) : ShapeScoringConfig.DefaultName(type);

            AddScore(pts);

            // Big "+N" popup that pops out of the CENTER of the shape just closed, tinted
            // with the scoring player's color (the turn hasn't switched yet, so
            // GetCurrentColor() is correct). One call per scored shape; the popup folds them
            // together if a single move closes two figures.
            if (scorePopup != null)
                scorePopup.Show(pts, GetCurrentColor(), ShapeWorldCenter(shape));

            if (debugEndGame)
            {
                Debug.Log($"[Face] new bounded face found: {FormatFace(shape)}, signed area = {SignedAreaGrid(shape):0.###}, classified as {name}, +{pts}");
                Debug.Log($"Player {currentPlayer} built {name} ({shape.Count} vertices)! +{pts} points");
            }

            ClaimRegion(shape);
        }

        // Haptic feedback: a longer buzz when a figure was created, otherwise a short
        // buzz confirming the line reached and connected to another point. Only one fires
        // per move — the shape buzz "wins" so the player never feels a double vibration.
        if (HapticFeedback.Instance != null)
        {
            if (gotShape) HapticFeedback.Instance.VibrateShapeCreated();
            else HapticFeedback.Instance.VibrateLineConnected();
        }

        // If the player closed at least one shape — same player moves again.
        if (!gotShape)
            SwitchPlayer();

        LineCommitted?.Invoke(gotShape);
        if (!gotShape && awarded.Count > 0) UnscoredShapeClosed?.Invoke();

        if (debugEndGame) DiagnoseBoard();

        if (!isGameOver && !AnyLegalMoveRemains())
        {
            Debug.Log("No legal moves remain — game over.");
            EndGame();
        }
    }

    // Check whether any legal move remains.
    // Legal <=> points adjacent (8 directions) AND edge not drawn AND it does not
    // cross existing edges (shared vertex is not an intersection).
    //
    // Self-test (mental sanity check):
    //   3x3 grid, all 12 orthogonal edges drawn.
    //     -> Diagonals free and none drawn yet, so moves remain (YES).
    //   Plus all diagonals of the 4 corner cells
    //   ((0,0)-(1,1),(1,0)-(0,1),(1,0)-(2,1),(2,0)-(1,1),(0,1)-(1,2),(1,1)-(0,2),
    //    (1,1)-(2,2),(2,1)-(1,2)) — each cell has both diagonals crossing,
    //     so the second diagonal per cell cannot be added without intersection;
    //     no free adjacent pairs remain -> AnyLegalMoveRemains() = false.
    // Perf: this runs after EVERY committed line (and a chain of closed shapes runs it
    // many times in a row). Two changes keep it cheap on a 10x10 board:
    //   1) Fast-path: re-validate the last known legal move first. While one legal move
    //      still exists — the overwhelmingly common case mid-game — we return immediately
    //      without any scan.
    //   2) When a scan is needed, iterate each dot against only its 8 GRID neighbours
    //      (O(points) candidate pairs), not all O(points^2) pairs, and stop at the first
    //      legal move. Logging is a single O(1) summary, never per pair, so it can't flood.
    bool AnyLegalMoveRemains()
    {
        // 1) Fast-path: is the previously found legal move still legal?
        if (cachedLegalA != null && cachedLegalB != null && IsLegalMove(cachedLegalA, cachedLegalB))
            return true;

        // 2) Bounded scan: only real adjacent grid pairs, first legal wins.
        EnsureBoardCached();
        foreach (PointClick a in cachedPoints)
        {
            foreach (var (dx, dy) in NeighborOffsets)
            {
                PointClick b = PointAt(a.gridX + dx, a.gridY + dy);
                if (b == null) continue;
                // Visit each undirected pair once.
                if (a.gridX > b.gridX || (a.gridX == b.gridX && a.gridY > b.gridY)) continue;

                if (EdgeExists(a, b)) continue;
                if (WouldCrossExistingEdge(a, b)) continue;
                if (IsInsideAnyClaimedArea(a, b)) continue;

                cachedLegalA = a;
                cachedLegalB = b;
                if (debugEndGame) Debug.Log($"[EndGameCheck] legal move exists, e.g. ({a.gridX},{a.gridY})-({b.gridX},{b.gridY})");
                return true;
            }
        }

        cachedLegalA = cachedLegalB = null;
        if (debugEndGame) Debug.Log("[EndGameCheck] no legal moves found");
        return false;
    }

    // Opt-in board diagnostic (debugEndGame only). Bounded to real adjacent grid pairs
    // (O(points), not O(points^2)) and it only logs a compact SUMMARY plus at most a few
    // example legal/blocked pairs — so it can't flood the console or hitch on a 10x10 board.
    // It no longer re-runs AnyLegalMoveRemains (that was a redundant full scan per move).
    const int DiagMaxExamples = 5;
    void DiagnoseBoard()
    {
        EnsureBoardCached();
        int adjacentUnconnected = 0;
        int legalCount = 0;
        int examplesLogged = 0;

        foreach (PointClick a in cachedPoints)
        {
            foreach (var (dx, dy) in NeighborOffsets)
            {
                PointClick b = PointAt(a.gridX + dx, a.gridY + dy);
                if (b == null) continue;
                if (a.gridX > b.gridX || (a.gridX == b.gridX && a.gridY > b.gridY)) continue; // each pair once
                if (EdgeExists(a, b)) continue;

                adjacentUnconnected++;
                bool blockedByEdge = WouldCrossExistingEdge(a, b);
                bool blockedByArea = !blockedByEdge && IsInsideAnyClaimedArea(a, b);
                if (!blockedByEdge && !blockedByArea) legalCount++;

                if (examplesLogged < DiagMaxExamples)
                {
                    string status = blockedByEdge ? "blocked by edge"
                                  : blockedByArea ? "blocked by claimed area"
                                  : "LEGAL";
                    Debug.Log($"[Diag] ({a.gridX},{a.gridY})-({b.gridX},{b.gridY}) {status}");
                    examplesLogged++;
                }
            }
        }

        Debug.Log($"[Diag] edges={edges.Count}, points={cachedPoints.Length}, " +
                  $"adjacent unconnected={adjacentUnconnected}, legal moves={legalCount}");
    }

    public bool AreAdjacent(PointClick a, PointClick b)
    {
        return Mathf.Max(Mathf.Abs(a.gridX - b.gridX), Mathf.Abs(a.gridY - b.gridY)) == 1
            && !(a.gridX == b.gridX && a.gridY == b.gridY);
    }

    // Returns existing board points that are 8-directionally adjacent to 'origin'.
    // Used by the swipe input every drag frame — resolved via the O(1) grid lookup so it
    // never scans the scene (FindObjectsByType per frame was a real cost on 10x10).
    public List<PointClick> GetAdjacentPoints(PointClick origin)
    {
        List<PointClick> result = new List<PointClick>(8);
        if (origin == null) return result;

        foreach (var (dx, dy) in NeighborOffsets)
        {
            PointClick pc = PointAt(origin.gridX + dx, origin.gridY + dy);
            if (pc != null) result.Add(pc);
        }
        return result;
    }

    bool WouldCrossExistingEdge(PointClick a, PointClick b) => EdgeCrossesExisting(a, b);

    // Does the candidate edge (a,b) cross any existing edge? Computed in GRID (integer)
    // coordinates with EXACT arithmetic — no world positions, no epsilon. On a dense 10x10
    // board the world-space float test could false-positive (a near-miss classified as a
    // crossing after the camera zooms out), producing a spurious [Reject:Crossing] on an
    // open diagonal. Grid geometry removes that entirely: two unit edges cross iff their
    // integer segments properly intersect, and a shared endpoint is never a crossing.
    bool EdgeCrossesExisting(PointClick a, PointClick b)
    {
        foreach (var e in edges)
        {
            PointClick c = e.Item1, d = e.Item2;
            // Shared endpoint (by grid identity) is not a crossing.
            if (c == a || c == b || d == a || d == b) continue;
            if (SegmentsCrossGrid(a.gridX, a.gridY, b.gridX, b.gridY,
                                  c.gridX, c.gridY, d.gridX, d.gridY))
                return true;
        }
        return false;
    }

    // Exact integer segment-crossing test on grid coordinates. Returns true only for a
    // PROPER crossing or a genuine collinear overlap; a shared endpoint has already been
    // excluded by the caller. All math is exact (long), so there is no epsilon tuning and
    // no float false-positive.
    static bool SegmentsCrossGrid(int ax, int ay, int bx, int by,
                                  int cx, int cy, int dx, int dy)
    {
        int d1 = OrientGrid(cx, cy, dx, dy, ax, ay);
        int d2 = OrientGrid(cx, cy, dx, dy, bx, by);
        int d3 = OrientGrid(ax, ay, bx, by, cx, cy);
        int d4 = OrientGrid(ax, ay, bx, by, dx, dy);

        // Proper crossing: a,b on opposite sides of cd AND c,d on opposite sides of ab.
        if (d1 != d2 && d3 != d4) return true;

        // Collinear overlap (a point of one segment lies on the other).
        if (d1 == 0 && OnSegGrid(cx, cy, dx, dy, ax, ay)) return true;
        if (d2 == 0 && OnSegGrid(cx, cy, dx, dy, bx, by)) return true;
        if (d3 == 0 && OnSegGrid(ax, ay, bx, by, cx, cy)) return true;
        if (d4 == 0 && OnSegGrid(ax, ay, bx, by, dx, dy)) return true;

        return false;
    }

    // Sign of the cross product (o->a) x (o->b): +1 CCW, -1 CW, 0 collinear. Exact.
    static int OrientGrid(int ox, int oy, int ax, int ay, int bx, int by)
    {
        long val = (long)(ax - ox) * (by - oy) - (long)(ay - oy) * (bx - ox);
        return val > 0 ? 1 : (val < 0 ? -1 : 0);
    }

    // Is point p (assumed collinear with segment [a,b]) within that segment's bounding box?
    static bool OnSegGrid(int ax, int ay, int bx, int by, int px, int py)
    {
        return px >= Mathf.Min(ax, bx) && px <= Mathf.Max(ax, bx)
            && py >= Mathf.Min(ay, by) && py <= Mathf.Max(ay, by);
    }

    public static bool SegmentsIntersect(Vector2 p1, Vector2 p2, Vector2 p3, Vector2 p4)
    {
        // Shared vertex is not an intersection (otherwise adjacent lines meeting at
        // one grid point could not coexist).
        const float eps = 1e-4f;
        if (Approximately(p1, p3, eps) || Approximately(p1, p4, eps) ||
            Approximately(p2, p3, eps) || Approximately(p2, p4, eps))
            return false;

        int o1 = Orientation(p1, p2, p3);
        int o2 = Orientation(p1, p2, p4);
        int o3 = Orientation(p3, p4, p1);
        int o4 = Orientation(p3, p4, p2);

        if (o1 != o2 && o3 != o4) return true;

        if (o1 == 0 && OnSegment(p1, p3, p2)) return true;
        if (o2 == 0 && OnSegment(p1, p4, p2)) return true;
        if (o3 == 0 && OnSegment(p3, p1, p4)) return true;
        if (o4 == 0 && OnSegment(p3, p2, p4)) return true;

        return false;
    }

    static bool Approximately(Vector2 a, Vector2 b, float eps)
    {
        return Mathf.Abs(a.x - b.x) < eps && Mathf.Abs(a.y - b.y) < eps;
    }

    static int Orientation(Vector2 a, Vector2 b, Vector2 c)
    {
        float val = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
        if (Mathf.Abs(val) < 1e-6f) return 0;
        return val > 0 ? 1 : 2;
    }

    static bool OnSegment(Vector2 a, Vector2 b, Vector2 c)
    {
        return b.x <= Mathf.Max(a.x, c.x) + 1e-6f && b.x >= Mathf.Min(a.x, c.x) - 1e-6f
            && b.y <= Mathf.Max(a.y, c.y) + 1e-6f && b.y >= Mathf.Min(a.y, c.y) - 1e-6f;
    }

    void EndGame()
    {
        Debug.Log("EndGame() called");
        isGameOver = true;

        if (gameOverUI == null)
        {
            Debug.LogError("GameManager.gameOverUI is not assigned! Drag the GameOverUI object into the gameOverUI field in the inspector.");
            return;
        }

        StartCoroutine(ShowGameOver());
    }

    // Lets the last move play out before the end screen covers the board: first the "+N" coin
    // finishes, then the board stays visible for a moment so the closed shape can be seen.
    IEnumerator ShowGameOver()
    {
        float waited = 0f;
        while (scorePopup != null && scorePopup.IsAnimating && waited < MaxPopupWaitSeconds)
        {
            waited += Time.deltaTime;
            yield return null;
        }
        yield return new WaitForSeconds(gameOverDelay);

        gameOverUI.Show(players[0], scores[0], players[1], scores[1]);
    }

    void DrawLine(PointClick a, PointClick b, Color c)
    {
        GameObject lineObj = Instantiate(linePrefab);
        LineRenderer lr = lineObj.GetComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.SetPosition(0, a.transform.position);
        lr.SetPosition(1, b.transform.position);
        // Points (sortingOrder = 10) must render above lines.
        lr.sortingOrder = 0;

        lr.startColor = c;
        lr.endColor = c;

        allLines.Add(lineObj);
    }

    void SwitchPlayer()
    {
        currentPlayerIndex = 1 - currentPlayerIndex;
    }

    void AddScore(int points)
    {
        scores[currentPlayerIndex] += points;
    }

    public Color GetCurrentColor()
    {
        return CurrentColor;
    }

    // O(1) via the coord-keyed edge set (was a linear scan over all edges, hit from
    // TryCommitLine, the per-frame drag snap test, and the legal-move scan).
    bool EdgeExists(PointClick a, PointClick b)
    {
        return edgeSet.Contains(EdgeKey(a, b));
    }

    // World-space center of a closed shape, used to spawn its "+N" score popup from the
    // figure itself. Uses the polygon's area centroid (always inside a convex game shape);
    // falls back to the plain vertex average for a degenerate/zero-area boundary.
    Vector3 ShapeWorldCenter(List<PointClick> boundary)
    {
        int n = boundary.Count;
        if (n == 0) return Vector3.zero;

        float z = boundary[0].transform.position.z;
        double area = 0.0, cx = 0.0, cy = 0.0;
        for (int i = 0; i < n; i++)
        {
            Vector3 p0 = boundary[i].transform.position;
            Vector3 p1 = boundary[(i + 1) % n].transform.position;
            double cross = (double)p0.x * p1.y - (double)p1.x * p0.y;
            area += cross;
            cx += (p0.x + p1.x) * cross;
            cy += (p0.y + p1.y) * cross;
        }

        if (Mathf.Abs((float)area) > 1e-6f)
        {
            double invArea = 1.0 / (3.0 * area); // area here is 2*signed-area, so 6*A = 3*area
            return new Vector3((float)(cx * invArea), (float)(cy * invArea), z);
        }

        // Degenerate boundary: fall back to the average of the vertices.
        Vector3 sum = Vector3.zero;
        foreach (var p in boundary) sum += p.transform.position;
        return sum / n;
    }

    void ClaimRegion(List<PointClick> boundary)
    {
        List<Vector2> world = new List<Vector2>(boundary.Count);
        List<Vector2> gridPoly = new List<Vector2>(boundary.Count);
        foreach (var p in boundary)
        {
            world.Add(p.transform.position);
            gridPoly.Add(new Vector2(p.gridX, p.gridY));
        }

        Color owner = CurrentColor;
        Color fill = new Color(owner.r, owner.g, owner.b, 0.4f);

        GameObject visual = PolygonFill.Create(world, fill, -1); // below lines (0), points — 10

        ClaimedRegion region = new ClaimedRegion {
            boundaryPoints = new List<PointClick>(boundary),
            boundaryWorld = world,
            boundaryGrid = gridPoly,
            owner = currentPlayer,
            visual = visual
        };
        claimedRegions.Add(region);
    }

    // A line passes "through" a claimed region if it enters that region's INTERIOR.
    // All work is done in GRID coordinates (not world), so the test is immune to the
    // camera zoom / float drift that shows up on a 10x10 board. We sample the segment at
    // 25/50/75%. A sample that merely grazes the region — i.e. lies ON a boundary edge —
    // must NOT count as inside: a legal line may run right along the outside of a claimed
    // shape or share a vertex with it. Real "line enters the interior" cases are still
    // caught, because crossing an existing edge is already rejected earlier in IsLegalMove
    // and every claimed-region border side is itself an existing edge.
    public bool IsInsideAnyClaimedArea(PointClick a, PointClick b)
    {
        if (claimedRegions.Count == 0) return false;

        Vector2 ga = new Vector2(a.gridX, a.gridY);
        Vector2 gb = new Vector2(b.gridX, b.gridY);
        Vector2[] samples = {
            Vector2.Lerp(ga, gb, 0.25f),
            Vector2.Lerp(ga, gb, 0.5f),
            Vector2.Lerp(ga, gb, 0.75f)
        };

        foreach (var region in claimedRegions)
        {
            // Skip a region whose border includes this exact edge.
            if (IsEdgeOnBorder(a, b, region)) continue;

            foreach (var s in samples)
            {
                if (IsPointOnPolygonBorder(s, region.boundaryGrid)) continue; // grazing, not inside
                if (PolygonFill.PointInPolygon(s, region.boundaryGrid)) return true;
            }
        }
        return false;
    }

    // True if p lies on (within a small epsilon of) any edge of the polygon.
    static bool IsPointOnPolygonBorder(Vector2 p, List<Vector2> poly)
    {
        int n = poly.Count;
        for (int i = 0; i < n; i++)
        {
            Vector2 x = poly[i];
            Vector2 y = poly[(i + 1) % n];
            if (DistancePointToSegmentSq(p, x, y) < 1e-6f) return true;
        }
        return false;
    }

    // Squared distance from point p to segment [x,y].
    static float DistancePointToSegmentSq(Vector2 p, Vector2 x, Vector2 y)
    {
        Vector2 xy = y - x;
        float len2 = xy.sqrMagnitude;
        if (len2 < 1e-12f) return (p - x).sqrMagnitude;
        float t = Mathf.Clamp01(Vector2.Dot(p - x, xy) / len2);
        Vector2 proj = x + t * xy;
        return (p - proj).sqrMagnitude;
    }

    // Edge matches one side of the given region's boundary.
    static bool IsEdgeOnBorder(PointClick a, PointClick b, ClaimedRegion region)
    {
        var bp = region.boundaryPoints;
        for (int i = 0; i < bp.Count; i++)
        {
            PointClick x = bp[i];
            PointClick y = bp[(i + 1) % bp.Count];
            if ((x == a && y == b) || (x == b && y == a)) return true;
        }
        return false;
    }

    public bool IsEdgeOnClaimedBorder(PointClick a, PointClick b)
    {
        foreach (var region in claimedRegions)
            if (IsEdgeOnBorder(a, b, region)) return true;
        return false;
    }

    // ============================================================================
    //  PLANAR FACE DETECTION  (fix for "too much fill" bug)
    // ----------------------------------------------------------------------------
    //  Root cause:
    //    Old code enumerated ALL simple cycles through the new edge (FindAllPaths),
    //    then heuristically picked "minimal" ones. On a dense board this returned LARGE
    //    composite cycles covering already filled neighbor cells and empty space that
    //    is not a real closed cell. Result: fill spilled past the new face, shapes were
    //    classified as Unknown (+1), and incorrectly "occupied" regions broke end-game.
    //
    //  Fix:
    //    Treat drawn edges as a PLANAR graph. New edge (a,b) creates exactly two
    //    adjacent faces — left of a→b and left of b→a. Walk each using the
    //    "next clockwise edge" rule and keep only BOUNDED faces — the new minimal cells.
    //    The outer (infinite) face is dropped by signed area sign:
    //    with y-up, bounded faces are CCW (area > 0), outer is CW (area < 0).
    //
    //  Returns new bounded faces (0, 1, or 2), ready for fill and recognition. Each
    //  face is already minimal (planar graph face), usually a triangle or quadrilateral —
    //  no composite shapes.
    // ============================================================================
    List<List<PointClick>> FindAllNewClosedShapes(PointClick a, PointClick b)
    {
        var faces = new List<List<PointClick>>();

        // Two sides of the new edge: face left of a→b and face left of b→a.
        TryAddFace(TraceFace(b, a), $"{a.gridX},{a.gridY}->{b.gridX},{b.gridY}", faces);
        TryAddFace(TraceFace(a, b), $"{b.gridX},{b.gridY}->{a.gridX},{a.gridY}", faces);

        return faces;
    }

    // Validates one traced face and adds it if new and bounded.
    void TryAddFace(List<PointClick> face, string walkLabel, List<List<PointClick>> faces)
    {
        if (face == null || face.Count < 3) return;

        float area = SignedAreaGrid(face);
        // area <= 0  =>  outer (infinite) or degenerate face — discard.
        if (area <= 1e-4f)
        {
            if (debugEndGame) Debug.Log($"[Face] discarded outer face from {walkLabel} walk");
            return;
        }

        if (ShapeAlreadyClosed(face))
        {
            if (debugEndGame) Debug.Log($"[Face] face already claimed, skipping: {FormatFace(face)}");
            return;
        }

        // Dedup when both sides of the edge yield the same face (bridge/degeneracy).
        // Compare NORMALIZED vertex sequences, not sets, to avoid merging distinct faces
        // that share vertices.
        foreach (var kept in faces)
            if (FacesEqual(kept, face)) return;

        faces.Add(face);
    }

    // Walks a planar graph face starting at directed edge prevVertex->startVertex,
    // always taking the "next clockwise edge" at each vertex.
    // Returns ordered face vertices, or null on break/infinite loop.
    List<PointClick> TraceFace(PointClick startVertex, PointClick prevVertex)
    {
        var face = new List<PointClick>();
        PointClick u = prevVertex;   // where we came from
        PointClick v = startVertex;  // current vertex

        int guard = 0;
        int maxSteps = edges.Count * 2 + 16; // at most twice the edge count
        while (true)
        {
            face.Add(v);

            List<PointClick> sorted = GetSortedNeighborsByAngle(v);
            if (sorted.Count == 0) return null; // dangling vertex — no face

            int idx = sorted.IndexOf(u);
            if (idx < 0) return null; // u must be a neighbor of v; otherwise graph is inconsistent

            // "Next clockwise" = neighbor immediately BEFORE (v->u) in increasing angle order (wrap).
            PointClick w = sorted[(idx - 1 + sorted.Count) % sorted.Count];

            u = v;
            v = w;

            // Back at start directed edge prev->start — face closed.
            if (u == prevVertex && v == startVertex) break;

            if (++guard > maxSteps) return null; // guard against infinite loop
        }
        return face;
    }

    // Neighbors of v sorted by edge angle (v -> neighbor).
    // Angle in grid coords (y-up, same as world): atan2(dy, dx).
    List<PointClick> GetSortedNeighborsByAngle(PointClick v)
    {
        List<PointClick> neighbors = GetNeighbors(v);
        neighbors.Sort((p, q) =>
        {
            float angP = Mathf.Atan2(p.gridY - v.gridY, p.gridX - v.gridX);
            float angQ = Mathf.Atan2(q.gridY - v.gridY, q.gridX - v.gridX);
            return angP.CompareTo(angQ);
        });
        return neighbors;
    }

    // Signed area of face vertices in grid coords (shoelace).
    // Positive => CCW traversal (bounded face with y-up).
    static float SignedAreaGrid(List<PointClick> poly)
    {
        float a = 0f;
        for (int i = 0; i < poly.Count; i++)
        {
            PointClick p = poly[i];
            PointClick q = poly[(i + 1) % poly.Count];
            a += (float)p.gridX * q.gridY - (float)q.gridX * p.gridY;
        }
        return a * 0.5f;
    }

    // True if at least one grid point lies strictly inside the face (not on the boundary)
    // and is not a face vertex. Such a face is incomplete — the enclosed free point
    // must still be connected (split the face).
    bool EnclosesGridPoint(List<PointClick> face)
    {
        EnsureBoardCached();

        // Only points inside the face's grid bounding box can be interior — cheap filter.
        int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
        foreach (var v in face)
        {
            if (v.gridX < minX) minX = v.gridX;
            if (v.gridX > maxX) maxX = v.gridX;
            if (v.gridY < minY) minY = v.gridY;
            if (v.gridY > maxY) maxY = v.gridY;
        }

        foreach (var p in cachedPoints)
        {
            if (p.gridX <= minX || p.gridX >= maxX || p.gridY <= minY || p.gridY >= maxY) continue;
            if (face.Contains(p)) continue; // boundary vertices are not interior
            if (PointStrictlyInsideFace(p, face)) return true;
        }
        return false;
    }

    // "Point strictly inside polygon" in grid coords (ray casting).
    // Face vertices are excluded by caller, so boundary cases don't matter.
    static bool PointStrictlyInsideFace(PointClick pt, List<PointClick> poly)
    {
        float x = pt.gridX, y = pt.gridY;
        bool inside = false;
        int n = poly.Count;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            float xi = poly[i].gridX, yi = poly[i].gridY;
            float xj = poly[j].gridX, yj = poly[j].gridY;
            bool crosses = ((yi > y) != (yj > y))
                        && (x < (xj - xi) * (y - yi) / (yj - yi) + xi);
            if (crosses) inside = !inside;
        }
        return inside;
    }

    // "(x1,y1)-(x2,y2)-...-(xN,yN)" for diagnostic logs.
    static string FormatFace(List<PointClick> face)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < face.Count; i++)
        {
            if (i > 0) sb.Append('-');
            sb.Append('(').Append(face[i].gridX).Append(',').Append(face[i].gridY).Append(')');
        }
        return sb.ToString();
    }

    // --- Face normalization for stable comparison (Bug 2) ---
    // Canon: start at vertex with minimum key (gridX+gridY, then gridX, then gridY);
    // of the two walk directions take lexicographically smaller. Two records of the same
    // face (any rotation/direction) yield the same normalized sequence.
    static List<PointClick> NormalizeFace(List<PointClick> face)
    {
        int n = face.Count;
        int start = 0;
        for (int i = 1; i < n; i++)
            if (LessKey(face[i], face[start])) start = i;

        List<PointClick> fwd = new List<PointClick>(n);
        List<PointClick> bwd = new List<PointClick>(n);
        for (int i = 0; i < n; i++) fwd.Add(face[(start + i) % n]);
        for (int i = 0; i < n; i++) bwd.Add(face[(start - i + n) % n]);

        return SequenceLess(bwd, fwd) ? bwd : fwd;
    }

    static bool LessKey(PointClick a, PointClick b)
    {
        int sa = a.gridX + a.gridY, sb = b.gridX + b.gridY;
        if (sa != sb) return sa < sb;
        if (a.gridX != b.gridX) return a.gridX < b.gridX;
        return a.gridY < b.gridY;
    }

    static bool SequenceLess(List<PointClick> a, List<PointClick> b)
    {
        for (int i = 0; i < a.Count; i++)
        {
            if (LessKey(a[i], b[i])) return true;
            if (LessKey(b[i], a[i])) return false;
        }
        return false; // sequences equal
    }

    static bool FacesEqual(List<PointClick> a, List<PointClick> b)
    {
        if (a.Count != b.Count) return false;
        var na = NormalizeFace(a);
        var nb = NormalizeFace(b);
        for (int i = 0; i < na.Count; i++)
            if (na[i] != nb[i]) return false;
        return true;
    }

    // Incident edge neighbors of p (deduped when the edge was registered). O(deg) via the
    // adjacency index instead of an O(edges) scan — face tracing calls this heavily.
    List<PointClick> GetNeighbors(PointClick p)
    {
        if (adjacency.TryGetValue(p, out var list))
            return new List<PointClick>(list);
        return new List<PointClick>();
    }

    bool ShapeAlreadyClosed(List<PointClick> candidate)
    {
        // Compare normalized vertex sequences (Bug 2).
        foreach (var shape in closedShapes)
            if (FacesEqual(shape, candidate)) return true;
        return false;
    }
}