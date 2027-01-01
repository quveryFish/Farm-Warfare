using UnityEngine;

// Куля навколо того, хто під щитом. Зсередини її не видно, тож від першої особи вона не заважає
public class ShieldBubble : MonoBehaviour
{
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private const float GrowTime = 0.25f;

    private Health health;
    private Renderer shape;
    private MaterialPropertyBlock block;
    private Color color;
    private float size;
    private float left;
    private float age;
    private float flash;

    public static void Show(Transform parent, Health owner, Material material, float size, float time)
    {
        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = "Shield";
        DestroyImmediate(sphere.GetComponent<Collider>());
        sphere.transform.SetParent(parent, false);
        sphere.transform.localScale = Vector3.zero;
        var bubble = sphere.AddComponent<ShieldBubble>();
        bubble.shape = sphere.GetComponent<Renderer>();
        bubble.shape.sharedMaterial = material;
        bubble.shape.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        bubble.color = material.GetColor(ColorId);
        bubble.block = new MaterialPropertyBlock();
        bubble.size = size;
        bubble.left = time;
        bubble.health = owner;
        bubble.health.Damaged += bubble.OnDamaged;
    }

    private void OnDestroy()
    {
        if (health != null) health.Damaged -= OnDamaged;
    }

    private void OnDamaged(float amount)
    {
        flash = 1f;
    }

    private void Update()
    {
        age += Time.deltaTime;
        left -= Time.deltaTime;
        flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 4f);
        // Щит зник раніше, бо гравця вбито
        if (health.Absorb <= 0f) left = Mathf.Min(left, 0f);
        if (left < -GrowTime)
        {
            Destroy(gameObject);
            return;
        }

        float shown = Mathf.Clamp01(age / GrowTime) * Mathf.Clamp01(1f + left / GrowTime);
        // Останні дві секунди блимає
        float blink = left < 2f ? 0.65f + 0.35f * Mathf.Cos(left * 12f) : 1f;
        transform.localScale = Vector3.one * (size * Mathf.SmoothStep(0f, 1f, shown) * (1f + flash * 0.05f));
        block.SetColor(ColorId, Color.Lerp(color, Color.white, flash * 0.7f) * new Color(1f, 1f, 1f, shown * blink));
        shape.SetPropertyBlock(block);
    }
}
