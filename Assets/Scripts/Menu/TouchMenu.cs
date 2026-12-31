using UnityEngine;
using UnityEngine.UIElements;
using Screen = UnityEngine.Device.Screen;

// Підлаштовує меню під телефон: більші елементи й відступи від вирізу камери.
// Викликати до пошуку елементів. Решта відмінностей - у Menu.uss, клас touch
public static class TouchMenu
{
    public static void Prepare(UIDocument document)
    {
        if (!TouchInput.Enabled) return;
        // Копія, щоб не змінити спільний ассет
        PanelSettings panel = Object.Instantiate(document.panelSettings);
        panel.referenceResolution = new Vector2Int(1600, 900);
        document.panelSettings = panel;

        VisualElement root = document.rootVisualElement;
        root.AddToClassList("touch");
        root.RegisterCallback<GeometryChangedEvent>(changed => AvoidCutout(root));
    }

    private static void AvoidCutout(VisualElement root)
    {
        if (Screen.width <= 0) return;
        Rect safe = Screen.safeArea;
        float scale = root.layout.width / Screen.width;
        root.style.paddingLeft = safe.xMin * scale;
        root.style.paddingRight = (Screen.width - safe.xMax) * scale;
        root.style.paddingTop = (Screen.height - safe.yMax) * scale;
        root.style.paddingBottom = safe.yMin * scale;
    }
}
