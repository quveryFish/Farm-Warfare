using UnityEngine;

// Сліди від куль, траєкторії та спалах дула. Об'єкти створюються один раз і використовуються повторно
public class WeaponEffects : MonoBehaviour
{
    private const int TracerCount = 32;
    private const int ImpactCount = 80;

    [SerializeField] private Material tracerMaterial;
    [SerializeField] private Material impactMaterial;
    [SerializeField] private float tracerTime = 0.05f;
    [SerializeField] private float tracerWidth = 0.015f;
    [SerializeField] private float impactSize = 0.07f;
    [SerializeField] private float flashTime = 0.035f;
    [SerializeField] private float flashSize = 0.09f;

    private readonly LineRenderer[] tracers = new LineRenderer[TracerCount];
    private readonly float[] tracerTimers = new float[TracerCount];
    private readonly Transform[] impacts = new Transform[ImpactCount];
    private Transform root;
    private Transform flash;
    private float flashTimer;
    private int nextTracer;
    private int nextImpact;

    private void Awake()
    {
        root = new GameObject("WeaponEffects").transform;

        for (int i = 0; i < TracerCount; i++)
        {
            var line = new GameObject("Tracer").AddComponent<LineRenderer>();
            line.transform.SetParent(root);
            line.sharedMaterial = tracerMaterial;
            line.positionCount = 2;
            line.widthMultiplier = tracerWidth;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.enabled = false;
            tracers[i] = line;
        }

        for (int i = 0; i < ImpactCount; i++)
            impacts[i] = CreateShape("Impact", PrimitiveType.Quad, impactMaterial, impactSize);
        flash = CreateShape("MuzzleFlash", PrimitiveType.Sphere, tracerMaterial, flashSize);
    }

    private void OnDestroy()
    {
        if (root != null) Destroy(root.gameObject);
    }

    private void Update()
    {
        for (int i = 0; i < TracerCount; i++)
        {
            if (!tracers[i].enabled) continue;
            tracerTimers[i] -= Time.deltaTime;
            if (tracerTimers[i] <= 0f) tracers[i].enabled = false;
        }

        if (!flash.gameObject.activeSelf) return;
        flashTimer -= Time.deltaTime;
        if (flashTimer <= 0f) flash.gameObject.SetActive(false);
    }

    public void ShowFlash(Vector3 position)
    {
        flash.position = position;
        flashTimer = flashTime;
        flash.gameObject.SetActive(true);
    }

    public void ShowTracer(Vector3 from, Vector3 to)
    {
        LineRenderer line = tracers[nextTracer];
        line.SetPosition(0, from);
        line.SetPosition(1, to);
        line.enabled = true;
        tracerTimers[nextTracer] = tracerTime;
        nextTracer = (nextTracer + 1) % TracerCount;
    }

    public void ShowImpact(Vector3 point, Vector3 normal)
    {
        Transform mark = impacts[nextImpact];
        mark.SetPositionAndRotation(point + normal * 0.005f, Quaternion.LookRotation(-normal));
        mark.gameObject.SetActive(true);
        nextImpact = (nextImpact + 1) % ImpactCount;
    }

    private Transform CreateShape(string shapeName, PrimitiveType type, Material material, float size)
    {
        GameObject shape = GameObject.CreatePrimitive(type);
        shape.name = shapeName;
        // DestroyImmediate, щоб колайдер не заважав променям навіть у першому кадрі
        DestroyImmediate(shape.GetComponent<Collider>());
        shape.transform.SetParent(root);
        shape.transform.localScale = Vector3.one * size;
        var shapeRenderer = shape.GetComponent<Renderer>();
        shapeRenderer.sharedMaterial = material;
        shapeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        shape.SetActive(false);
        return shape.transform;
    }
}
