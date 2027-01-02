using UnityEngine;

// Тимчасові підказки до маскування, поки в грі немає свого HUD
[RequireComponent(typeof(Pl_disguise))]
public class Pl_disguiseHud : MonoBehaviour
{

    [SerializeField] private Pl_cameraMove look;

    private Pl_disguise disguise;
    private GUIStyle style;
    private string animalKeys;
    private string extraKeys;

    private void Awake()
    {
        disguise = GetComponent<Pl_disguise>();
        // На телефоні клавіш немає, усе видно на самих кнопках
        if (TouchInput.Enabled) enabled = false;
    }

    private void OnEnable()
    {
        ShowKeys();
        KeyBindings.Changed += ShowKeys;
    }

    private void OnDisable()
    {
        KeyBindings.Changed -= ShowKeys;
    }

    private void ShowKeys()
    {
        extraKeys = "[" + KeyBindings.MainKeyName(KeyBindings.Row.Emote) + "] emotes   ["
            + KeyBindings.MainKeyName(KeyBindings.Row.Graffiti) + "] graffiti";
        animalKeys = "[1] [2] [3] or shoot - draw a weapon\n[E] eat   [V] sound   ["
            + KeyBindings.MainKeyName(KeyBindings.Row.Crouch) + "] lie down\n["
            + KeyBindings.MainKeyName(KeyBindings.Row.Sprint) + "] sprint   [Space] jump   " + extraKeys;
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || look.MenuOpen || !disguise.enabled) return;

        string text;
        if (disguise.IsAnimal) text = animalKeys;
        else if (!disguise.IsArmed) return;
        else if (disguise.HideCooldown > 0f) text = "You can hide in " + Mathf.CeilToInt(disguise.HideCooldown) + " s   " + extraKeys;
        else text = "[T] become an animal   " + extraKeys;

        float scale = Screen.height / 1080f;
        style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerLeft, wordWrap = false };
        style.fontSize = Mathf.RoundToInt(24f * scale);
        var area = new Rect(40f * scale, Screen.height - 190f * scale, 900f * scale, 150f * scale);
        style.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
        GUI.Label(new Rect(area.x + 2f * scale, area.y + 2f * scale, area.width, area.height), text, style);
        style.normal.textColor = Color.white;
        GUI.Label(area, text, style);
    }
}
