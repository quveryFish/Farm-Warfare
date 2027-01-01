using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

// Головне меню: сторінки персонажа, зброї та налаштувань. Вибір одразу записується в PlayerChoice.
[RequireComponent(typeof(UIDocument))]
public class MainMenu : MonoBehaviour
{
    private static readonly string[] PageNames = { "character", "weapon", "settings", "online" };
    private const int WeaponPageIndex = 1;
    private const int OnlinePageIndex = 3;

    [SerializeField] private GameCatalog catalog;
    [SerializeField] private MenuStage stage;
    [SerializeField] private string gameScene = "Farm";

    private VisualElement root;
    private VisualElement characters;
    private WeaponPage weaponPage;
    private int page;

    private void OnEnable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        TouchMenu.Prepare(GetComponent<UIDocument>());
        root = GetComponent<UIDocument>().rootVisualElement;
        characters = root.Q("characters");
        weaponPage = new WeaponPage(root.Q("weaponPage"), catalog,
            weapon => stage.ShowWeapon(weapon, PlayerChoice.Mods(weapon)));
        new SettingsPanel(root.Q("settingsPage"));
        new OnlinePage(root.Q("onlinePage"), root.Q("loading"));

        for (int i = 0; i < PageNames.Length; i++)
        {
            int index = i;
            root.Q<Button>(PageNames[i] + "Button").clicked += () => OpenPage(index);
        }
        root.Q<Button>("playButton").clicked += Play;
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
        ShowCharacters();
        stage.FocusCharacter();
    }

    private void ShowCharacters()
    {
        CharacterData current = PlayerChoice.Character(catalog);
        characters.Clear();
        foreach (CharacterData character in catalog.characters)
        {
            var card = new Button(() =>
            {
                PlayerChoice.SetCharacter(character);
                ShowCharacters();
            });
            card.AddToClassList("choice");
            card.AddToClassList("card");
            card.EnableInClassList("chosen", character == current);
            card.Add(new Image { image = character.icon, pickingMode = PickingMode.Ignore });
            card.Add(new Label(character.displayName) { pickingMode = PickingMode.Ignore });
            characters.Add(card);
        }

        Ability ability = current.ability;
        root.Q("abilityIcon").style.backgroundImage = ability.icon;
        root.Q<Label>("abilityTitle").text = ability.title;
        root.Q<Label>("abilityDescription").text = ability.description;
        root.Q<Label>("characterHealth").text = current.maxHealth + " HP";

        WeaponData weapon = PlayerChoice.Weapon(catalog, WeaponSlot.Main);
        stage.ShowCharacter(current, weapon, PlayerChoice.Mods(weapon));
    }

    private void Play()
    {
        root.Q("loading").RemoveFromClassList("hidden");
        SceneManager.LoadSceneAsync(gameScene);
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
