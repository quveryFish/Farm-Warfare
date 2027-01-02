using UnityEngine;

// Те, що летить дугою і спрацьовує від першого дотику: яйце, клубок, стріла
public abstract class ThrownShape : MonoBehaviour
{
    private const float MaxLife = 6f;

    private static readonly RaycastHit[] Hits = new RaycastHit[16];

    private Rigidbody thrower;

    protected float Age { get; private set; }
    protected Vector3 Velocity { get; private set; }
    // У що влучило. null, якщо політ просто закінчився
    protected Collider Struck { get; private set; }
    protected virtual float Gravity => 14f;
    protected virtual float Radius => 0.09f;

    protected static T Launch<T>(Rigidbody thrower, Vector3 position, Vector3 velocity, Vector3 size, Material material) where T : ThrownShape
    {
        GameObject shape = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        DestroyImmediate(shape.GetComponent<Collider>());
        shape.transform.localScale = size;
        shape.GetComponent<Renderer>().sharedMaterial = material;
        return Launch<T>(thrower, position, velocity, shape);
    }

    protected static T Launch<T>(Rigidbody thrower, Vector3 position, Vector3 velocity, GameObject shape) where T : ThrownShape
    {
        shape.name = typeof(T).Name;
        shape.transform.position = position;
        T thrown = shape.AddComponent<T>();
        thrown.thrower = thrower;
        thrown.Velocity = velocity;
        return thrown;
    }

    protected abstract void Land(Vector3 point);

    protected virtual void Turn(float dt) => transform.Rotate(540f * dt, 90f * dt, 0f);

    private void Update()
    {
        float dt = Time.deltaTime;
        Age += dt;
        Velocity += Vector3.down * (Gravity * dt);
        Vector3 step = Velocity * dt;
        if (Hit(step, out Vector3 point) || Age > MaxLife)
        {
            Land(point);
            Destroy(gameObject);
            return;
        }
        transform.position += step;
        Turn(dt);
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
            Struck = Hits[i].collider;
            // Точка трохи перед поверхнею, щоб стіна не затулила вибух від самої себе
            point = transform.position + step.normalized * Mathf.Max(nearest - 0.05f, 0f);
        }
        return nearest < float.MaxValue;
    }
}
