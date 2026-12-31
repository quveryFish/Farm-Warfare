using UnityEngine;

// Тимчасовий інтерфейс здібності внизу посередині: іконка, клавіша, заряди, відновлення
[RequireComponent(typeof(Pl_ability))]
public class Pl_abilityHud : MonoBehaviour
{
    private static readonly Color Ready = new Color(1f, 0.62f, 0.2f);
    private static readonly Color Active = new Color(0.45f, 0.9f, 0.4f);

    [SerializeField] private Pl_cameraMove look;

    private Pl_ability ability;
    private GUIStyle style;
    private string key;

    private void Awake()
    {
        ability = GetComponent<Pl_ability>();
        // Те саме показує сенсорна кнопка
        if (TouchInput.Enabled) enabled = false;
    }

    private void OnEnable()
    {
        ShowKey();
        KeyBindings.Changed += ShowKey;
    }

    private void OnDisable()
    {
        KeyBindings.Changed -= ShowKey;
    }

    private void ShowKey()
    {
        key = "[" + KeyBindings.MainKeyName(KeyBindings.Row.Ability) + "] ";
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || look.MenuOpen || ability.Health.IsDead) return;
        float scale = Screen.height / 1080f;
        style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };

        Ability data = ability.Data;
        float size = 88f * scale;
        var box = new Rect((Screen.width - size) / 2f, Screen.height - 146f * scale, size, size);
        bool usable = ability.Charges > 0 || ability.IsActive;

        Fill(box, new Color(0f, 0f, 0f, 0.55f));
        if (ability.IsActive) FillPart(box, ability.ActiveLeft / data.duration, new Color(Active.r, Active.g, Active.b, 0.45f));
        else if (ability.RechargeLeft > 0f) FillPart(box, 1f - ability.RechargeLeft / data.cooldown, new Color(1f, 1f, 1f, 0.16f));

        float margin = 10f * scale;
        Draw(new Rect(box.x + margin, box.y + margin, size - margin * 2f, size - margin * 2f), data.icon,
            new Color(1f, 1f, 1f, usable ? 1f : 0.35f));
        if (usable) Frame(box, 3f * scale, ability.IsActive ? Active : Ready);

        if (ability.IsActive) Label(box, Mathf.CeilToInt(ability.ActiveLeft).ToString(), 40f * scale);
        else if (!usable) Label(box, Mathf.CeilToInt(ability.RechargeLeft).ToString(), 40f * scale);
        if (data.charges > 1)
            Label(new Rect(box.xMax - 28f * scale, box.y - 2f * scale, 28f * scale, 30f * scale), ability.Charges.ToString(), 22f * scale);
        Label(new Rect(box.x - 200f * scale, box.yMax + 4f * scale, size + 400f * scale, 32f * scale), key + data.title, 22f * scale);
    }

    private void Label(Rect area, string text, float size)
    {
        style.fontSize = Mathf.RoundToInt(size);
        style.normal.textColor = new Color(0f, 0f, 0f, 0.75f);
        GUI.Label(new Rect(area.x + size * 0.06f, area.y + size * 0.06f, area.width, area.height), text, style);
        style.normal.textColor = Color.white;
        GUI.Label(area, text, style);
    }

    // Заповнює квадрат знизу вгору
    private static void FillPart(Rect box, float part, Color color)
    {
        float height = box.height * Mathf.Clamp01(part);
        Fill(new Rect(box.x, box.yMax - height, box.width, height), color);
    }

    private static void Frame(Rect box, float width, Color color)
    {
        Fill(new Rect(box.x, box.y, box.width, width), color);
        Fill(new Rect(box.x, box.yMax - width, box.width, width), color);
        Fill(new Rect(box.x, box.y + width, width, box.height - width * 2f), color);
        Fill(new Rect(box.xMax - width, box.y + width, width, box.height - width * 2f), color);
    }

    private static void Fill(Rect area, Color color)
    {
        Draw(area, Texture2D.whiteTexture, color);
    }

    private static void Draw(Rect area, Texture texture, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(area, texture);
        GUI.color = previous;
    }
}
