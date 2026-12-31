using UnityEngine;

// Зірочки, що кружляють над головою оглушеного
public class StunStars : MonoBehaviour
{
    private const int Count = 5;

    private readonly Transform[] stars = new Transform[Count];
    private Health target;
    private float height;
    private float left;

    public void Begin(Health owner, AbilityEffects effects, float time)
    {
        target = owner;
        left = time;
        float top = owner.transform.position.y;
        foreach (Collider part in owner.GetComponentsInChildren<Collider>()) top = Mathf.Max(top, part.bounds.max.y);
        height = top - owner.transform.position.y + 0.25f;
        for (int i = 0; i < Count; i++)
        {
            FadingShape star = effects.Quad(effects.star);
            star.FaceCamera = true;
            star.Begin(new Color(1f, 0.85f, 0.2f), 0.22f, 0.22f, time, 0.85f);
            star.transform.SetParent(transform, false);
            stars[i] = star.transform;
        }
        Update();
    }

    private void Update()
    {
        left -= Time.deltaTime;
        if (left <= 0f || target == null || target.IsDead)
        {
            Destroy(gameObject);
            return;
        }
        transform.position = target.transform.position + Vector3.up * height;
        for (int i = 0; i < Count; i++)
        {
            if (stars[i] == null) continue;
            float angle = Time.time * 4f + i * 2f * Mathf.PI / Count;
            stars[i].localPosition = new Vector3(Mathf.Cos(angle) * 0.38f, Mathf.Sin(angle * 2f) * 0.05f, Mathf.Sin(angle) * 0.38f);
        }
    }
}
