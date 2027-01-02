using System.Collections.Generic;

// Малюнки одного гравця. Коли з'являється новий понад ліміт, зникає найстаріший
public class GraffitiWall
{
    public const int Limit = 3;

    private readonly List<(SprayMark mark, Graffiti view)> shown = new List<(SprayMark, Graffiti)>();

    public bool Add(SprayMark mark, GameCatalog catalog, bool fresh)
    {
        Graffiti view = Graffiti.Create(mark, catalog, fresh);
        if (view == null) return false;
        shown.Add((mark, view));
        if (shown.Count > Limit) Remove(0);
        return true;
    }

    // Приводить у відповідність до списку, що надійшов мережею
    public void Show(IReadOnlyList<SprayMark> marks, GameCatalog catalog, bool fresh)
    {
        for (int i = shown.Count - 1; i >= 0; i--)
            if (!Contains(marks, shown[i].mark)) Remove(i);
        foreach (SprayMark mark in marks)
            if (!shown.Exists(known => known.mark.Equals(mark))) Add(mark, catalog, fresh);
    }

    public void Clear()
    {
        while (shown.Count > 0) Remove(0);
    }

    private void Remove(int index)
    {
        if (shown[index].view != null) UnityEngine.Object.Destroy(shown[index].view.gameObject);
        shown.RemoveAt(index);
    }

    private static bool Contains(IReadOnlyList<SprayMark> marks, SprayMark mark)
    {
        foreach (SprayMark item in marks)
            if (item.Equals(mark)) return true;
        return false;
    }
}
