using UnityEngine;
using UnityEngine.Rendering;

// Спільні ефекти здібностей: краплі, плями, спалах, хвилі гавкоту й зірочки над оглушеним
[CreateAssetMenu(menuName = "Farm Warfare/Ability effects")]
public class AbilityEffects : ScriptableObject
{
    public Material drop;
    public Material glow;
    public Material splat;
    public Material ring;
    public Material star;

    // Бризки. angle - наскільки широко розлітаються навколо direction
    public void Burst(Vector3 point, Vector3 direction, Color color, int count, float speed, float size, float life, float gravity, float angle)
    {
        var holder = new GameObject("Burst");
        // Вимкнений, поки не налаштований, інакше система вже почала б грати
        holder.SetActive(false);
        holder.transform.SetPositionAndRotation(point, Quaternion.LookRotation(direction));
        var system = holder.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule main = system.main;
        main.loop = false;
        main.duration = 0.2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.5f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.35f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.4f, size);
        main.startColor = color;
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = count;
        main.stopAction = ParticleSystemStopAction.Destroy;

        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        ParticleSystem.ShapeModule shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = Mathf.Min(angle, 89f);
        shape.radius = 0.06f;

        ParticleSystem.SizeOverLifetimeModule shrink = system.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

        var view = holder.GetComponent<ParticleSystemRenderer>();
        view.sharedMaterial = drop;
        view.shadowCastingMode = ShadowCastingMode.Off;
        holder.SetActive(true);
    }

    public void Splat(Vector3 point, Vector3 normal, Color color, float size, float life)
    {
        FadingShape mark = Quad(splat);
        mark.transform.SetPositionAndRotation(point + normal * Random.Range(0.012f, 0.03f),
            Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, Random.value * 360f));
        mark.Begin(color, size, size, life, 0.8f);
    }

    public void Flash(Vector3 point, Color color, float size, float life)
    {
        FadingShape flash = Quad(glow);
        flash.transform.position = point;
        flash.FaceCamera = true;
        flash.Begin(color, size * 0.4f, size, life, 0f);
    }

    // Кільця на різній висоті: так хвилю видно і від першої, і від третьої особи
    public void Rings(Vector3 center, float radius, Color color)
    {
        for (int i = 0; i < 4; i++)
        {
            FadingShape wave = Quad(ring);
            wave.transform.SetPositionAndRotation(center + Vector3.up * (0.75f - i * 0.45f), Quaternion.Euler(90f, 0f, 0f));
            wave.Begin(color, 0.5f, radius * 2f, 0.4f + i * 0.09f, 0.3f);
        }
    }

    public void Stars(Health target, float time)
    {
        var holder = new GameObject("StunStars");
        holder.AddComponent<StunStars>().Begin(target, this, time);
    }

    public void Play(AudioClip clip, Vector3 point, float volume, float distance)
    {
        if (clip == null) return;
        var holder = new GameObject("Sound");
        holder.transform.position = point;
        var source = holder.AddComponent<AudioSource>();
        source.clip = clip;
        source.volume = volume;
        source.spatialBlend = 1f;
        source.minDistance = 3f;
        source.maxDistance = distance;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.dopplerLevel = 0f;
        source.Play();
        Destroy(holder, clip.length + 0.1f);
    }

    public FadingShape Quad(Material material)
    {
        GameObject shape = GameObject.CreatePrimitive(PrimitiveType.Quad);
        shape.name = material.name;
        DestroyImmediate(shape.GetComponent<Collider>());
        var view = shape.GetComponent<Renderer>();
        view.sharedMaterial = material;
        view.shadowCastingMode = ShadowCastingMode.Off;
        return shape.AddComponent<FadingShape>();
    }
}
