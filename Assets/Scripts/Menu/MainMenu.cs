using UnityEngine;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

// Головне меню: гра, сторінки персонажа, зброї, графіті та налаштувань. Вибір одразу записується в PlayerChoice.
[RequireComponent(typeof(UIDocument))]
public class MainMenu : MonoBehaviour
{
    private static readonly string[] PageNames = { "character", "weapon", "graffiti", "settings", "online" };
    private const int WeaponPageIndex = 1;
    private const int GraffitiPageIndex = 2;
    private const int OnlinePageIndex = 4;

    [SerializeField] private GameCatalog catalog;
    [SerializeField] private MenuStage stage;

    private VisualElement root;
    private CharacterPage characterPage;
    private WeaponPage weaponPage;
    private GraffitiPage graffitiPage;
    private int page;

    private void OnEnable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        TouchMenu.Prepare(GetComponent<UIDocument>());
        root = GetComponent<UIDocument>().rootVisualElement;
        characterPage = new CharacterPage(root.Q("characterPage"), catalog, ShowOnStage);
        graffitiPage = new GraffitiPage(root.Q("graffitiPage"), catalog);
        weaponPage = new WeaponPage(root.Q("weaponPage"), catalog,
            weapon => stage.ShowWeapon(weapon, PlayerChoice.Mods(weapon)));
        new SettingsPanel(root.Q("settingsPage"));
        var online = new OnlinePage(root.Q("onlinePage"), root.Q("loading"), () => OpenPage(OnlinePageIndex));

        for (int i = 0; i < PageNames.Length; i++)
        {
            int index = i;
            root.Q<Button>(PageNames[i] + "Button").clicked += () => OpenPage(index);
        }
        root.Q<Button>("playButton").clicked += online.Play;
        root.Q<Button>("quitButton").clicked += Quit;
        // На iPhone і в браузері гра сама себе не закриває
        bool canQuit = Application.platform != RuntimePlatform.IPhonePlayer && Application.platform != RuntimePlatform.WebGLPlayer;
        root.Q("quitButton").EnableInClassList("hidden", !canQuit);

        // Тягнемо мишею по вільному місцю - крутиться те, що на сцені
        VisualElement area = root.Q("stageArea");
        area.RegisterCallback<PointerDownEvent>(down => area.CapturePointer(down.pointerId));
        area.RegisterCallback<PointerUpEvent>(up => area.ReleasePointer(up.pointerId));
        area.RegisterCallback<PointerMoveEvent>(moved =>
        {
            if (area.HasPointerCapture(moved.pointerId)) stage.Turn(-moved.deltaPosition.x * 0.4f, page == WeaponPageIndex);
        });

        // Після розриву зв'язку одразу видно, що сталося
        OpenPage(string.IsNullOrEmpty(Online.Notice) ? 0 : OnlinePageIndex);
    }

    private void OpenPage(int index)
    {
        page = index;
        for (int i = 0; i < PageNames.Length; i++)
        {
            root.Q(PageNames[i] + "Page").EnableInClassList("hidden", i != index);
            root.Q(PageNames[i] + "Button").EnableInClassList("chosen", i == index);
        }

        if (index == WeaponPageIndex)
        {
            weaponPage.Refresh();
            return;
        }
        if (index == GraffitiPageIndex) graffitiPage.Refresh();
        characterPage.Refresh();
        stage.FocusCharacter();
    }

    private void ShowOnStage(CharacterData character)
    {
        WeaponData weapon = PlayerChoice.Weapon(catalog, WeaponSlot.Main);
        stage.ShowCharacter(character, weapon, PlayerChoice.Mods(weapon));
    }

    private static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
