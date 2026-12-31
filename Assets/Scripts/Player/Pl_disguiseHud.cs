using UnityEngine;

// Тимчасові підказки до маскування, поки в грі немає свого HUD
[RequireComponent(typeof(Pl_disguise))]
public class Pl_disguiseHud : MonoBehaviour
{
    private const string AnimalKeys =
        "[1] [2] [3] або постріл - дістати зброю\n[E] їсти   [V] голос   [C] лягти\n[Shift] біг   [Space] стрибок";

    [SerializeField] private Pl_cameraMove look;

    private Pl_disguise disguise;
    private GUIStyle style;

    private void Awake()
    {
        disguise = GetComponent<Pl_disguise>();
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || look.MenuOpen || !disguise.enabled) return;

        string text;
        if (disguise.IsAnimal) text = AnimalKeys;
        else if (!disguise.IsArmed) return;
        else if (disguise.HideCooldown > 0f) text = "Сховатися можна через " + Mathf.CeilToInt(disguise.HideCooldown) + " с";
        else text = "[T] стати твариною";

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
