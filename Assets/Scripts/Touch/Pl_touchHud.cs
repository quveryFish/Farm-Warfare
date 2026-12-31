using System;
using UnityEngine;

// Малює стік і кнопки для гри пальцями
[RequireComponent(typeof(Pl_touchControls), typeof(Pl_ability))]
public class Pl_touchHud : MonoBehaviour
{
    [Serializable]
    private struct Icon
    {
        public TouchButton button;
        public Texture2D image;
    }

    private static readonly Color Accent = new Color(0.86f, 0.5f, 0.15f);
    private static readonly Color Active = new Color(0.35f, 0.75f, 0.3f);

    [SerializeField] private Texture2D disc;
    [SerializeField] private Texture2D ring;
    [SerializeField] private Icon[] icons;

    private readonly Texture2D[] images = new Texture2D[Pl_touchControls.ButtonCount];
    private Pl_touchControls controls;
    private Pl_ability ability;
    private Pl_disguise disguise;
    private Pl_weapons weapons;
    private Pl_vault vault;
    private GUIStyle style;

    private void Awake()
    {
        controls = GetComponent<Pl_touchControls>();
        ability = GetComponent<Pl_ability>();
        disguise = GetComponent<Pl_disguise>();
        weapons = GetComponent<Pl_weapons>();
        vault = GetComponent<Pl_vault>();
        foreach (Icon icon in icons) images[(int)icon.button] = icon.image;
        useGUILayout = false;
        if (!TouchInput.Enabled) enabled = false;
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !controls.Active) return;
        style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        for (int i = 0; i < Pl_touchControls.ButtonCount; i++)
            if (controls.IsVisible((TouchButton)i)) DrawButton((TouchButton)i);
        if (!ability.Health.IsDead) DrawStick();
    }

    private void DrawStick()
    {
        float size = controls.StickSize;
        Draw(controls.StickCenter, size, disc, new Color(0f, 0f, 0f, 0.22f));
        Draw(controls.StickCenter, size, ring, controls.Sprinting ? Accent : new Color(1f, 1f, 1f, 0.4f));
        Draw(controls.StickKnob, size * 0.42f, disc, new Color(1f, 1f, 1f, controls.StickHeld ? 0.75f : 0.4f));
    }

    private void DrawButton(TouchButton button)
    {
        Vector2 center = controls.Place(button, out float radius);
        if (controls.IsDown(button)) radius *= 0.93f;
        bool chosen = controls.IsOn(button)
            || (disguise.IsArmed && button == TouchButton.Weapon1 + weapons.CurrentSlot)
            || (button == TouchButton.Jump && vault.PromptVisible);

        Color back = chosen ? Accent : Color.black;
        back.a = chosen ? 0.7f : 0.38f;
        Draw(center, radius, disc, back);
        Draw(center, radius, ring, new Color(1f, 1f, 1f, controls.IsDown(button) ? 0.95f : 0.5f));

        float strength = 0.95f;
        string text = null;
        Texture2D image = images[(int)button];
        switch (button)
        {
            case TouchButton.Ability:
                image = ability.Data.icon;
                text = DrawAbility(center, radius, ref strength);
                break;
            case TouchButton.Disguise when disguise.HideCooldown > 0f:
                text = Mathf.CeilToInt(disguise.HideCooldown).ToString();
                strength = 0.25f;
                break;
            case TouchButton.Weapon1:
            case TouchButton.Weapon2:
            case TouchButton.Weapon3:
                text = (button - TouchButton.Weapon1 + 1).ToString();
                break;
        }

        if (image != null) Draw(center, radius * 0.58f, image, new Color(1f, 1f, 1f, strength));
        if (text != null) Label(center, radius, text);
    }

    // Коло всередині кнопки росте, поки здібність відновлюється. Повертає секунди, які показати поверх іконки
    private string DrawAbility(Vector2 center, float radius, ref float strength)
    {
        Ability data = ability.Data;
        if (ability.IsActive)
        {
            Draw(center, radius * Mathf.Clamp01(ability.ActiveLeft / data.duration), disc,
                new Color(Active.r, Active.g, Active.b, 0.6f));
            strength = 0.4f;
            return Mathf.CeilToInt(ability.ActiveLeft).ToString();
        }
        if (ability.RechargeLeft > 0f)
            Draw(center, radius * (1f - ability.RechargeLeft / data.cooldown), disc, new Color(1f, 1f, 1f, 0.18f));
        if (ability.Charges == 0)
        {
            strength = 0.25f;
            return Mathf.CeilToInt(ability.RechargeLeft).ToString();
        }
        if (data.charges > 1)
            Label(center + new Vector2(radius, -radius) * 0.72f, radius * 0.7f, ability.Charges.ToString());
        return null;
    }

    private void Label(Vector2 center, float radius, string text)
    {
        style.fontSize = Mathf.RoundToInt(radius * 0.75f);
        var area = new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f);
        style.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
        GUI.Label(new Rect(area.x + 2f, area.y + 2f, area.width, area.height), text, style);
        style.normal.textColor = Color.white;
        GUI.Label(area, text, style);
    }

    private static void Draw(Vector2 center, float radius, Texture texture, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f), texture);
        GUI.color = previous;
    }
}
