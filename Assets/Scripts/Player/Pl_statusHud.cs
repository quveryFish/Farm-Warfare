using UnityEngine;

// Те, що заважає або допомагає бачити: молоко на екрані, оглушення, невидимість, щит
[RequireComponent(typeof(Pl_status), typeof(Pl_ability))]
public class Pl_statusHud : MonoBehaviour
{
    private const float DripTime = 1.2f;

    [SerializeField] private Texture2D milk;
    [SerializeField] private Texture2D star;

    private Pl_status status;
    private Pl_ability ability;
    private Texture2D edges;
    private GUIStyle style;

    private void Awake()
    {
        status = GetComponent<Pl_status>();
        ability = GetComponent<Pl_ability>();
    }

    private void OnDestroy()
    {
        if (edges != null) Destroy(edges);
    }

    private void OnGUI()
    {
        // За рештою HUD: здоров'я й набої видно завжди
        GUI.depth = 10;
        if (Event.current.type != EventType.Repaint) return;
        if (edges == null) edges = Pl_lifeHud.CreateEdges(128);

        if (status.Invisible) DrawEdges(new Color(0.75f, 0.88f, 1f, 0.55f));
        if (ability.Health.Absorb > 0f) DrawEdges(new Color(0.3f, 0.65f, 1f, 0.45f));
        if (ability.IsActive && ability.Data.screenTint.a > 0f) DrawEdges(ability.Data.screenTint);
        if (status.BlindLeft > 0f) DrawMilk();
        if (status.DisarmLeft > 0f && !ability.Health.IsDead) DrawDisarmed();
        if (ability.DeniedLeft > 0f) DrawDenied();
        if (status.IsStunned) DrawStun();
    }

    // Пляма посередині на пів екрана. Наприкінці стікає вниз
    private void DrawMilk()
    {
        float gone = 1f - Mathf.Clamp01(status.BlindLeft / DripTime);
        var area = new Rect(0f, Screen.height * 0.35f * gone * gone, Screen.width, Screen.height);
        Draw(area, milk, new Color(1f, 1f, 1f, 1f - gone));
    }

    private void DrawStun()
    {
        float scale = Hud.Scale;
        float strength = Mathf.Clamp01(status.StunLeft * 2f);
        Draw(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture,
            new Color(1f, 1f, 0.9f, strength * (0.14f + 0.06f * Mathf.Sin(Time.time * 14f))));
        DrawEdges(new Color(0f, 0f, 0f, strength * 0.9f));

        Vector2 center = new Vector2(Screen.width / 2f, Screen.height * 0.3f);
        for (int i = 0; i < 6; i++)
        {
            float angle = Time.time * 3.5f + i * Mathf.PI / 3f;
            float size = (52f + 16f * Mathf.Sin(angle)) * scale;
            Vector2 place = center + new Vector2(Mathf.Cos(angle) * 210f, Mathf.Sin(angle) * 48f) * scale;
            Draw(new Rect(place.x - size / 2f, place.y - size / 2f, size, size), star, new Color(1f, 0.85f, 0.2f, strength));
        }

        Label(center.y, "Stunned", 44f * scale, new Color(1f, 1f, 1f, strength));
    }

    private void DrawDisarmed()
    {
        Label(Screen.height * 0.62f, "Disarmed: knife only for " + Mathf.CeilToInt(status.DisarmLeft), 30f * Hud.Scale, new Color(1f, 0.75f, 0.45f));
    }

    private void Label(float y, string text, float size, Color color)
    {
        style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        style.fontSize = Mathf.RoundToInt(size);
        var area = new Rect(0f, y - size, Screen.width, size * 2f);
        style.normal.textColor = new Color(0f, 0f, 0f, color.a * 0.7f);
        GUI.Label(new Rect(area.x + 2f, area.y + 2f, area.width, area.height), text, style);
        style.normal.textColor = color;
        GUI.Label(area, text, style);
    }

    private void DrawDenied()
    {
        Label(Screen.height * 0.72f, ability.Data.denied, 26f * Hud.Scale, new Color(1f, 1f, 1f, Mathf.Clamp01(ability.DeniedLeft * 2f)));
    }

    private void DrawEdges(Color color)
    {
        Draw(new Rect(0f, 0f, Screen.width, Screen.height), edges, color);
    }

    private static void Draw(Rect area, Texture texture, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(area, texture);
        GUI.color = previous;
    }
}
