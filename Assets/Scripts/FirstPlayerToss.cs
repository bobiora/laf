using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Coin toss at the start of every match: decides at random who moves first. The coin carries
// one player's picture on each side; it is thrown up, spins, lands on the chosen side and then
// flies to that player's score in the BottomHud.
//
// The result is picked before the throw; the number of half-turns is chosen to match it. The
// full-screen panel blocks the board until the coin has landed at the HUD. A tap skips ahead.
//
// Lives on the root of Assets/Prefabs/FirstPlayerToss.prefab. Not used in the tutorial, whose
// steps have a fixed order of players.
public class FirstPlayerToss : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Image backdrop;       // full screen, blocks input
    [SerializeField] private Button skipArea;
    [SerializeField] private CanvasGroup cardGroup;
    [SerializeField] private RectTransform card;
    [SerializeField] private TMP_Text name1;
    [SerializeField] private TMP_Text name2;
    [SerializeField] private CanvasGroup versusGroup;
    [SerializeField] private TMP_Text resultText;
    [SerializeField] private FireworksUI sparks;

    [Header("Coin")]
    [SerializeField] private RectTransform coin;
    [Tooltip("Squashed vertically to fake the spin. Holds the face, picture and rim.")]
    [SerializeField] private RectTransform coinSides;
    [SerializeField] private Image coinRim;
    [SerializeField] private Image coinIcon;
    [Tooltip("Thin bar seen when the coin is edge-on.")]
    [SerializeField] private Image coinEdge;
    [SerializeField] private Image coinShadow;

    [Header("Animation")]
    [SerializeField] private float introSeconds = 0.35f;
    [SerializeField] private float beforeTossSeconds = 0.45f;
    [SerializeField] private float tossSeconds = 1.5f;
    [Tooltip("Canvas units.")]
    [SerializeField] private float tossHeight = 640f;
    [SerializeField, Min(2)] private int halfTurns = 11;
    [SerializeField] private float resultSeconds = 1.1f;
    [SerializeField] private float flySeconds = 0.5f;

    private GameManager gm;
    private Vector2 coinRest;
    private Color backdropColor;
    private Color shadowColor;
    private int shownSide;   // 1 or 2: the player whose side of the coin is visible
    private bool skipping;

    void Awake()
    {
        if (GameSettings.IsTutorial)
        {
            gameObject.SetActive(false);
            return;
        }

        coinRest = coin.anchoredPosition;
        backdropColor = backdrop.color;
        shadowColor = coinShadow.color;
        skipArea.onClick.AddListener(() => skipping = true);
    }

    void Start()
    {
        gm = GameManager.Instance;
        if (gm == null)
        {
            gameObject.SetActive(false);
            return;
        }

        gm.IsFirstPlayerPending = true;

        name1.text = gm.GetPlayerName(1);
        name1.color = gm.GetPlayerColor(1);
        name2.text = gm.GetPlayerName(2);
        name2.color = gm.GetPlayerColor(2);
        resultText.gameObject.SetActive(false);

        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        int first = UnityEngine.Random.Range(1, 3);
        int startSide = UnityEngine.Random.Range(1, 3);
        // An odd number of half-turns ends on the other side of the coin.
        int turns = halfTurns;
        if ((turns % 2 == 0) != (startSide == first)) turns++;

        ShowSide(startSide);

        yield return Animate(introSeconds, false, p =>
        {
            cardGroup.alpha = Mathf.Clamp01(p * 2f);
            card.localScale = Vector3.one * Mathf.LerpUnclamped(0.7f, 1f, EaseOutBack(p));
            coin.localScale = Vector3.one * Mathf.LerpUnclamped(0f, 1f, EaseOutBack(p));
            SetShadow(0f, p);
        });
        yield return Animate(beforeTossSeconds, false, null);

        // Taps made before the throw (such as a double tap on "Play") must not skip it.
        skipping = false;

        // Wind-up, throw, small bounce.
        yield return Animate(0.14f, true, p =>
            coin.localScale = Vector3.Lerp(Vector3.one, new Vector3(1.1f, 0.86f, 1f), p));
        yield return Animate(tossSeconds, true, p => PoseInAir(p, startSide, turns));
        Land(first);
        yield return Animate(0.24f, false, p =>
        {
            SetHeight(4f * p * (1f - p) * 0.08f);
            versusGroup.alpha = 1f - p;
        });

        resultText.text = $"{gm.GetPlayerName(first)} goes first!";
        resultText.color = gm.GetPlayerColor(first);
        resultText.gameObject.SetActive(true);
        yield return Animate(0.35f, false, p =>
            resultText.rectTransform.localScale =
                Vector3.one * Mathf.LerpUnclamped(0.5f, 1f, EaseOutBack(p)));

        skipping = false;
        yield return Animate(resultSeconds, true, p =>
            coin.localScale = Vector3.one * (1f + 0.05f * Mathf.Sin(p * Mathf.PI * 4f)));

        yield return FlyToHud(first);
        gameObject.SetActive(false);
    }

    private void PoseInAir(float p, int startSide, int turns)
    {
        SetHeight(4f * p * (1f - p));

        // Fast at first, slowing down towards the landing.
        float turn = turns * (1f - Mathf.Pow(1f - p, 1.5f));
        int side = Mathf.FloorToInt(turn + 0.5f) % 2 == 0 ? startSide : 3 - startSide;
        if (side != shownSide) ShowSide(side);
        coinSides.localScale = new Vector3(1f, Mathf.Abs(Mathf.Cos(turn * Mathf.PI)), 1f);
    }

    private void Land(int first)
    {
        ShowSide(first);
        coinSides.localScale = Vector3.one;
        SetHeight(0f);

        gm.SetFirstPlayer(first);
        gm.IsFirstPlayerPending = false;
        sparks.BurstAt(coin.position, gm.GetPlayerColor(first));
        if (HapticFeedback.Instance != null) HapticFeedback.Instance.VibrateShapeCreated();
    }

    private IEnumerator FlyToHud(int first)
    {
        BottomHud hud = FindFirstObjectByType<BottomHud>();
        Vector3 from = coin.position;
        Vector3 to = hud != null ? hud.ScorePosition(first) : from;

        yield return Animate(flySeconds, false, p =>
        {
            float eased = p * p * (3f - 2f * p);
            coin.position = Vector3.Lerp(from, to, eased);
            coin.localScale = Vector3.one * Mathf.Lerp(1f, 0.2f, eased);
            cardGroup.alpha = 1f - Mathf.Clamp01(p * 2f);
            SetShadow(0f, cardGroup.alpha);
            Color c = backdropColor;
            c.a *= 1f - p;
            backdrop.color = c;
        });
    }

    // height: 0 = lying on the card, 1 = top of the throw.
    private void SetHeight(float height)
    {
        coin.anchoredPosition = coinRest + Vector2.up * (height * tossHeight);
        coin.localScale = Vector3.one * (1f + 0.25f * height);
        SetShadow(height, 1f);
    }

    // The shadow stays on the card and gets smaller and fainter as the coin rises.
    private void SetShadow(float height, float alpha)
    {
        coinShadow.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 0.55f, height);
        Color c = shadowColor;
        c.a *= Mathf.Lerp(1f, 0.35f, height) * alpha;
        coinShadow.color = c;
    }

    private void ShowSide(int player)
    {
        shownSide = player;
        coinIcon.sprite = gm.GetPlayerIcon(player);
        coinRim.color = coinEdge.color = gm.GetPlayerColor(player);
    }

    // Calls step(0..1) every frame, always ending on 1. A tap ends a skippable phase early.
    private IEnumerator Animate(float seconds, bool skippable, Action<float> step)
    {
        for (float t = 0f; t < seconds && !(skippable && skipping);)
        {
            step?.Invoke(t / seconds);
            yield return null;
            t += Mathf.Min(Time.deltaTime, 0.05f); // a slow first frame must not jump ahead
        }
        step?.Invoke(1f);
    }

    private static float EaseOutBack(float p)
    {
        const float overshoot = 1.70158f;
        float q = p - 1f;
        return 1f + (overshoot + 1f) * q * q * q + overshoot * q * q;
    }
}
