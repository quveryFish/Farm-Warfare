using System.Collections.Generic;
using UnityEngine;

// Тимчасово міняє всі матеріали моделі на прозорий, а потім повертає як було
public class GhostLook : MonoBehaviour
{
    private readonly Dictionary<Renderer, Material[]> originals = new Dictionary<Renderer, Material[]>();
    private readonly List<MeshRenderer> parts = new List<MeshRenderer>();
    private Material ghost;

    public void Cover(Material material)
    {
        ghost = material;
        LateUpdate();
    }

    // Щокадру, бо гравець може дістати іншу зброю чи змінити вигляд
    private void LateUpdate()
    {
        GetComponentsInChildren(true, parts);
        foreach (MeshRenderer part in parts)
        {
            if (originals.ContainsKey(part)) continue;
            Material[] own = part.sharedMaterials;
            originals.Add(part, own);
            var ghosts = new Material[own.Length];
            for (int i = 0; i < ghosts.Length; i++) ghosts[i] = ghost;
            part.sharedMaterials = ghosts;
        }
    }

    public void Remove()
    {
        foreach (KeyValuePair<Renderer, Material[]> part in originals)
            if (part.Key != null) part.Key.sharedMaterials = part.Value;
        originals.Clear();
        enabled = false;
        Destroy(this);
    }
}
