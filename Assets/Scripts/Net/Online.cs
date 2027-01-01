using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Вхід у гру з іншими: створити, приєднатися за кодом або до будь-якої відкритої.
// Гравці з'єднуються через сервери Unity, а саму гру веде комп'ютер того, хто її створив.
public static class Online
{
    public const int MaxPlayers = 8;
    public const int MaxNameLength = 16;
    private const string GameScene = "Farm";
    private const string MenuScene = "MainMenu";
    private const string NameKey = "FarmWarfare.Name";

    private static NetworkManager manager;
    private static ISession session;
    private static Task closing = Task.CompletedTask;
    private static bool busy;

    // Чому не вдалося зайти або чому гравець знову в меню
    public static string Notice { get; set; } = "";
    public static string Code => session != null ? session.Code : "";
    public static bool IsOn => manager != null && manager.IsListening;
    // Чужа гра: тваринами керує той, хто її створив
    public static bool IsGuest => IsOn && !manager.IsServer;
    public static bool InGame => SceneManager.GetActiveScene().name == GameScene;

    public static string PlayerName
    {
        get
        {
            string saved = PlayerPrefs.GetString(NameKey, "").Trim();
            return saved.Length > 0 ? saved : "Player";
        }
        set
        {
            string trimmed = value.Trim();
            PlayerPrefs.SetString(NameKey, trimmed.Substring(0, Mathf.Min(trimmed.Length, MaxNameLength)));
        }
    }

    // Без перезавантаження домену статичні поля пережили б вихід із Play Mode
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        manager = null;
        session = null;
        closing = Task.CompletedTask;
        busy = false;
        Notice = "";
    }

    public static Task<bool> Create()
    {
        return Enter(async () => await MultiplayerService.Instance.CreateSessionAsync(HostOptions()));
    }

    public static Task<bool> Join(string code)
    {
        JoinSessionOptions options = new JoinSessionOptions().WithNetworkOptions(Protocol());
        return Enter(() => MultiplayerService.Instance.JoinSessionByCodeAsync(code.Trim().ToUpperInvariant(), options));
    }

    // Якщо відкритих ігор немає, створює свою
    public static Task<bool> QuickJoin()
    {
        return Enter(() => MultiplayerService.Instance.MatchmakeSessionAsync(
            new QuickJoinOptions { CreateSession = true }, HostOptions()));
    }

    private static SessionOptions HostOptions()
    {
        return new SessionOptions { MaxPlayers = MaxPlayers }.WithRelayNetwork().WithNetworkOptions(Protocol());
    }

    private static async Task<bool> Enter(Func<Task<ISession>> open)
    {
        if (busy) return false;
        busy = true;
        Notice = "";
        try
        {
            await closing;
            await SignIn();
            PrepareManager();
            session = await open();
            // Гості завантажать карту самі, щойно з'єднаються
            if (session.IsHost) manager.SceneManager.LoadScene(GameScene, LoadSceneMode.Single);
            return true;
        }
        catch (Exception error)
        {
            Debug.LogWarning("Online: " + error);
            Notice = Explain(error);
            session = null;
            if (IsOn) manager.Shutdown();
            return false;
        }
        finally
        {
            busy = false;
        }
    }

    // Обліковий запис не потрібен: Unity сама видає гравцеві анонімний номер
    private static async Task SignIn()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized)
        {
            var options = new InitializationOptions();
            // Щоб запустити дві гри на одному комп'ютері: -profile second
            string profile = Argument("-profile");
            if (profile != null) options.SetProfile(profile);
            await UnityServices.InitializeAsync(options);
        }
        if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
    }

    private static void PrepareManager()
    {
        if (manager != null) return;
        manager = Object.Instantiate(Resources.Load<NetworkManager>("NetworkManager"));
        manager.name = "NetworkManager";
        Object.DontDestroyOnLoad(manager.gameObject);
        manager.GetComponent<UnityTransport>().UseWebSockets = UseWebSockets;
        manager.OnClientStopped += OnStopped;
    }

    // Браузер уміє лише WebSocket, решті швидше через UDP
    private static bool UseWebSockets => Application.platform == RuntimePlatform.WebGLPlayer || HasArgument("-websockets");

    private static NetworkOptions Protocol()
    {
        return new NetworkOptions { RelayProtocol = UseWebSockets ? RelayProtocol.WSS : RelayProtocol.DTLS };
    }

    private static void OnStopped(bool wasHost)
    {
        // Сесії вже немає - гравець вийшов сам. А під час входу про помилку розкаже Enter
        if (session != null && !busy) Leave(wasHost ? "Connection to the server was lost." : "The host has ended the game.");
    }

    // Повертає в меню і з мережевої гри, і зі звичайної
    public static void Leave(string notice = "")
    {
        Notice = notice;
        ISession old = session;
        session = null;
        if (old != null) closing = Close(old);
        SceneManager.LoadScene(MenuScene);
    }

    private static async Task Close(ISession old)
    {
        try
        {
            // Без того, хто вів гру, вона не триває, тож закриваємо її для всіх
            if (old.IsHost) await old.AsHost().DeleteAsync();
            else await old.LeaveAsync();
        }
        catch (Exception error)
        {
            // Гру вже закрито з іншого боку
            Debug.Log("Online: " + error.Message);
        }
        // Мережу зупиняє сама сесія, а це - на випадок, якщо вона не змогла
        if (IsOn && !manager.ShutdownInProgress) manager.Shutdown();
        while (manager != null && manager.ShutdownInProgress) await Task.Yield();
    }

    private static string Explain(Exception error)
    {
        if (error is SessionException problem)
        {
            switch (problem.Error)
            {
                case SessionError.SessionNotFound:
                case SessionError.SessionDeleted:
                case SessionError.InvalidParameter:
                    return "No game found with this code.";
                // Літери, яких у кодах не буває, SDK відкидає без окремого виду помилки
                case SessionError.Unknown when problem.Message.Contains("session code"):
                    return "No game found with this code.";
                case SessionError.Forbidden:
                    return "This game is full.";
                case SessionError.RateLimitExceeded:
                    return "Too many attempts. Wait a few seconds and try again.";
            }
        }
        return Application.internetReachability == NetworkReachability.NotReachable
            ? "No internet connection."
            : "Could not connect. Please try again.";
    }

    private static bool HasArgument(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;

    private static string Argument(string name)
    {
        string[] all = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(all, name);
        return index >= 0 && index + 1 < all.Length ? all[index + 1] : null;
    }
}