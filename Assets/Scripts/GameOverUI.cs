using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

// End-of-match screen: a paper card with the winner's picture on top, both results and the
// "Play again" / "Menu" buttons, with fireworks behind it. On a draw both pictures are shown.
//
// Lives on the root of Assets/Prefabs/GameOver.prefab (own scaled canvas, above the HUD).
public class GameOverUI : MonoBehaviour
{
    // Player picture inside a ring of the player's color.
    [Serializable]
    private struct Medal
    {
        public RectTransform root;
        public Image rim;
        public Image icon;
    }

    [Serializable]
    private struct ResultRow
    {
        public TMP_Text playerName;
        public TMP_Text score;
    }

    [SerializeField] private GameObject panel;
    [SerializeField] private CanvasGroup panelGroup;
    [SerializeField] private RectTransform card;
    [SerializeField] private TMP_Text titleText;
    [Tooltip("Element 0 is the winner; element 1 is only used on a draw.")]
    [SerializeField] private Medal[] medals;
    [Tooltip("Element 0 is the first place, element 1 the second.")]
    [SerializeField] private ResultRow[] rows;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button menuButton;
    [SerializeField] private FireworksUI fireworks;

    [Header("Look")]
    [SerializeField] private Color drawTextColor = new Color(0.227f, 0.259f, 0.322f);
    [Tooltip("Distance of each picture from the center on a draw, in canvas units.")]
    [SerializeField] private float drawMedalOffset = 120f;
    [SerializeField] private float fadeSeconds = 0.25f;
    [SerializeField] private float popSeconds = 0.45f;

    void Awake()
    {
        panel.SetActive(false);
        restartButton.onClick.AddListener(OnRestartClicked);
        menuButton.onClick.AddListener(OnMenuClicked);
    }

    public void Show(IPlayer player1, int score1, IPlayer player2, int score2)
    {
        bool draw = score1 == score2;
        bool secondWins = score2 > score1;
        IPlayer first = secondWins ? player2 : player1;
        IPlayer second = secondWins ? player1 : player2;

        titleText.text = draw ? "It's a draw!" : $"{first.DisplayName} wins!";
        titleText.color = draw ? drawTextColor : first.Color;

        FillRow(rows[0], first, Mathf.Max(score1, score2));
        FillRow(rows[1], second, Mathf.Min(score1, score2));

        FillMedal(medals[0], first, draw ? -drawMedalOffset : 0f);
        medals[1].root.gameObject.SetActive(draw);
        if (draw) FillMedal(medals[1], second, drawMedalOffset);

        panel.SetActive(true);
        StartCoroutine(Appear());

        if (draw) fireworks.Play(card, first.Color, second.Color);
        else fireworks.Play(card, first.Color);
    }

    private static void FillRow(ResultRow row, IPlayer player, int score)
    {
        row.playerName.text = player.DisplayName;
        row.score.text = score.ToString();
        row.playerName.color = row.score.color = player.Color;
    }

    private static void FillMedal(Medal medal, IPlayer player, float x)
    {
        medal.root.anchoredPosition = new Vector2(x, medal.root.anchoredPosition.y);
        medal.rim.color = player.Color;
        medal.icon.sprite = player.Icon;
    }

    // Fades the screen in while the card pops up. Buttons work only once the card has settled,
    // so a tap meant for the board cannot restart the match by accident.
    private IEnumerator Appear()
    {
        panelGroup.interactable = false;
        float total = Mathf.Max(fadeSeconds, popSeconds);
        for (float t = 0f; t < total; t += Time.deltaTime)
        {
            panelGroup.alpha = Mathf.Clamp01(t / Mathf.Max(0.01f, fadeSeconds));
            float p = Mathf.Clamp01(t / Mathf.Max(0.01f, popSeconds));
            card.localScale = Vector3.one * Mathf.LerpUnclamped(0.7f, 1f, EaseOutBack(p));
            yield return null;
        }
        panelGroup.alpha = 1f;
        card.localScale = Vector3.one;
        panelGroup.interactable = true;
    }

    private static float EaseOutBack(float p)
    {
        const float overshoot = 1.70158f;
        float q = p - 1f;
        return 1f + (overshoot + 1f) * q * q * q + overshoot * q * q;
    }

    private void OnMenuClicked()
    {
        SceneManager.LoadScene("MainMenu");
    }

    private void OnRestartClicked()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}
