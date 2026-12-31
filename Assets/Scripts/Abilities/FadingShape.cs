using UnityEngine;

// Пляма, спалах чи хвиля: росте, блідне і зникає
public class FadingShape : MonoBehaviour
{
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    private Renderer shape;
    private MaterialPropertyBlock block;
    private Color color;
    private float from;
    private float to;
    private float life;
    private float fadeStart;
    private float age;

    public bool FaceCamera { get; set; }

    // fadeStart - з якої частини життя починає бліднути
    public void Begin(Color tint, float startSize, float endSize, float time, float fadeFrom)
    {
        shape = GetComponent<Renderer>();
        block = new MaterialPropertyBlock();
        color = tint;
        from = startSize;
        to = endSize;
        life = time;
        fadeStart = fadeFrom;
        LateUpdate();
    }

    private void LateUpdate()
    {
        float k = age / life;
        if (k >= 1f)
        {
            Destroy(gameObject);
            return;
        }
        age += Time.deltaTime;
        transform.localScale = Vector3.one * Mathf.Lerp(from, to, 1f - (1f - k) * (1f - k));
        if (FaceCamera && Camera.main != null) transform.rotation = Camera.main.transform.rotation;

        Color shown = color;
        shown.a *= 1f - Mathf.InverseLerp(fadeStart, 1f, k);
        block.SetColor(BaseColor, shown);
        shape.SetPropertyBlock(block);
    }
}
