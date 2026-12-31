using UnityEngine;
using Screen = UnityEngine.Device.Screen;

// Розмір і межі ігрового інтерфейсу. На телефоні він трохи більший і не залазить під виріз камери
public static class Hud
{
    public static float Scale => Screen.height / 1080f * (TouchInput.Enabled ? 1.12f : 1f);

    // Безпечна частина екрана в координатах GUI, де y росте вниз
    public static Rect Area
    {
        get
        {
            Rect safe = Screen.safeArea;
            return new Rect(safe.x, Screen.height - safe.yMax, safe.width, safe.height);
        }
    }
}
