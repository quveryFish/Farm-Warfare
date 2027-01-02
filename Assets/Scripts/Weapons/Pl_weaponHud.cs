using UnityEngine;

// Тимчасовий інтерфейс для тестів: приціл, набої, позначка влучання, оптика.
// Коли буде справжній HUD, цей компонент можна просто прибрати.
[RequireComponent(typeof(Pl_weapons))]
public class Pl_weaponHud : MonoBehaviour
{
    private const float HitTime = 0.35f;

    [SerializeField] private Camera playerCamera;

    private Pl_weapons weapons;
    private Texture2D scopeTexture;
    private GUIStyle ammoStyle;
    private GUIStyle textStyle;
    private GUIStyle damageStyle;
    private float hitTimer;
    private float hitDamage;
    private Color hitColor;

    private void Awake()
    {
        weapons = GetComponent<Pl_weapons>();
    }

    private void OnEnable()
    {
        weapons.HitLanded += OnHit;
    }

    private void OnDisable()
    {
        weapons.HitLanded -= OnHit;
    }

    private void OnDestroy()
    {
        if (scopeTexture != null) Destroy(scopeTexture);
    }

    private void Update()
    {
        hitTimer -= Time.deltaTime;
    }

    private void OnHit(float damage, bool head, bool killed)
    {
        // Влучання підряд додаються в одне число
        hitDamage = hitTimer > 0f ? hitDamage + damage : damage;
        hitTimer = HitTime;
        hitColor = killed ? Color.red : head ? Color.yellow : Color.white;
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || weapons.Holstered) return;
        CreateStyles();

        float scale = Hud.Scale;
        Vector2 center = new Vector2(Screen.width, Screen.height) / 2f;
        WeaponData data = weapons.Weapon;

        if (data.scoped && weapons.AimProgress > 0.9f) DrawScope(center);
        else if (!weapons.MenuOpen && !weapons.Locked) DrawCrosshair(center, scale, data);

        if (hitTimer > 0f) DrawHit(center, scale);
        DrawAmmo(scale, data);
    }

    private void DrawCrosshair(Vector2 center, float scale, WeaponData data)
    {
        float alpha = 1f - weapons.AimProgress;
        if (alpha <= 0.01f) return;

        Color color = new Color(1f, 1f, 1f, 0.9f * alpha);
        float thickness = Mathf.Max(2f * scale, 1f);
        if (data.IsMelee)
        {
            Fill(center.x - thickness, center.y - thickness, thickness * 2f, thickness * 2f, color);
            return;
        }

        // Відступ рисок дорівнює справжньому розкиду на екрані
        float gap = Mathf.Tan(weapons.Spread * Mathf.Deg2Rad)
            / Mathf.Tan(playerCamera.fieldOfView * 0.5f * Mathf.Deg2Rad) * center.y;
        float length = 10f * scale;
        Fill(center.x - gap - length, center.y - thickness / 2f, length, thickness, color);
        Fill(center.x + gap, center.y - thickness / 2f, length, thickness, color);
        Fill(center.x - thickness / 2f, center.y - gap - length, thickness, length, color);
        Fill(center.x - thickness / 2f, center.y + gap, thickness, length, color);
    }

    private void DrawHit(Vector2 center, float scale)
    {
        Color color = hitColor;
        color.a = Mathf.Clamp01(hitTimer / HitTime * 2f);

        Matrix4x4 matrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(45f, center);
        float inner = 8f * scale;
        float length = 12f * scale;
        float thickness = Mathf.Max(3f * scale, 1f);
        Fill(center.x - inner - length, center.y - thickness / 2f, length, thickness, color);
        Fill(center.x + inner, center.y - thickness / 2f, length, thickness, color);
        Fill(center.x - thickness / 2f, center.y - inner - length, thickness, length, color);
        Fill(center.x - thickness / 2f, center.y + inner, thickness, length, color);
        GUI.matrix = matrix;

        damageStyle.fontSize = Mathf.RoundToInt(30f * scale);
        damageStyle.normal.textColor = color;
        GUI.Label(new Rect(center.x + 30f * scale, center.y - 50f * scale, 200f * scale, 40f * scale),
            Mathf.RoundToInt(hitDamage).ToString(), damageStyle);
    }

    private void DrawAmmo(float scale, WeaponData data)
    {
        float width = 500f * scale;
        float x = Hud.Area.xMax - width - 40f * scale;
        // На телефоні внизу праворуч кнопки
        float y = TouchInput.Enabled ? Hud.Area.y + 24f * scale : Hud.Area.yMax - 130f * scale;
        ammoStyle.fontSize = Mathf.RoundToInt(48f * scale);
        textStyle.fontSize = Mathf.RoundToInt(24f * scale);

        GUI.Label(new Rect(x, y, width, 34f * scale), data.displayName, textStyle);
        if (data.IsMelee) return;

        string reserve = weapons.InfiniteReserve ? "\u221E" : weapons.Reserve.ToString();
        string ammo = weapons.IsReloading && !data.reloadOneByOne
            ? "Reloading..."
            : weapons.Ammo + " / " + reserve;
        GUI.Label(new Rect(x, y + 34f * scale, width, 64f * scale), ammo, ammoStyle);
    }

    private void DrawScope(Vector2 center)
    {
        if (scopeTexture == null) scopeTexture = CreateScopeTexture(512);

        float size = Screen.height;
        float side = (Screen.width - size) / 2f;
        Fill(0f, 0f, side + 1f, size, Color.black);
        Fill(side + size - 1f, 0f, side + 1f, size, Color.black);
        GUI.DrawTexture(new Rect(side, 0f, size, size), scopeTexture);
        Fill(side, center.y - 0.5f, size, 1f, Color.black);
        Fill(center.x - 0.5f, 0f, 1f, size, Color.black);
    }

    // Чорний квадрат із прозорим колом посередині
    private static Texture2D CreateScopeTexture(int size)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        float middle = (size - 1) / 2f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float distance = new Vector2(x - middle, y - middle).magnitude / middle;
            pixels[y * size + x] = new Color(0f, 0f, 0f, Mathf.InverseLerp(0.92f, 0.96f, distance));
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }

    private void CreateStyles()
    {
        if (ammoStyle != null) return;
        ammoStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight, fontStyle = FontStyle.Bold };
        ammoStyle.normal.textColor = Color.white;
        textStyle = new GUIStyle(ammoStyle) { fontStyle = FontStyle.Normal };
        damageStyle = new GUIStyle(ammoStyle) { alignment = TextAnchor.MiddleLeft };
    }

    private static void Fill(float x, float y, float width, float height, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture);
        GUI.color = previous;
    }
}
