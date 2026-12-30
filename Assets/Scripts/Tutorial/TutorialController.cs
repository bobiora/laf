using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

// Guided first game on a real 3x3 board: every step allows exactly one move.
//
//   (0,2)---(1,2)   (2,2)        step 1: (0,1)-(1,1)  draw a line, the turn passes
//     |       3                  step 2: (0,0)-(1,1)  close the small triangle, extra turn
//   (0,1)-1-(1,1)-4-(2,1)        step 3: (1,1)-(1,2)  close the square
//     |    2         /           step 4: (1,1)-(2,1)  close the parallelogram
//   (0,0)---(1,0)   (2,0)        step 5: finish card
public class TutorialController : MonoBehaviour
{
    [Header("Step card")]
    [SerializeField] private RectTransform card;
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text message;
    [SerializeField] private Button skipButton;

    [Header("Hand")]
    [SerializeField] private RectTransform hand; // pivot = fingertip
    [SerializeField] private CanvasGroup handGroup;
    [SerializeField] private float handMoveSeconds = 0.9f;
    [SerializeField] private float handPauseSeconds = 0.45f;

    [Header("Finish")]
    [SerializeField] private GameObject finishPanel;
    [SerializeField] private Button playButton;
    [SerializeField] private float finishDelay = 1.3f;

    [Header("Ready-made lines")]
    [SerializeField] private Color seedColor = new Color(0.486f, 0.478f, 0.447f);

    private struct Step
    {
        public Vector2Int from, to;
        public string title, message;
    }

    private static readonly (int, int, int, int)[] SeedLines =
    {
        (0, 0, 0, 1),               // triangle
        (0, 1, 0, 2), (0, 2, 1, 2), // square
        (0, 0, 1, 0), (1, 0, 2, 1)  // parallelogram
    };

    private GameManager gm;
    private InputController input;
    private Camera cam;
    private Step[] steps;
    private int stepIndex;
    private PointClick from, to;
    private LineRenderer ghost;
    private float handTime;
    private float shakeTime;
    private Vector2 cardRest;

    void Awake()
    {
        if (!GameSettings.IsTutorial)
        {
            gameObject.SetActive(false);
            return;
        }

        finishPanel.SetActive(false);
        handGroup.alpha = 0f;
        cardRest = card.anchoredPosition;
        skipButton.onClick.AddListener(Skip);
        playButton.onClick.AddListener(Finish);
    }

    IEnumerator Start()
    {
        gm = GameManager.Instance;
        gm.MoveFilter = (a, b) => false;
        steps = BuildSteps();
        ShowText(steps[0]);

        yield return null; // the board is generated in BoardGenerator.Start

        cam = Camera.main;
        input = gm.GetComponent<InputController>();
        foreach (var (ax, ay, bx, by) in SeedLines)
            gm.SeedLine(gm.PointAt(ax, ay), gm.PointAt(bx, by), seedColor);

        ghost = Instantiate(gm.linePrefab, transform).GetComponent<LineRenderer>();
        ghost.name = "GhostLine";
        ghost.useWorldSpace = true;
        ghost.positionCount = 2;
        ghost.sortingOrder = 1;
        ghost.gameObject.SetActive(false);

        gm.MoveFilter = IsStepMove;
        gm.LineCommitted += OnLineCommitted;
        gm.MoveRejected += OnMoveRejected;
        BeginStep(0);
    }

    void OnDestroy()
    {
        if (gm == null) return;
        gm.LineCommitted -= OnLineCommitted;
        gm.MoveRejected -= OnMoveRejected;
    }

    private Step[] BuildSteps()
    {
        int triangle = ShapeScoringConfig.PointsFor(ShapeRecognizer.ShapeType.RightTriangle);
        int square = ShapeScoringConfig.PointsFor(ShapeRecognizer.ShapeType.Square);

        return new[]
        {
            new Step
            {
                from = new Vector2Int(0, 1), to = new Vector2Int(1, 1),
                title = $"{gm.GetPlayerName(1)}, draw a line",
                message = "Drag from dot to dot. Two players take turns on one phone"
            },
            new Step
            {
                from = new Vector2Int(0, 0), to = new Vector2Int(1, 1),
                title = $"{gm.GetPlayerName(2)}, your turn",
                message = "Close the triangle to claim it. Diagonal lines are allowed"
            },
            new Step
            {
                from = new Vector2Int(1, 1), to = new Vector2Int(1, 2),
                title = $"+{triangle}! You go again",
                message = "Closing a shape gives points and an extra turn. Now close the square"
            },
            new Step
            {
                from = new Vector2Int(1, 1), to = new Vector2Int(2, 1),
                title = $"+{square} for the square!",
                message = "Different shapes give different points. Close the parallelogram"
            }
        };
    }

    private void BeginStep(int index)
    {
        stepIndex = index;
        Step step = steps[index];
        from = gm.PointAt(step.from.x, step.from.y);
        to = gm.PointAt(step.to.x, step.to.y);
        handTime = 0f;
        ShowText(step);
    }

    private void ShowText(Step step)
    {
        title.text = step.title;
        message.text = step.message;
    }

    private bool IsStepMove(PointClick a, PointClick b)
    {
        return (a == from && b == to) || (a == to && b == from);
    }

    private void OnLineCommitted(bool scored)
    {
        if (stepIndex + 1 < steps.Length) BeginStep(stepIndex + 1);
        else StartCoroutine(ShowFinish());
    }

    private void OnMoveRejected(GameManager.RejectReason reason)
    {
        shakeTime = 0.35f;
        handTime = 0f;
    }

    private IEnumerator ShowFinish()
    {
        from = to = null;
        gm.MoveFilter = (a, b) => false;
        card.gameObject.SetActive(false);
        skipButton.gameObject.SetActive(false);
        TutorialProgress.MarkCompleted();

        yield return new WaitForSeconds(finishDelay);
        finishPanel.SetActive(true);
    }

    void Update()
    {
        shakeTime = Mathf.Max(0f, shakeTime - Time.deltaTime);
        card.anchoredPosition = cardRest + Vector2.right * (Mathf.Sin(shakeTime * 50f) * shakeTime * 60f);
        UpdateHand();
    }

    private void UpdateHand()
    {
        if (ghost == null) return;

        bool visible = from != null && !input.IsDrawing;
        ghost.gameObject.SetActive(visible);
        if (!visible)
        {
            handGroup.alpha = 0f;
            handTime = 0f;
            return;
        }

        float total = handMoveSeconds + 3f * handPauseSeconds;
        handTime = (handTime + Time.deltaTime) % total;

        float t = Mathf.SmoothStep(0f, 1f, (handTime - handPauseSeconds) / handMoveSeconds);
        float alpha = Mathf.Min(Mathf.Clamp01(handTime / (handPauseSeconds * 0.6f)),
                                Mathf.Clamp01((total - handTime) / (handPauseSeconds * 0.6f)));

        Vector3 a = from.transform.position;
        Vector3 tip = Vector3.Lerp(a, to.transform.position, t);
        handGroup.alpha = alpha;
        hand.position = (Vector2)cam.WorldToScreenPoint(tip);

        Color c = gm.GetCurrentColor();
        c.a = 0.45f * alpha;
        ghost.startColor = ghost.endColor = c;
        ghost.SetPosition(0, a);
        ghost.SetPosition(1, tip);
    }

    private void Skip()
    {
        TutorialProgress.MarkCompleted();
        if (GameSettings.IsTutorialReplay) SceneManager.LoadScene("MainMenu");
        else TutorialProgress.StartMatch();
    }

    private void Finish() => TutorialProgress.StartMatch();
}
