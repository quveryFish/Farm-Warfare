using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Хмара на місці падіння. Шкоду рахує лише комп'ютер того, хто її кинув
public class Cloud : MonoBehaviour
{
    private const float HurtInterval = 0.5f;
    private const int Puffs = 75;

    private static readonly List<Cloud> All = new List<Cloud>();

    private CloudAbility data;
    private Pl_ability owner;
    private float left;
    private float hurtTimer = 0.3f;

    public static void Grow(CloudAbility data, Pl_ability owner, Vector3 point)
    {
        var holder = new GameObject("Cloud");
        holder.SetActive(false);
        holder.transform.position = point + Vector3.up * (data.radius * 0.3f);
        Cloud cloud = holder.AddComponent<Cloud>();
        cloud.data = data;
        cloud.owner = owner;
        cloud.left = data.cloudTime;
        cloud.Show();
        holder.SetActive(true);
        data.effects.Play(data.burst, point, 1f, 30f);
    }

    // Чи затуляє якась густа хмара відрізок між двома точками
    public static bool Hides(Vector3 from, Vector3 to)
    {
        foreach (Cloud cloud in All)
        {
            if (!cloud.data.dense) continue;
            Vector3 path = to - from;
            float along = Mathf.Clamp01(Vector3.Dot(cloud.transform.position - from, path) / Mathf.Max(path.sqrMagnitude, 0.01f));
            if ((from + path * along - cloud.transform.position).magnitude < cloud.data.radius * 0.8f) return true;
        }
        return false;
    }

    private void OnEnable() => All.Add(this);
    private void OnDisable() => All.Remove(this);

    private void Update()
    {
        left -= Time.deltaTime;
        if (left <= 0f)
        {
            // Останні клубки ще розвіюються
            enabled = false;
            Destroy(gameObject, 1f);
            return;
        }
        if (owner == null || data.damage <= 0f) return;
        hurtTimer -= Time.deltaTime;
        if (hurtTimer > 0f) return;
        hurtTimer = HurtInterval;
        Hurt();
    }

    private void Hurt()
    {
        float amount = data.damage * HurtInterval;
        float total = 0f;
        bool killed = false;
        foreach (Blast.Target target in Blast.Find(transform.position, data.radius, owner.Health))
        {
            total += amount * (1f - target.Health.Absorb);
            killed |= target.Health.TakeDamage(amount, target.Point, (target.Point - transform.position).normalized);
        }
        if (total > 0f) owner.ReportHit(total, killed);
    }

    private void Show()
    {
        var system = gameObject.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = system.main;
        main.loop = false;
        main.duration = 0.5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(data.cloudTime * 0.92f, data.cloudTime + 0.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.15f);
        main.startSize = new ParticleSystem.MinMaxCurve(data.radius * 0.55f, data.radius * 0.85f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 2f * Mathf.PI);
        main.startColor = new ParticleSystem.MinMaxGradient(data.color, data.color * new Color(0.8f, 0.8f, 0.8f, 1f));
        main.maxParticles = Puffs;

        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 30), new ParticleSystem.Burst(0.15f, 25), new ParticleSystem.Burst(0.3f, 20) });

        ParticleSystem.ShapeModule shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = data.radius * 0.72f;
        shape.scale = new Vector3(1f, 0.75f, 1f);

        ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.15f), new Keyframe(0.1f, 0.9f), new Keyframe(1f, 1.1f)));
        ParticleSystem.RotationOverLifetimeModule turn = system.rotationOverLifetime;
        turn.enabled = true;
        turn.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
        ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.05f), new GradientAlphaKey(1f, 0.82f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;

        var view = GetComponent<ParticleSystemRenderer>();
        view.sharedMaterial = data.puff;
        view.shadowCastingMode = ShadowCastingMode.Off;
        // Інакше клубок перед самою камерою зменшується, і зсередини видно наскрізь
        view.maxParticleSize = 5f;
    }
}
