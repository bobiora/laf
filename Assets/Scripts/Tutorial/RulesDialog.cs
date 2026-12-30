using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// "How to play" card with the rules and the points of every shape.
public class RulesDialog : MonoBehaviour
{
    [Serializable]
    private struct ShapeRow
    {
        public ShapeRecognizer.ShapeType type;
        public TMP_Text points;
    }

    [SerializeField] private GameObject panel;
    [SerializeField] private ShapeRow[] rows;
    [SerializeField] private Button closeButton;
    [SerializeField] private Button replayButton;

    void Awake()
    {
        panel.SetActive(false);
        closeButton.onClick.AddListener(Close);
        replayButton.onClick.AddListener(() => TutorialProgress.StartTutorial(replay: true));
    }

    public void Open()
    {
        foreach (var row in rows)
            row.points.text = $"+{ShapeScoringConfig.PointsFor(row.type)}";

        // Replaying would discard a match in progress.
        GameManager gm = GameManager.Instance;
        replayButton.gameObject.SetActive(gm == null || (gm.MoveCount == 0 && !GameSettings.IsTutorial));
        panel.SetActive(true);
    }

    public void Close() => panel.SetActive(false);
}
