using UnityEngine;

// Малює колесо емоцій
[RequireComponent(typeof(Pl_emote))]
public class Pl_emoteHud : MonoBehaviour
{
    private static readonly Color Accent = new Color(0.86f, 0.5f, 0.15f);

    [SerializeField] private Texture2D disc;
    [SerializeField] private Texture2D ring;

    private Pl_emote emote;
    private GUIStyle style;

    private void Awake()
    {
        emote = GetComponent<Pl_emote>();
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !emote.WheelOpen) return;
        style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        float scale = Hud.Scale;
        EmoteData[] all = emote.Catalog.emotes;
        var middle = new Vector2(Screen.width, Screen.height) / 2f;
        Draw(middle, 365f * scale, disc, new Color(0.08f, 0.05f, 0.04f, 0.55f));

        for (int i = 0; i < all.Length; i++)
        {
            bool chosen = i == emote.Selected;
            Vector2 place = Pl_emote.ItemPlace(i, all.Length);
            float radius = Pl_emote.ItemRadius * scale * (chosen ? 1.12f : 1f);
            Color back = chosen ? Accent : Color.black;
            back.a = chosen ? 0.85f : 0.45f;
            Draw(place, radius, disc, back);
            Draw(place, radius, ring, new Color(1f, 1f, 1f, chosen ? 1f : 0.4f));
            Draw(place, radius * 0.92f, all[i].icon, Color.white);
        }

        string text = emote.Selected >= 0 ? all[emote.Selected].title : "Emotes";
        style.fontSize = Mathf.RoundToInt(34f * scale);
        var area = new Rect(middle.x - 150f * scale, middle.y - 30f * scale, 300f * scale, 60f * scale);
        style.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
        GUI.Label(new Rect(area.x + 2f, area.y + 2f, area.width, area.height), text, style);
        style.normal.textColor = Color.white;
        GUI.Label(area, text, style);
    }

    private static void Draw(Vector2 center, float radius, Texture texture, Color color)
    {
        if (texture == null) return;
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f), texture);
        GUI.color = previous;
    }
}
