using UnityEngine;

// Несправжній гравець. У мережевій грі в кожного свій, тож зникає лише в того, хто влучив
public class Decoy : MonoBehaviour
{
    private const float FeetHeight = -1f;
    private const float StepHeight = 0.6f;
    private const float BodyRadius = 0.35f;
    private static readonly float[] Turns = { 0f, 50f, -50f, 100f, -100f, 150f, -150f, 180f };

    private DecoyAbility data;
    private AnimalModel animal;
    private CharacterModel standing;
    private Health health;
    private float speed;
    private float left;
    private Quaternion heading;
    private Vector3 direction;

    public static void Send(DecoyAbility data, CharacterData character, WeaponData weapon, AttachmentData[] mods, Rigidbody owner, Ray aim)
    {
        var holder = new GameObject("Decoy");
        holder.transform.position = owner.position + Vector3.up * FeetHeight;
        // Без нього колайдери вважались би нерухомими
        holder.AddComponent<Rigidbody>().isKinematic = true;
        Decoy decoy = holder.AddComponent<Decoy>();
        decoy.data = data;
        decoy.left = data.life;
        decoy.direction = Vector3.ProjectOnPlane(aim.direction, Vector3.up).normalized;
        decoy.heading = Quaternion.LookRotation(decoy.direction);
        if (weapon == null) decoy.MakeAnimal(character);
        else decoy.MakeStanding(character, weapon, mods);
        decoy.transform.rotation = decoy.heading;

        decoy.health = holder.AddComponent<Health>();
        decoy.health.SetMax(character.maxHealth);
        decoy.health.Damaged += decoy.OnDamaged;
        // Кулі в копію влучають, але штовхати гравців вона не повинна
        foreach (Collider part in holder.GetComponentsInChildren<Collider>()) part.excludeLayers = ~0;
        decoy.Puff();
    }

    private void MakeAnimal(CharacterData character)
    {
        animal = Instantiate(character.animal, transform);
        speed = animal.runSpeed;
    }

    private void MakeStanding(CharacterData character, WeaponData weapon, AttachmentData[] mods)
    {
        standing = Instantiate(character.model, transform);
        standing.Hold(weapon, mods);
        speed = data.armedSpeed;
        float height = Mathf.Clamp(standing.Head.localPosition.y + 0.35f, 1f, 2f);
        CapsuleCollider capsule = gameObject.AddComponent<CapsuleCollider>();
        capsule.radius = BodyRadius;
        capsule.height = height;
        capsule.center = Vector3.up * (height / 2f);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        left -= dt;
        if (left <= 0f)
        {
            Vanish();
            return;
        }

        bool moves = Steer(dt, out Vector3 next);
        if (moves) transform.position = next;
        heading = Quaternion.RotateTowards(heading, Quaternion.LookRotation(direction), 420f * dt);
        transform.rotation = heading;
        float shown = moves ? speed : 0f;
        if (animal != null) animal.Speed = shown;
        if (standing == null) return;
        standing.Velocity = Vector3.forward * shown;
        standing.Sprinting = moves;
    }

    // Біля перешкоди повертає туди, де вільно
    private bool Steer(float dt, out Vector3 next)
    {
        foreach (float turn in Turns)
        {
            Vector3 way = Quaternion.Euler(0f, turn, 0f) * direction;
            next = transform.position + way * (speed * dt);
            if (Scenery.Raycast(transform.position + Vector3.up * (StepHeight + 0.1f), way, BodyRadius + 0.5f, out _)) continue;
            if (!Scenery.Raycast(next + way * BodyRadius + Vector3.up * (StepHeight + 0.1f), Vector3.down, 3f, out RaycastHit ground) || ground.normal.y < 0.6f) continue;
            next.y = Mathf.MoveTowards(transform.position.y, ground.point.y, 9f * dt);
            direction = way;
            return true;
        }
        next = transform.position;
        return false;
    }

    private void OnDamaged(float amount) => Vanish();

    private void Vanish()
    {
        health.Damaged -= OnDamaged;
        Puff();
        data.effects.Play(data.pop, transform.position, 0.8f, 25f);
        Destroy(gameObject);
    }

    private void Puff()
    {
        data.effects.Burst(transform.position + Vector3.up * 0.6f, Vector3.up, new Color(1f, 0.72f, 0.45f, 0.8f), 35, 3.5f, 0.3f, 0.6f, 0f, 89f);
    }
}
