using System;
using System.Threading.Tasks;
using UnityEngine.UIElements;

// Сторінка мережевої гри: ім'я, створити гру, приєднатися за кодом або до будь-якої відкритої
public class OnlinePage
{
    private readonly VisualElement loading;
    private readonly Label loadingText;
    private readonly Label status;
    private readonly TextField code;

    public OnlinePage(VisualElement page, VisualElement loadingScreen)
    {
        loading = loadingScreen;
        loadingText = loading.Q<Label>();
        status = page.Q<Label>("onlineStatus");
        code = page.Q<TextField>("codeField");
        code.maxLength = 8;

        var playerName = page.Q<TextField>("nameField");
        playerName.maxLength = Online.MaxNameLength;
        playerName.value = Online.PlayerName;
        playerName.RegisterValueChangedCallback(changed => Online.PlayerName = changed.newValue);

        page.Q<Button>("createButton").clicked += () => Enter("Creating a game...", Online.Create);
        page.Q<Button>("quickButton").clicked += () => Enter("Looking for a game...", Online.QuickJoin);
        page.Q<Button>("joinButton").clicked += JoinByCode;
        ShowStatus(Online.Notice);
    }

    private void JoinByCode()
    {
        if (string.IsNullOrWhiteSpace(code.value))
        {
            ShowStatus("Enter the game code first.");
            return;
        }
        Enter("Joining...", () => Online.Join(code.value));
    }

    private async void Enter(string progress, Func<Task<bool>> open)
    {
        ShowStatus("");
        loadingText.text = progress;
        loading.RemoveFromClassList("hidden");
        // Коли вдалося, карта вже завантажується і меню зникне саме
        if (await open()) return;
        loading.AddToClassList("hidden");
        ShowStatus(Online.Notice);
    }

    private void ShowStatus(string text)
    {
        status.text = text;
        status.EnableInClassList("hidden", string.IsNullOrEmpty(text));
    }
}