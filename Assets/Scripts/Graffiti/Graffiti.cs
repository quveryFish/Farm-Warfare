using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Малюнок балончиком. Сітка лягає на поверхню точка за точкою, тому не висить за краєм стіни
// і огинає нерівну землю. Карта в усіх однакова, тож і малюнок виходить той самий.
public class Graffiti : MonoBehaviour
{
    public static readonly Color[] Colors =
    {
        new Color(0.95f, 0.95f, 0.92f), new Color(0.95f, 0.22f, 0.16f), new Color(1f, 0.55f, 0.1f), new Color(1f, 0.85f, 0.15f),
        new Color(0.35f, 0.85f, 0.25f), new Color(0.15f, 0.8f, 0.85f), new Color(0.25f, 0.45f, 1f), new Color(0.95f, 0.35f, 0.8f)
    };

    private const float Size = 1.35f;
    private const int Cells = 12;
    private const float Depth = 0.35f;
    private const float Gap = 0.012f;
    private const float LeastPart = 0.65f;
    private const float SprayTime = 0.7f;

    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    private UnityEngine.Mesh mesh;
    private MeshRenderer view;
    private MaterialPropertyBlock block;
    private Color color;
    private float age;

    // fresh - малюють просто зараз, тож він проступає поступово й зі звуком.
    // Повертає null, якщо місця замало
    public static Graffiti Create(SprayMark mark, GameCatalog catalog, bool fresh)
    {
        UnityEngine.Mesh shape = Drape(mark);
        if (shape == null) return null;

        var result = new GameObject("Graffiti").AddComponent<Graffiti>();
        result.mesh = shape;
        result.gameObject.AddComponent<MeshFilter>().sharedMesh = shape;
        result.view = result.gameObject.AddComponent<MeshRenderer>();
        result.view.sharedMaterial = catalog.graffitiMaterial;
        result.view.shadowCastingMode = ShadowCastingMode.Off;
        result.block = new MaterialPropertyBlock();
        result.block.SetTexture(BaseMap, catalog.graffiti[mark.Image % catalog.graffiti.Length]);
        result.color = Colors[mark.Color % Colors.Length];
        result.age = fresh ? 0f : SprayTime;
        result.Update();
        if (fresh) AudioSource.PlayClipAtPoint(catalog.spraySound, mark.Point + mark.Normal * 0.3f, 0.8f);
        return result;
    }

    private void Update()
    {
        age += Time.deltaTime;
        color.a = Mathf.Clamp01(age / SprayTime);
        block.SetColor(BaseColor, color);
        view.SetPropertyBlock(block);
        if (age >= SprayTime) enabled = false;
    }

    private void OnDestroy()
    {
        Destroy(mesh);
    }

    private static UnityEngine.Mesh Drape(SprayMark mark)
    {
        const int side = Cells + 1;
        Vector3 right = Vector3.Cross(mark.Up, -mark.Normal).normalized;
        var points = new Vector3[side * side];
        var normals = new Vector3[side * side];
        var uv = new Vector2[side * side];
        var found = new bool[side * side];
        var height = new float[side * side];
        for (int i = 0; i < points.Length; i++)
        {
            uv[i] = new Vector2(i % side, i / side) / Cells;
            Vector3 place = mark.Point + (right * (uv[i].x - 0.5f) + mark.Up * (uv[i].y - 0.5f)) * Size;
            if (!Scenery.Raycast(place + mark.Normal * Depth, -mark.Normal, Depth * 2f, out RaycastHit hit)) continue;
            if (Vector3.Dot(hit.normal, mark.Normal) < 0.5f) continue;
            found[i] = true;
            height[i] = Depth - hit.distance;
            points[i] = hit.point + hit.normal * Gap;
            normals[i] = hit.normal;
        }

        var triangles = new List<int>();
        for (int y = 0; y < Cells; y++)
        for (int x = 0; x < Cells; x++)
        {
            int a = y * side + x, b = a + side, c = b + 1, d = a + 1;
            if (!found[a] || !found[b] || !found[c] || !found[d]) continue;
            // Через щілину чи сходинку фарба не перестрибує
            float low = Mathf.Min(height[a], height[b], height[c], height[d]);
            float high = Mathf.Max(height[a], height[b], height[c], height[d]);
            if (high - low > Size / Cells) continue;
            triangles.AddRange(new[] { a, b, c, a, c, d });
        }
        if (triangles.Count < Cells * Cells * 6 * LeastPart) return null;

        var shape = new UnityEngine.Mesh { name = "Graffiti", vertices = points, normals = normals, uv = uv };
        shape.SetTriangles(triangles, 0);
        shape.RecalculateBounds();
        return shape;
    }
}
