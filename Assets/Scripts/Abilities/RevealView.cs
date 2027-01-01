using System.Collections.Generic;
using UnityEngine;

// Малює силуети ворогів поверх усього. Самі моделі не чіпає
public class RevealView : MonoBehaviour
{
    private readonly List<Health> enemies = new List<Health>();
    private readonly List<MeshRenderer> parts = new List<MeshRenderer>();
    private Transform viewer;
    private float radius;
    private RenderParams look;
    private float searchTimer;

    public void Begin(Transform center, float reach, Material material)
    {
        viewer = center;
        radius = reach;
        look = new RenderParams(material) { shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off };
    }

    private void LateUpdate()
    {
        searchTimer -= Time.deltaTime;
        if (searchTimer <= 0f) Search();
        foreach (Health enemy in enemies)
        {
            if (enemy == null || enemy.IsDead || (enemy.transform.position - viewer.position).sqrMagnitude > radius * radius) continue;
            enemy.GetComponentsInChildren(false, parts);
            foreach (MeshRenderer part in parts)
            {
                if (!part.enabled || !part.TryGetComponent(out MeshFilter shape) || shape.sharedMesh == null) continue;
                look.worldBounds = part.bounds;
                for (int i = 0; i < shape.sharedMesh.subMeshCount; i++)
                    Graphics.RenderMesh(look, shape.sharedMesh, i, part.localToWorldMatrix);
            }
        }
    }

    private void Search()
    {
        searchTimer = 0.5f;
        enemies.Clear();
        foreach (RemoteBody body in FindObjectsByType<RemoteBody>(FindObjectsSortMode.None)) enemies.Add(body.Health);
        foreach (TargetDummy dummy in FindObjectsByType<TargetDummy>(FindObjectsSortMode.None)) enemies.Add(dummy.GetComponent<Health>());
    }
}
