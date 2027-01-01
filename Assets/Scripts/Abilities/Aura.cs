using UnityEngine;

// Іскри навколо чужого гравця, поки діє його підсилення. Власник бачить кольорові краї екрана
public class Aura : MonoBehaviour
{
    private const float Interval = 0.12f;

    private Transform target;
    private AbilityEffects effects;
    private Color color;
    private float timer;

    public static GameObject Show(Transform target, AbilityEffects effects, Color color)
    {
        var holder = new GameObject("Aura");
        Aura aura = holder.AddComponent<Aura>();
        aura.target = target;
        aura.effects = effects;
        aura.color = color;
        return holder;
    }

    private void Update()
    {
        timer -= Time.deltaTime;
        if (timer > 0f || target == null) return;
        timer = Interval;
        Vector2 side = Random.insideUnitCircle.normalized * 0.45f;
        effects.Burst(target.position + new Vector3(side.x, Random.Range(-0.8f, 0.3f), side.y), Vector3.up, color, 4, 1.6f, 0.16f, 0.7f, -0.1f, 25f);
    }
}
