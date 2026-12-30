using UnityEngine;
using TMPro;

// Explains a rule the first time it blocks the player. Each hint is shown once ever;
// replaying the tutorial resets them.
public class RuleHints : MonoBehaviour
{
    public enum Hint { NotAdjacent, Crossing, InClaimed, UnscoredShape }

    [SerializeField] private CanvasGroup toast;
    [SerializeField] private TMP_Text label;
    [SerializeField] private float visibleSeconds = 4f;
    [SerializeField] private float fadeSeconds = 0.25f;

    private GameManager gm;
    private float timeLeft;

    void Start()
    {
        toast.alpha = 0f;
        gm = GameManager.Instance;
        if (gm == null || GameSettings.IsTutorial) return;

        gm.MoveRejected += OnMoveRejected;
        gm.UnscoredShapeClosed += OnUnscoredShapeClosed;
    }

    void OnDestroy()
    {
        if (gm == null) return;
        gm.MoveRejected -= OnMoveRejected;
        gm.UnscoredShapeClosed -= OnUnscoredShapeClosed;
    }

    void Update()
    {
        if (gm != null && gm.isGameOver) timeLeft = 0f;
        timeLeft -= Time.deltaTime;
        toast.alpha = Mathf.MoveTowards(toast.alpha, timeLeft > 0f ? 1f : 0f,
                                        Time.deltaTime / Mathf.Max(0.01f, fadeSeconds));
    }

    private void OnMoveRejected(GameManager.RejectReason reason)
    {
        switch (reason)
        {
            case GameManager.RejectReason.NotAdjacent:
                Show(Hint.NotAdjacent, "Connect only neighboring dots");
                break;
            case GameManager.RejectReason.Crossing:
                Show(Hint.Crossing, "Lines can't cross each other");
                break;
            case GameManager.RejectReason.InClaimed:
                Show(Hint.InClaimed, "This area is already claimed");
                break;
        }
    }

    private void OnUnscoredShapeClosed()
    {
        Show(Hint.UnscoredShape, "This shape gives no points yet. Split it into smaller ones");
    }

    private void Show(Hint hint, string text)
    {
        if (!TutorialProgress.TryUseHint(hint)) return;
        label.text = text;
        timeLeft = visibleSeconds;
    }
}
