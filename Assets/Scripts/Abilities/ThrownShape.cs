using UnityEngine;

// Куля в польоті: летить дугою і спрацьовує від першого дотику
public abstract class ThrownShape : MonoBehaviour
{
    private const float Gravity = 14f;
    private const float Radius = 0.09f;
    private const float MaxLife = 6f;

    private static readonly RaycastHit[] Hits = new RaycastHit[16];

    private Rigidbody thrower;
    private float age;

    protected Vector3 Velocity { get; private set; }

    protected static T Launch<T>(Rigidbody thrower, Vector3 position, Vector3 velocity, Vector3 size, Material material) where T : ThrownShape
    {
        GameObject shape = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        shape.name = typeof(T).Name;
        DestroyImmediate(shape.GetComponent<Collider>());
        shape.transform.position = position;
        shape.transform.localScale = size;
        shape.GetComponent<Renderer>().sharedMaterial = material;
        T thrown = shape.AddComponent<T>();
        thrown.thrower = thrower;
        thrown.Velocity = velocity;
        return thrown;
    }

    protected abstract void Land(Vector3 point);

    private void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        Velocity += Vector3.down * (Gravity * dt);
        Vector3 step = Velocity * dt;
        if (Hit(step, out Vector3 point) || age > MaxLife)
        {
            Land(point);
            Destroy(gameObject);
            return;
        }
        transform.position += step;
        transform.Rotate(540f * dt, 90f * dt, 0f);
    }

    private bool Hit(Vector3 step, out Vector3 point)
    {
        point = transform.position;
        float nearest = float.MaxValue;
        int count = Physics.SphereCastNonAlloc(transform.position, Radius, step.normalized, Hits, step.magnitude,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (thrower != null && Hits[i].rigidbody == thrower || Hits[i].distance >= nearest) continue;
            nearest = Hits[i].distance;
            // Точка трохи перед поверхнею, щоб стіна не затулила вибух від самої себе
            point = transform.position + step.normalized * Mathf.Max(nearest - 0.05f, 0f);
        }
        return nearest < float.MaxValue;
    }
}
