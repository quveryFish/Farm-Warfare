using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// Після смерті: вибір іншого персонажа, зброї та графіті, поки йде відлік.
// Хто нічого не чіпає, перероджується сам, а хто вибирає - тисне кнопку, коли буде готовий.
[RequireComponent(typeof(UIDocument))]
public class RespawnMenu : MonoBehaviour
{
    // Спершу гравець бачить, як падає його тіло
    private const float OpenDelay = 0.9f;
    private static readonly string[] PageNames = { "character", "weapon", "graffiti" };

    [SerializeField] private Pl_life life;
    [SerializeField] private GameCatalog catalog;

    private VisualElement root;
    private VisualElement screen;
    private VisualElement panel;
    private Button respawn;
    private CharacterPage characterPage;
    private WeaponPage weaponPage;
    private GraffitiPage graffitiPage;
    private bool open;
    private float delay;

    // Ширина екрана, яку панель лишає вільною
    public static float FreeWidth { get; private set; }

    private void OnEnable()
    {
        TouchMenu.Prepare(GetComponent<UIDocument>());
        root = GetComponent<UIDocument>().rootVisualElement;
        screen = root.Q("respawn");
        panel = root.Q("respawnPanel");
        respawn = root.Q<Button>("respawnButton");
        characterPage = new CharacterPage(root.Q("characterPage"), catalog, character => { });
        weaponPage = new WeaponPage(root.Q("weaponPage"), catalog, weapon => { });
        graffitiPage = new GraffitiPage(root.Q("graffitiPage"), catalog);
        for (int i = 0; i < PageNames.Length; i++)
        {
            int index = i;
            root.Q<Button>(PageNames[i] + "Button").clicked += () => OpenPage(index);
        }
        panel.RegisterCallback<PointerDownEvent>(down => life.Waiting = true, TrickleDown.TrickleDown);
        respawn.clicked += life.TryRespawn;
        open = false;
        FreeWidth = Screen.width;
    }

    private void Update()
    {
        if (!life.IsDead)
        {
            delay = OpenDelay;
            if (open) SetOpen(false);
            return;
        }

        delay -= Time.deltaTime;
        if (!open && delay <= 0f && !life.Look.MenuOpen) SetOpen(true);
        if (!open) return;

        FreeWidth = panel.worldBound.width > 0f && root.worldBound.width > 0f
            ? Screen.width * panel.worldBound.xMin / root.worldBound.width
            : Screen.width;
        bool ready = life.RespawnIn <= 0f;
        respawn.SetEnabled(ready);
        respawn.text = ready ? "Respawn" : (life.Waiting ? "Respawn in " : "Respawning in ") + Mathf.CeilToInt(life.RespawnIn);
        if (ready && !life.Look.MenuOpen && Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) life.TryRespawn();
    }

    private void SetOpen(bool value)
    {
        open = value;
        FreeWidth = Screen.width;
        screen.EnableInClassList("hidden", !value);
        life.Look.SetCursorFree(value);
        if (value) OpenPage(0);
    }

    private void OpenPage(int index)
    {
        for (int i = 0; i < PageNames.Length; i++)
        {
            root.Q(PageNames[i] + "Page").EnableInClassList("hidden", i != index);
            root.Q(PageNames[i] + "Button").EnableInClassList("chosen", i == index);
        }
        if (index == 0) characterPage.Refresh();
        else if (index == 1) weaponPage.Refresh();
        else graffitiPage.Refresh();
    }
}
