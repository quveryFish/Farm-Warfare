using UnityEngine;
using Application = UnityEngine.Device.Application;

// Чи грають пальцями. Device.Application розуміє і телефон, і Device Simulator у редакторі
public static class TouchInput
{
    public static bool Enabled { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Detect()
    {
        Enabled = Application.isMobilePlatform;
        if (!Enabled) return;
        // Без цього телефон тримає 30 кадрів і гасить екран посеред гри. Браузер частоту кадрів вибирає сам
        if (Application.platform != RuntimePlatform.WebGLPlayer) UnityEngine.Application.targetFrameRate = 60;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
    }
}
