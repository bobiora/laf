using UnityEngine;
using TMPro;

// Bottom in-game panel: player 1 (name + score) on the left, Menu button in the middle,
// player 2 on the right. Whose turn it is reads from POSITION as well as color: a soft glow
// sits above the active player's side and the other side is dimmed.
//
// The glow is deliberately calm so it never competes with the board:
//   * turn change      -> slides to the other side with one soft pulse, then stays still
//   * extra turn       -> one pulse on the same side ("you go again")
//   * no move for long -> starts breathing slowly as a reminder
//
// Lives on the root of Assets/Prefabs/BottomHud.prefab, which has its own scaled canvas
// (sorting order -1, so score popups and the game-over panel draw above it). CameraFitter
// reads ReservedPixels to keep the dots clear of the panel.
[RequireComponent(typeof(Canvas))]
public class BottomHud : MonoBehaviour
{
    [Header("Player 1 (left)")]
    [SerializeField] private CanvasGroup side1;
    [SerializeField] private TMP_Text name1;
    [SerializeField] private TMP_Text score1;

    [Header("Player 2 (right)")]
    [SerializeField] private CanvasGroup side2;
    [SerializeField] private TMP_Text name2;
    [SerializeField] private TMP_Text score2;

    [Header("Layout")]
    [SerializeField] private RectTransform panel;    // paper background, reaches the screen edge
    [SerializeField] private RectTransform content;  // kept inside the safe area
    [Tooltip("Panel height above the safe area, in canvas units.")]
    [SerializeField] private float contentHeight = 210f;
    [Tooltip("Free space kept between the panel and the dots, in canvas units.")]
    [SerializeField] private float boardGap = 90f;

    [Header("Turn glow")]
    [SerializeField] private RectTransform glowRoot; // half-width, slides between the sides
    [SerializeField] private CanvasGroup glowGroup;
    [SerializeField] private UnityEngine.UI.Graphic[] glowGraphics;
    [SerializeField, Range(0f, 1f)] private float glowAlpha = 0.55f;
    [SerializeField, Range(0f, 1f)] private float pulseAlpha = 0.4f;
    [SerializeField] private float switchSeconds = 0.35f;
    [SerializeField] private float pulseSeconds = 0.7f;

    [Header("Idle reminder")]
    [SerializeField] private float idleSeconds = 6f;
    [SerializeField] private float breathSeconds = 2.8f;
    [SerializeField, Range(0f, 1f)] private float breathAlpha = 0.25f;

    [Header("Inactive player")]
    [SerializeField, Range(0f, 1f)] private float inactiveAlpha = 0.6f;

    private Canvas canvas;
    private int lastScore1 = -1;
    private int lastScore2 = -1;
    private int lastMoveCount;
    private float sinceMove;
    private float side;              // 0 = glow on the left, 1 = on the right
    private Vector2Int lastScreen;
    private Rect lastSafeArea;

    // Screen pixels above the bottom of the safe area that the board must stay out of.
    public float ReservedPixels => (contentHeight + boardGap) * Canvas.scaleFactor;

    // Center of a player's score on the overlay (screen pixels); id is 1 or 2.
    public Vector3 ScorePosition(int id) => (id == 1 ? score1 : score2).transform.position;

    private Canvas Canvas
    {
        get
        {
            if (canvas == null) canvas = GetComponent<Canvas>();
            return canvas;
        }
    }

    void Start()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        name1.text = gm.GetPlayerName(1);
        name2.text = gm.GetPlayerName(2);
        name1.color = score1.color = gm.GetPlayerColor(1);
        name2.color = score2.color = gm.GetPlayerColor(2);

        lastMoveCount = gm.MoveCount;
        sinceMove = pulseSeconds; // no pulse on the very first frame
        side = gm.currentPlayer == 1 ? 0f : 1f;
        ApplyTurnVisuals(gm);
    }

    void Update()
    {
        var screen = new Vector2Int(Screen.width, Screen.height);
        if (screen != lastScreen || Screen.safeArea != lastSafeArea)
        {
            lastScreen = screen;
            lastSafeArea = Screen.safeArea;
            ApplySafeArea(screen.x, lastSafeArea);
        }

        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        // Text is rewritten only when it changes (no per-frame string garbage).
        if (gm.player1Score != lastScore1) score1.text = (lastScore1 = gm.player1Score).ToString();
        if (gm.player2Score != lastScore2) score2.text = (lastScore2 = gm.player2Score).ToString();

        if (gm.MoveCount != lastMoveCount)
        {
            lastMoveCount = gm.MoveCount;
            sinceMove = 0f; // restarts the pulse and the idle timer
        }
        else if (gm.IsFirstPlayerPending)
        {
            sinceMove = 0f; // the chosen player gets a pulse as soon as the toss ends
        }
        else
        {
            sinceMove += Time.deltaTime;
        }

        float target = gm.currentPlayer == 1 ? 0f : 1f;
        side = Mathf.MoveTowards(side, target, Time.deltaTime / Mathf.Max(0.01f, switchSeconds));
        ApplyTurnVisuals(gm);
    }

    private void ApplyTurnVisuals(GameManager gm)
    {
        float t = Mathf.SmoothStep(0f, 1f, side);

        bool pending = gm.IsFirstPlayerPending;
        side1.alpha = pending ? inactiveAlpha : Mathf.Lerp(1f, inactiveAlpha, t);
        side2.alpha = pending ? inactiveAlpha : Mathf.Lerp(inactiveAlpha, 1f, t);

        // Slide by moving the half-width anchors, so it works at any screen width.
        glowRoot.anchorMin = new Vector2(t * 0.5f, glowRoot.anchorMin.y);
        glowRoot.anchorMax = new Vector2(t * 0.5f + 0.5f, glowRoot.anchorMax.y);

        Color c = Color.Lerp(gm.GetPlayerColor(1), gm.GetPlayerColor(2), t);
        foreach (var g in glowGraphics) g.color = c;

        float alpha = glowAlpha;
        if (sinceMove < pulseSeconds)
            alpha += pulseAlpha * Mathf.Sin(Mathf.PI * sinceMove / pulseSeconds);
        else if (sinceMove > idleSeconds)
            // Starts at 0 and only brightens, so the reminder fades in without a jump.
            alpha += breathAlpha * 0.5f *
                     (1f - Mathf.Cos(2f * Mathf.PI * (sinceMove - idleSeconds) / breathSeconds));
        glowGroup.alpha = gm.isGameOver || pending ? 0f : Mathf.Clamp01(alpha);
    }

    // The paper runs to the physical screen edge; the content stays above the gesture bar and
    // clear of side notches in landscape.
    public void ApplySafeArea(float screenWidth, Rect safe)
    {
        float scale = Mathf.Max(0.0001f, Canvas.scaleFactor);
        panel.sizeDelta = new Vector2(panel.sizeDelta.x, contentHeight + safe.yMin / scale);
        content.offsetMin = new Vector2(safe.xMin / scale, -contentHeight);
        content.offsetMax = new Vector2(-(screenWidth - safe.xMax) / scale, 0f);
    }
}
