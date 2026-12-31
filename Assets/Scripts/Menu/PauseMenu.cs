using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

// Пауза в грі (Esc): продовжити, налаштування, вийти в головне меню.
// Час не зупиняється, бо в грі з іншими гравцями це неможливо.
[RequireComponent(typeof(UIDocument))]
public class PauseMenu : MonoBehaviour
{
    [SerializeField] private Pl_cameraMove look;
    [SerializeField] private string menuScene = "MainMenu";

    private VisualElement screen;
    private VisualElement settings;

    private void OnEnable()
    {
        TouchMenu.Prepare(GetComponent<UIDocument>());
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;
        screen = root.Q("pause");
        settings = root.Q("settingsPage");
        new SettingsPanel(settings);
        root.Q<Button>("continueButton").clicked += () => SetOpen(false);
        root.Q<Button>("settingsButton").clicked += () => settings.ToggleInClassList("hidden");
        root.Q<Button>("menuButton").clicked += () => SceneManager.LoadScene(menuScene);
    }

    private void Update()
    {
        if (KeyBindings.Listening) return;
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) SetOpen(!look.MenuOpen);
    }

    public void Open()
    {
        SetOpen(true);
    }

    private void SetOpen(bool open)
    {
        look.SetMenuOpen(open);
        screen.EnableInClassList("hidden", !open);
        settings.AddToClassList("hidden");
    }
}
