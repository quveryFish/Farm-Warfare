using UnityEngine;
using UnityEngine.UIElements;

// Сторінка "Графіті": трафарет і колір власного малюнка
public class GraffitiPage
{
    private readonly GameCatalog catalog;
    private readonly VisualElement images;
    private readonly VisualElement colors;

    public GraffitiPage(VisualElement root, GameCatalog catalog)
    {
        this.catalog = catalog;
        images = root.Q("graffitiImages");
        colors = root.Q("graffitiColors");
    }

    public void Refresh()
    {
        int chosen = PlayerChoice.GraffitiImage(catalog);
        Color color = Graffiti.Colors[PlayerChoice.GraffitiColor];
        images.Clear();
        for (int i = 0; i < catalog.graffiti.Length; i++)
        {
            Texture2D image = catalog.graffiti[i];
            Button card = Choice(images, i == chosen, () => PlayerChoice.SetGraffiti(image));
            card.AddToClassList("card");
            card.AddToClassList("graffiti");
            card.Add(new Image { image = image, tintColor = color, pickingMode = PickingMode.Ignore });
        }

        colors.Clear();
        for (int i = 0; i < Graffiti.Colors.Length; i++)
        {
            int index = i;
            Button button = Choice(colors, i == PlayerChoice.GraffitiColor, () => PlayerChoice.SetGraffitiColor(index));
            button.AddToClassList("swatch");
            var paint = new VisualElement { pickingMode = PickingMode.Ignore };
            paint.AddToClassList("paint");
            paint.style.backgroundColor = Graffiti.Colors[i];
            button.Add(paint);
        }
    }

    private Button Choice(VisualElement parent, bool chosen, System.Action choose)
    {
        var button = new Button(() =>
        {
            choose();
            Refresh();
        });
        button.AddToClassList("choice");
        button.EnableInClassList("chosen", chosen);
        parent.Add(button);
        return button;
    }
}
