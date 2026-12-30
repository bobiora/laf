using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Fireworks for a Screen-Space Overlay canvas, where a ParticleSystem would not be visible.
// Rockets rise from the bottom edge and burst around (never behind) the given card. Every
// spark is a quad in this graphic's single mesh, so the whole show is one draw call and
// creates no objects.
[RequireComponent(typeof(CanvasRenderer))]
public class FireworksUI : MaskableGraphic
{
    [Tooltip("Soft round sprite texture used for every spark.")]
    [SerializeField] private Texture2D sparkTexture;

    [Header("Show")]
    [Tooltip("New rockets are launched for this long; the last ones then burn out.")]
    [SerializeField] private float showSeconds = 7f;
    [SerializeField] private Vector2 launchInterval = new Vector2(0.22f, 0.5f);
    [SerializeField] private float riseSeconds = 0.75f;

    [Header("Burst (canvas units)")]
    [SerializeField, Range(8, 80)] private int sparksPerBurst = 56;
    [SerializeField] private float burstSpeed = 820f;
    [SerializeField] private float gravity = 260f;
    [SerializeField] private float drag = 2.2f;
    [SerializeField] private float sparkSeconds = 1.4f;
    [SerializeField] private float sparkSize = 15f;
    [Tooltip("Mixed with the winner's color.")]
    [SerializeField] private Color[] accentColors =
    {
        new Color(1f, 0.80f, 0.30f), new Color(0.98f, 0.96f, 0.90f), new Color(0.40f, 0.72f, 0.98f)
    };

    private const float TrailSeconds = 0.07f; // spark length = speed * this
    private const int MaxSparks = 1200;       // keeps the mesh far below the UI vertex limit

    private struct Rocket
    {
        public Vector2 from, to;
        public float age;
        public Color color;
    }

    private struct Spark
    {
        public Vector2 position, velocity;
        public float age, life, size;
        public Color color;
    }

    private readonly List<Rocket> rockets = new List<Rocket>();
    private readonly List<Spark> sparks = new List<Spark>();
    private Color[] playerColors = new Color[0];
    private RectTransform avoid;
    private float showLeft;
    private float nextLaunch;
    private int launched;

    public override Texture mainTexture => sparkTexture != null ? sparkTexture : s_WhiteTexture;

    // avoidCard: bursts are placed outside this rect so the card does not hide them.
    public void Play(RectTransform avoidCard, params Color[] colors)
    {
        avoid = avoidCard;
        playerColors = colors;
        rockets.Clear();
        sparks.Clear();
        showLeft = showSeconds;
        nextLaunch = 0.2f;
        launched = 0;
    }

    // One burst at a world position, without starting a show.
    public void BurstAt(Vector3 worldPosition, Color c)
    {
        Burst(rectTransform.InverseTransformPoint(worldPosition), c);
        SetVerticesDirty();
    }

    void Update()
    {
        if (showLeft <= 0f && rockets.Count == 0 && sparks.Count == 0) return;

        // A long frame must not throw sparks across the screen.
        float dt = Mathf.Min(Time.deltaTime, 0.05f);

        if (showLeft > 0f)
        {
            showLeft -= dt;
            nextLaunch -= dt;
            if (nextLaunch <= 0f)
            {
                Launch();
                nextLaunch = Random.Range(launchInterval.x, launchInterval.y);
            }
        }

        for (int i = rockets.Count - 1; i >= 0; i--)
        {
            Rocket r = rockets[i];
            r.age += dt;
            rockets[i] = r;
            if (r.age < riseSeconds) continue;
            Burst(r.to, r.color);
            rockets.RemoveAt(i);
        }

        float slow = Mathf.Exp(-drag * dt);
        for (int i = sparks.Count - 1; i >= 0; i--)
        {
            Spark s = sparks[i];
            s.age += dt;
            if (s.age >= s.life)
            {
                sparks[i] = sparks[sparks.Count - 1];
                sparks.RemoveAt(sparks.Count - 1);
                continue;
            }
            s.velocity = s.velocity * slow + Vector2.down * (gravity * dt);
            s.position += s.velocity * dt;
            sparks[i] = s;
        }

        SetVerticesDirty();
    }

    private void Launch()
    {
        Rect area = rectTransform.rect;
        Vector2 to = PickBurstPoint(area);
        // Every other rocket uses a player color, the rest are accents.
        bool usePlayer = playerColors.Length > 0 && (launched % 2 == 0 || accentColors.Length == 0);
        Color c = usePlayer ? Vivid(playerColors[launched / 2 % playerColors.Length])
                : accentColors.Length > 0 ? accentColors[Random.Range(0, accentColors.Length)]
                : Color.white;
        launched++;

        rockets.Add(new Rocket
        {
            from = new Vector2(to.x + Random.Range(-0.06f, 0.06f) * area.width, area.yMin),
            to = to,
            color = c
        });
    }

    // Random point in the upper part of the screen, outside the card. In portrait that is the
    // strip above the card, in landscape the space beside it.
    private Vector2 PickBurstPoint(Rect area)
    {
        Rect card = AvoidRect();
        Vector2 p = Vector2.zero;
        for (int i = 0; i < 24; i++)
        {
            p = new Vector2(Mathf.Lerp(area.xMin, area.xMax, Random.Range(0.08f, 0.92f)),
                            Mathf.Lerp(area.yMin, area.yMax, Random.Range(0.45f, 0.94f)));
            if (!card.Contains(p)) return p;
        }
        p.y = Mathf.Lerp(area.yMin, area.yMax, 0.92f);
        return p;
    }

    private Rect AvoidRect()
    {
        if (avoid == null) return new Rect();
        // Uses the unscaled size: the card may still be popping up.
        Rect r = avoid.rect;
        Vector2 center = rectTransform.InverseTransformPoint(avoid.TransformPoint(r.center));
        return new Rect(center - r.size * 0.5f, r.size);
    }

    private void Burst(Vector2 at, Color c)
    {
        float power = burstSpeed * Random.Range(0.75f, 1.15f);
        int count = Mathf.Min(sparksPerBurst, MaxSparks - sparks.Count);
        for (int i = 0; i < count; i++)
        {
            float angle = (i + Random.value) / count * Mathf.PI * 2f;
            // Square root spreads the sparks evenly over the disc; most sit near its edge.
            float speed = power * Mathf.Sqrt(Random.Range(0.12f, 1f));
            sparks.Add(new Spark
            {
                position = at,
                velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed,
                life = sparkSeconds * Random.Range(0.7f, 1.1f),
                size = sparkSize * Random.Range(0.7f, 1.25f),
                color = Color.Lerp(c, Color.white, Random.Range(0f, 0.35f))
            });
        }
    }

    // Player colors are tuned for light paper; brighten them for the dark backdrop.
    private static Color Vivid(Color c)
    {
        Color.RGBToHSV(c, out float h, out float s, out _);
        return Color.HSVToRGB(h, s * 0.85f, 1f);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        foreach (Rocket r in rockets)
        {
            float p = Mathf.Clamp01(r.age / Mathf.Max(0.01f, riseSeconds));
            float eased = 1f - (1f - p) * (1f - p);
            Vector2 head = Vector2.Lerp(r.from, r.to, eased);
            Vector2 dir = (r.to - r.from).normalized;
            AddStreak(vh, head, dir, sparkSize * 0.9f, Mathf.Lerp(110f, 12f, p), r.color, 1f);
        }

        foreach (Spark s in sparks)
        {
            float p = s.age / s.life;
            float speed = s.velocity.magnitude;
            Vector2 dir = speed > 0.01f ? s.velocity / speed : Vector2.up;
            float size = s.size * Mathf.Lerp(1f, 0.45f, p);
            AddStreak(vh, s.position, dir, size, speed * TrailSeconds, s.color, 1f - p * p);
        }
    }

    // A quad with its head at 'head', stretched backwards by 'length' and fading to the tail.
    private void AddStreak(VertexHelper vh, Vector2 head, Vector2 dir, float size, float length,
                           Color c, float alpha)
    {
        Vector2 side = new Vector2(-dir.y, dir.x) * (size * 0.5f);
        Vector2 front = head + dir * (size * 0.5f);
        Vector2 back = head - dir * (size * 0.5f + length);

        c *= color; // the Graphic's own tint
        c.a = alpha * color.a;
        Color tail = c;
        tail.a *= 0.25f;

        int i = vh.currentVertCount;
        vh.AddVert(back - side, tail, new Vector2(0f, 0f));
        vh.AddVert(front - side, c, new Vector2(0f, 1f));
        vh.AddVert(front + side, c, new Vector2(1f, 1f));
        vh.AddVert(back + side, tail, new Vector2(1f, 0f));
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
    }
}
