using System.Collections.Generic;
using UnityEngine;

// Справжня тварина, серед яких ховаються гравці: гуляє, їсть, лежить, тікає від пострілів.
// Створює їх AnimalHerd. Ходять лише по землі, пандуси й сходи оминають.
[RequireComponent(typeof(AnimalModel), typeof(Rigidbody), typeof(Health))]
public class AnimalNpc : MonoBehaviour, IAffected
{
    private enum State { Idle, Walk, Eat, Lie }

    private const float Acceleration = 10f;
    private const float BodyRadius = 0.3f;
    private const float RespawnTime = 8f;

    private static readonly List<AnimalNpc> All = new List<AnimalNpc>();
    private static readonly RaycastHit[] Hits = new RaycastHit[8];

    private AnimalHerd herd;
    private AnimalModel model;
    private Rigidbody rb;
    private Health health;
    private State state;
    private float stateTimer;
    private float voiceTimer;
    private float respawnTimer;
    private float speed;
    private float targetSpeed;
    private Vector3 destination;
    private float stunTimer;
    private float blindTimer;
    private Vector3 push;

    // У чужій мережевій грі тварина лише повторює те, що робить у того, хто гру створив
    private NetHerd remote;
    private AbilityEffects effects;
    private int number;
    private byte voice;
    private bool shown;
    private bool wasStunned;
    private float starsUntil;

    public void Begin(AnimalHerd owner, CharacterData character, int index)
    {
        herd = owner;
        number = index;
        effects = character.ability.effects;
        health.SetMax(character.maxHealth);
        if (Online.IsGuest)
        {
            remote = owner.GetComponent<NetHerd>();
            health.Forward = (damage, point, direction) => remote.SendHit(number, damage, point, direction);
            rb.interpolation = RigidbodyInterpolation.None;
            return;
        }
        SetState(State.Idle, Random.Range(0f, 3f));
        voiceTimer = Random.Range(3f, 25f);
    }

    // Гучний постріл розганяє всіх довкола
    public static void ScareAround(Vector3 position, float radius)
    {
        foreach (AnimalNpc animal in All)
            if ((animal.transform.position - position).sqrMagnitude < radius * radius) animal.Flee(position);
    }

    private void Awake()
    {
        model = GetComponent<AnimalModel>();
        rb = GetComponent<Rigidbody>();
        health = GetComponent<Health>();
        rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
    }

    private void OnEnable()
    {
        All.Add(this);
        health.Damaged += OnDamaged;
        health.Died += OnDied;
    }

    private void OnDisable()
    {
        All.Remove(this);
        health.Damaged -= OnDamaged;
        health.Died -= OnDied;
    }

    public AnimalState Read()
    {
        var result = new AnimalState
        {
            X = rb.position.x, Z = rb.position.z, Heading = rb.rotation.eulerAngles.y, Speed = speed, Voice = (byte)model.Said
        };
        if (model.Eating) result.Flags |= AnimalFlags.Eating;
        if (model.Lying) result.Flags |= AnimalFlags.Lying;
        if (health.IsDead) result.Flags |= AnimalFlags.Dead;
        if (stunTimer > RemoteBody.StarsFrom) result.Flags |= AnimalFlags.Stunned;
        return result;
    }

    public void Show(AnimalState from, AnimalState to, float t)
    {
        AnimalState now = t < 0.5f ? from : to;
        var place = new Vector3(from.X, 0f, from.Z);
        var next = new Vector3(to.X, 0f, to.Z);
        // Після переродження тварина вже в іншому місці карти
        place = (next - place).sqrMagnitude > 9f ? new Vector3(now.X, 0f, now.Z) : Vector3.Lerp(place, next, t);
        place.y = herd.GroundHeight(place);
        transform.SetPositionAndRotation(place, Quaternion.Euler(0f, Mathf.LerpAngle(from.Heading, to.Heading, t), 0f));

        model.Speed = Mathf.Lerp(from.Speed, to.Speed, t);
        model.Eating = now.Has(AnimalFlags.Eating);
        model.Lying = now.Has(AnimalFlags.Lying);
        if (shown && voice != now.Voice) model.Say();
        voice = now.Voice;

        bool dead = now.Has(AnimalFlags.Dead);
        if (dead != model.Dead)
        {
            model.Dead = dead;
            model.SetSolid(!dead);
            health.Show(dead ? 0f : health.Max);
        }

        bool stunned = now.Has(AnimalFlags.Stunned);
        // Хто оглушив сам, той уже бачить зірочки
        if (shown && stunned && !wasStunned && Time.time > starsUntil) effects.Stars(health, 1.8f);
        wasStunned = stunned;
        shown = true;
    }

    private void FixedUpdate()
    {
        if (remote != null) return;
        float dt = Time.fixedDeltaTime;
        if (health.IsDead)
        {
            respawnTimer -= dt;
            if (respawnTimer <= 0f) Respawn();
            return;
        }

        Slip(dt);
        if (stunTimer > 0f)
        {
            stunTimer -= dt;
            model.Speed = speed = 0f;
            return;
        }
        // З молоком в очах бігає куди попало
        blindTimer -= dt;
        if (blindTimer > 0f && state != State.Walk) TryWalk(model.runSpeed, Random.Range(0.6f, 1.4f), Random.insideUnitSphere);

        voiceTimer -= dt;
        if (voiceTimer <= 0f)
        {
            voiceTimer = Random.Range(10f, 35f);
            model.Say();
        }

        stateTimer -= dt;
        if (stateTimer <= 0f) ChooseNext();
        Walk(dt);
    }

    private void Walk(float dt)
    {
        Vector3 toTarget = destination - rb.position;
        toTarget.y = 0f;
        bool walking = state == State.Walk;
        if (walking && (toTarget.magnitude < 0.3f || Blocked(toTarget.normalized, 0.45f)))
        {
            // На бігу одразу шукаємо інший шлях, щоб не застрягти біля стіни
            if (targetSpeed > model.walkSpeed && stateTimer > 0.5f && TryWalk(targetSpeed, stateTimer, Random.insideUnitSphere)) return;
            SetState(State.Idle, Random.Range(0.5f, 3f));
            walking = false;
        }

        speed = Mathf.MoveTowards(speed, walking ? targetSpeed : 0f, Acceleration * dt);
        model.Speed = speed;
        if (!walking || speed <= 0f) return;

        rb.MoveRotation(model.Turn(rb.rotation, toTarget, dt));
        Vector3 next = rb.position + toTarget.normalized * Mathf.Min(speed * dt, toTarget.magnitude);
        next.y = herd.GroundHeight(next);
        rb.MovePosition(next);
    }

    private void ChooseNext()
    {
        float roll = Random.value;
        if (roll < 0.5f)
        {
            float pace = Random.value < 0.08f ? model.runSpeed : model.walkSpeed;
            if (TryWalk(pace, Random.Range(3f, 9f), Random.insideUnitSphere)) return;
        }
        else if (roll < 0.78f)
        {
            SetState(State.Eat, Random.Range(2f, 7f));
            return;
        }
        else if (roll < 0.86f)
        {
            SetState(State.Lie, Random.Range(6f, 14f));
            return;
        }
        SetState(State.Idle, Random.Range(1f, 4f));
    }

    private bool TryWalk(float pace, float time, Vector3 preferred)
    {
        preferred.y = 0f;
        for (int i = 0; i < 8; i++)
        {
            // Спершу бажаний напрямок, потім усе далі від нього
            float side = Random.Range(-22f, 22f) * i;
            Vector3 direction = Quaternion.Euler(0f, side, 0f) * preferred.normalized;
            float distance = Mathf.Min(pace * time, Random.Range(3f, 14f));
            Vector3 point = rb.position + direction * distance;
            if (direction == Vector3.zero || !herd.Contains(point) || Blocked(direction, distance)) continue;

            destination = point;
            targetSpeed = pace;
            SetState(State.Walk, time);
            return true;
        }
        return false;
    }

    private bool Blocked(Vector3 direction, float distance)
    {
        Vector3 origin = rb.position + Vector3.up * (BodyRadius + 0.1f);
        int count = Physics.SphereCastNonAlloc(origin, BodyRadius, direction, Hits, distance + 0.3f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            // Нульова відстань - уже торкаємось, тоді даємо відійти. Пагорб землі не перешкода
            if (Hits[i].rigidbody != rb && Hits[i].distance > 0f && !(Hits[i].collider is TerrainCollider)) return true;
        }
        return false;
    }

    public void Stun(float seconds)
    {
        if (health.IsDead) return;
        if (remote != null)
        {
            starsUntil = Time.time + seconds + 0.5f;
            remote.SendStun(number, seconds);
            return;
        }
        stunTimer = Mathf.Max(stunTimer, seconds);
        SetState(State.Idle, 0.2f);
    }

    public void Blind(float seconds)
    {
        if (health.IsDead) return;
        if (remote != null) remote.SendBlind(number, seconds);
        else blindTimer = Mathf.Max(blindTimer, seconds);
    }

    public void Push(Vector3 velocity)
    {
        if (remote != null) remote.SendPush(number, velocity);
        else push = new Vector3(velocity.x, 0f, velocity.z);
    }

    // Зброї в тварини немає
    public void Disarm(float seconds) { }

    // Відлітає від поштовху, поки не загальмує або не вріжеться
    private void Slip(float dt)
    {
        if (push.sqrMagnitude < 0.1f) return;
        Vector3 next = rb.position + push * dt;
        if (!herd.Contains(next) || Blocked(push.normalized, push.magnitude * dt))
        {
            push = Vector3.zero;
            return;
        }
        next.y = herd.GroundHeight(next);
        rb.MovePosition(next);
        push = Vector3.MoveTowards(push, Vector3.zero, 16f * dt);
    }

    private void Flee(Vector3 from)
    {
        if (remote != null || health.IsDead || stunTimer > 0f) return;
        TryWalk(model.runSpeed, Random.Range(2f, 4f), rb.position - from);
    }

    private void SetState(State next, float time)
    {
        state = next;
        stateTimer = time;
        model.Eating = next == State.Eat;
        model.Lying = next == State.Lie;
    }

    private void OnDamaged(float amount)
    {
        if (health.IsDead) return;
        model.Say();
        Flee(rb.position + Random.insideUnitSphere);
    }

    private void OnDied()
    {
        SetState(State.Idle, 0f);
        stunTimer = blindTimer = 0f;
        push = Vector3.zero;
        speed = 0f;
        model.Speed = 0f;
        model.Dead = true;
        model.SetSolid(false);
        respawnTimer = RespawnTime;
    }

    private void Respawn()
    {
        if (!herd.FindPlace(out Vector3 place)) return;
        transform.position = rb.position = place;
        health.Restore();
        model.Dead = false;
        model.SetSolid(true);
    }
}
