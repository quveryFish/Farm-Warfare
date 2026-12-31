using UnityEngine;

// Тимчасовий інтерфейс здоров'я, поки в грі немає свого HUD:
// смужка внизу, червоні краї та стрілка до того, хто влучив, і відлік до переродження
[RequireComponent(typeof(Pl_life), typeof(Health))]
public class Pl_lifeHud : MonoBehaviour
{
    private const float HurtTime = 0.6f;
    private const float ArrowTime = 1.2f;

    [SerializeField] private Pl_cameraMove look;

    private Pl_life life;
    private Health health;
    private Texture2D edges;
    private GUIStyle style;
    private float hurtTimer;
    private float arrowTimer;

    private void Awake()
    {
        life = GetComponent<Pl_life>();
        health = GetComponent<Health>();
    }

    private void OnEnable()
    {
        health.Damaged += OnDamaged;
    }

    private void OnDisable()
    {
        health.Damaged -= OnDamaged;
    }

    private void OnDestroy()
    {
        if (edges != null) Destroy(edges);
    }

    private void Update()
    {
        hurtTimer -= Time.deltaTime;
        arrowTimer -= Time.deltaTime;
    }

    private void OnDamaged(float amount)
    {
        hurtTimer = HurtTime;
        arrowTimer = ArrowTime;
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        style ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
        float scale = Hud.Scale;

        // Що менше здоров'я, то помітніші краї
        float low = Mathf.InverseLerp(0.35f, 0f, health.Current / health.Max) * 0.6f;
        float hurt = Mathf.Max(Mathf.Clamp01(hurtTimer / HurtTime) * 0.8f, low);
        if (hurt > 0f)
        {
            if (edges == null) edges = CreateEdges(128);
            Draw(new Rect(0f, 0f, Screen.width, Screen.height), edges, new Color(0.8f, 0f, 0f, hurt));
        }

        if (life.IsDead)
        {
            if (!look.MenuOpen) DrawDeath(scale);
            return;
        }
        if (arrowTimer > 0f && !look.MenuOpen) DrawArrow(scale);
        DrawBar(scale);
    }

    private void DrawBar(float scale)
    {
        float part = health.Current / health.Max;
        // На телефоні кут зайнятий стіком, тому смужка посередині
        float left = TouchInput.Enabled ? Hud.Area.center.x - 160f * scale : Hud.Area.x + 40f * scale;
        var bar = new Rect(left, Hud.Area.yMax - 36f * scale, 320f * scale, 16f * scale);
        Draw(bar, Texture2D.whiteTexture, new Color(0f, 0f, 0f, 0.55f));
        bar.width *= part;
        Draw(bar, Texture2D.whiteTexture, Color.Lerp(new Color(0.9f, 0.2f, 0.15f), new Color(0.4f, 0.85f, 0.35f), part));

        style.fontSize = Mathf.RoundToInt(24f * scale);
        style.alignment = TextAnchor.MiddleLeft;
        style.normal.textColor = Color.white;
        GUI.Label(new Rect(left + 332f * scale, Hud.Area.yMax - 48f * scale, 120f * scale, 40f * scale),
            Mathf.CeilToInt(health.Current).ToString(), style);
    }

    private void DrawArrow(float scale)
    {
        Vector3 from = Quaternion.Euler(0f, -look.Yaw, 0f) * -health.HitDirection;
        float angle = Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg;
        Vector2 center = new Vector2(Screen.width, Screen.height) / 2f;

        Matrix4x4 matrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(angle, center);
        var mark = new Rect(center.x - 45f * scale, center.y - 170f * scale, 90f * scale, 8f * scale);
        Draw(mark, Texture2D.whiteTexture, new Color(1f, 0.15f, 0.1f, Mathf.Clamp01(arrowTimer / ArrowTime * 1.5f)));
        GUI.matrix = matrix;
    }

    private void DrawDeath(float scale)
    {
        style.alignment = TextAnchor.MiddleCenter;
        style.normal.textColor = Color.white;
        style.fontSize = Mathf.RoundToInt(56f * scale);
        GUI.Label(new Rect(0f, Screen.height * 0.2f, Screen.width, 80f * scale), "You were killed", style);
        style.fontSize = Mathf.RoundToInt(28f * scale);
        GUI.Label(new Rect(0f, Screen.height * 0.2f + 80f * scale, Screen.width, 50f * scale),
            "Respawning in " + Mathf.CeilToInt(life.RespawnIn), style);
    }

    private static void Draw(Rect area, Texture texture, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(area, texture);
        GUI.color = previous;
    }

    // Прозора посередині, біла по краях
    public static Texture2D CreateEdges(int size)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        float middle = (size - 1) / 2f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float distance = new Vector2(x - middle, y - middle).magnitude / middle;
            pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, (distance - 0.65f) / 0.75f));
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }
}
