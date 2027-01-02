using System.Collections.Generic;
using UnityEngine;

// Зброя та руки від першої особи. Усі анімації рахуються кодом, тому вони точно
// збігаються з часом перезарядки й темпом стрільби з WeaponData.
// Висить на порожньому об'єкті всередині камери.
public class Pl_weaponView : MonoBehaviour
{
    // Пружина: повертає значення до нуля після поштовху
    private struct Spring
    {
        private const float Frequency = 17f;
        public Vector3 Value;
        private Vector3 velocity;

        // Поштовх, після якого значення дійде приблизно до peak
        public void Push(Vector3 peak)
        {
            velocity = peak * (Frequency * 2.718f);
        }

        public void Update(float dt)
        {
            // Точний розв'язок критично загашеної пружини, стабільний за будь-якого FPS
            float decay = Mathf.Exp(-Frequency * dt);
            Vector3 k = velocity + Value * Frequency;
            Vector3 next = (Value + k * dt) * decay;
            velocity = (velocity - k * (Frequency * dt)) * decay;
            Value = next;
        }

        public void Reset()
        {
            Value = velocity = Vector3.zero;
        }
    }

    // Положення зброї в певний момент удару
    private readonly struct Key
    {
        public readonly float Time;
        public readonly Vector3 Position;
        public readonly Vector3 Angles;

        public Key(float time, Vector3 position, Vector3 angles)
        {
            Time = time;
            Position = position;
            Angles = angles;
        }
    }

    // Удари чергуються: справа наліво, згори вниз, прямий укол.
    // Нахил по z розвертає кисть, щоб передпліччя не заступало клинок
    private static readonly Key[][] Attacks =
    {
        new[]
        {
            new Key(0f, Vector3.zero, Vector3.zero),
            new Key(0.16f, new Vector3(0.07f, 0.06f, -0.03f), new Vector3(10f, 45f, -45f)),
            new Key(0.42f, new Vector3(-0.3f, -0.01f, 0.14f), new Vector3(48f, -40f, -85f)),
            new Key(0.55f, new Vector3(-0.36f, -0.05f, 0.08f), new Vector3(48f, -62f, -80f)),
            new Key(1f, Vector3.zero, Vector3.zero)
        },
        new[]
        {
            new Key(0f, Vector3.zero, Vector3.zero),
            new Key(0.2f, new Vector3(-0.02f, 0.17f, -0.02f), new Vector3(-28f, 8f, -20f)),
            new Key(0.42f, new Vector3(-0.17f, -0.02f, 0.17f), new Vector3(62f, 0f, -45f)),
            new Key(0.55f, new Vector3(-0.2f, -0.1f, 0.12f), new Vector3(82f, -6f, -50f)),
            new Key(1f, Vector3.zero, Vector3.zero)
        },
        new[]
        {
            new Key(0f, Vector3.zero, Vector3.zero),
            new Key(0.2f, new Vector3(0.03f, 0.02f, -0.1f), new Vector3(42f, 12f, -70f)),
            new Key(0.42f, new Vector3(-0.12f, 0.05f, 0.24f), new Vector3(48f, 14f, -95f)),
            new Key(0.55f, new Vector3(-0.12f, 0.04f, 0.22f), new Vector3(48f, 14f, -95f)),
            new Key(1f, Vector3.zero, Vector3.zero)
        },
        // Вила: лише вперед
        new[]
        {
            new Key(0f, Vector3.zero, Vector3.zero),
            new Key(0.24f, new Vector3(0.02f, 0.02f, -0.18f), new Vector3(3f, 2f, 0f)),
            new Key(0.44f, new Vector3(-0.1f, 0.07f, 0.34f), new Vector3(7f, 7f, 0f)),
            new Key(0.56f, new Vector3(-0.1f, 0.06f, 0.3f), new Vector3(7f, 7f, 0f)),
            new Key(1f, Vector3.zero, Vector3.zero)
        }
    };
    // Ліва рука без зброї: перед грудьми, а за набоями - на поясі за межами екрана
    private static readonly Pose GuardHand = new Pose(new Vector3(-0.25f, -0.27f, 0.36f), Quaternion.LookRotation(new Vector3(0.3f, 0.5f, 0.8f), new Vector3(-0.75f, 0.5f, -0.1f)));
    private static readonly Pose PouchHand = new Pose(new Vector3(-0.16f, -0.55f, 0.22f), Quaternion.Euler(-20f, 30f, 120f));

    [SerializeField] private Pl_weapons weapons;
    [SerializeField] private Pl_move move;
    [SerializeField] private Pl_vault vault;
    [SerializeField] private WeaponSound sound;
    [SerializeField] private Vector3 rightElbow = new Vector3(0.4f, -0.5f, -0.04f);
    [SerializeField] private Vector3 leftElbow = new Vector3(-0.38f, -0.5f, 0f);

    [Header("Віддача моделі")]
    [SerializeField] private float kickDistance = 0.045f;
    [SerializeField] private float kickAngle = 3.5f;

    [Header("Рух")]
    [SerializeField] private float bobAmount = 0.012f;
    [SerializeField] private float bobSpeed = 1.6f;
    [Tooltip("Наскільки зброя відстає від повороту камери")]
    [SerializeField] private float swayAmount = 0.018f;
    [SerializeField] private float maxSway = 5f;

    private readonly Dictionary<WeaponData, WeaponModel> models = new Dictionary<WeaponData, WeaponModel>();
    private Rigidbody body;
    private Transform eye;
    private GameObject arms;
    private WeaponHand right;
    private WeaponHand left;
    private WeaponModel active;
    private WeaponData data;

    private Spring recoilMove;
    private Spring recoilTurn;
    private Spring landing;
    private Vector2 sway;
    private Quaternion lastLook;
    private float bobPhase;
    private float bobWeight;
    private float sprintWeight;
    private float crouchWeight;
    private float vaultWeight;
    private float reloadWeight;
    private float fallSpeed;
    private bool wasGrounded = true;

    private float shotAge = 10f;
    private float cycle = 1f;
    private float cycleDelay;
    private float swing = 1f;
    private int attack;
    private float cylinderAngle;
    private float cylinderTarget;
    private float slideLock;
    private bool wasReloading;
    private float lastReload;
    private int handState;

    public Vector3 MuzzlePosition => active.Muzzle.position;
    // Перезаряджається рукою після кожного пострілу, набої по одному
    private bool Pumped => data.mechanism == WeaponMechanism.Pump || data.mechanism == WeaponMechanism.Lever;

    private void Awake()
    {
        body = move.GetComponent<Rigidbody>();
        eye = transform.parent;
        lastLook = eye.rotation;
        CreateArms();
    }

    // Нове життя: інші лапи й інша зброя
    public void Reload()
    {
        foreach (WeaponModel model in models.Values) Destroy(model.Root);
        models.Clear();
        active = null;
        Destroy(arms);
        CreateArms();
        arms.SetActive(false);
    }

    private void CreateArms()
    {
        arms = new GameObject("Arms");
        arms.transform.SetParent(eye, false);
        // Руки такі, як у вибраної тварини
        GameObject hands = weapons.Character.hands;
        right = new WeaponHand(hands, arms.transform, false, rightElbow);
        left = new WeaponHand(hands, arms.transform, true, leftElbow);
        ViewerFilter.Add(arms, eye.GetComponent<Camera>(), true);
    }

    // Порожні лапи: гравець удає тварину
    public void Hide()
    {
        if (active != null) active.Root.SetActive(false);
        active = null;
        arms.SetActive(false);
    }

    public void Show(WeaponData weapon, AttachmentData[] fitted)
    {
        arms.SetActive(true);
        if (active != null) active.Root.SetActive(false);
        data = weapon;
        if (!models.TryGetValue(weapon, out active))
        {
            active = new WeaponModel(weapon, transform);
            active.Fit(fitted);
            ViewerFilter.Add(active.Root, eye.GetComponent<Camera>(), true);
            models.Add(weapon, active);
        }
        active.Root.SetActive(true);

        recoilMove.Reset();
        recoilTurn.Reset();
        shotAge = 10f;
        cycle = 1f;
        swing = 1f;
        attack = -1;
        reloadWeight = 0f;
        wasReloading = false;
        lastReload = 0f;
        handState = 0;
        cylinderAngle = cylinderTarget = 0f;
        slideLock = 0f;
        right.SkipBlend();
        left.SkipBlend();
        Animate(0f);
    }

    public void Kick()
    {
        // Важча зброя штовхає сильніше
        float power = Mathf.Lerp(0.6f, 1.9f, Mathf.InverseLerp(0.3f, 4f, data.recoilUp));
        float steady = Mathf.Lerp(1f, 0.45f, weapons.AimProgress);
        recoilMove.Push(new Vector3(Random.Range(-0.1f, 0.1f), 0.12f, -1f) * (kickDistance * power * steady));
        recoilTurn.Push(new Vector3(-1f, Random.Range(-0.35f, 0.35f), Random.Range(-0.6f, 0.6f)) * (kickAngle * power * steady * steady));

        sound.Shot(data);
        shotAge = 0f;
        cylinderTarget += 60f;
        if (Pumped) StartCycle(0.1f);
        if (data.mechanism == WeaponMechanism.BoltAction) StartCycle(0.18f);
    }

    public void Swing()
    {
        sound.Mechanics(sound.swing, data);
        swing = 0f;
        attack = data.meleeStyle == MeleeStyle.Thrust ? 3 : (attack + 1) % (data.meleeStyle == MeleeStyle.Chop ? 2 : 3);
    }

    // Удар у щось влучив
    public void Strike() => sound.Mechanics(data.hitSound, data);

    private void StartCycle(float delay)
    {
        cycle = 0f;
        cycleDelay = delay;
    }

    private void LateUpdate()
    {
        Animate(Time.deltaTime);
    }

    private void Animate(float dt)
    {
        if (active == null) return;
        UpdateTimers(dt);
        UpdateMovement(dt);

        float reload = weapons.ReloadProgress;
        transform.SetLocalPositionAndRotation(GunPosition(reload, out Vector3 angles), Quaternion.Euler(angles));

        // В оптику дивимось без моделі
        bool visible = !(data.scoped && weapons.AimProgress > 0.9f);
        if (active.Root.activeSelf != visible) active.Root.SetActive(visible);
        if (arms.activeSelf != visible) arms.SetActive(visible);

        PoseParts(reload, dt);
        PoseHands(reload, dt);
        active.AimReticle(eye.position);
    }

    private void UpdateTimers(float dt)
    {
        shotAge += dt;
        swing = Mathf.Min(1f, swing + dt / Mathf.Min(0.42f, data.SecondsPerShot * 0.95f));

        bool reloading = weapons.IsReloading;
        if (reloading) cycle = 1f;
        else if (cycleDelay > 0f) cycleDelay -= dt;
        else
        {
            float before = cycle;
            cycle = Mathf.Min(1f, cycle + dt / CycleTime);
            CycleSounds(before, cycle);
        }
        // Дробовик, заряджений з порожнього, треба ще пересмикнути
        if (wasReloading && !reloading && Pumped
            && weapons.ReloadedFromEmpty && weapons.Ammo > 0) StartCycle(0.12f);
        wasReloading = reloading;

        float progress = weapons.ReloadProgress;
        // Дробовик починає кожен набій з нуля
        if (reloading) ReloadSounds(progress < lastReload ? 0f : lastReload, progress);
        lastReload = progress;

        // У кінці перезарядки зброя заздалегідь повертається на місце
        bool tilted = reloading && (data.reloadOneByOne || weapons.ReloadProgress < 0.86f);
        reloadWeight = Mathf.MoveTowards(reloadWeight, tilted ? 1f : 0f, dt * 5f);

        cylinderAngle = Mathf.MoveTowards(cylinderAngle, cylinderTarget, dt * 700f);
        recoilMove.Update(dt);
        recoilTurn.Update(dt);
        landing.Update(dt);
    }

    // Моменти звуків збігаються з рухом частин у PoseParts
    private void CycleSounds(float from, float to)
    {
        bool pump = Pumped;
        if (Passed(from, to, pump ? 0.05f : 0.34f)) sound.Mechanics(pump ? sound.pumpBack : sound.boltBack, data);
        if (Passed(from, to, pump ? 0.5f : 0.54f)) sound.Mechanics(pump ? sound.pumpForward : sound.boltForward, data);
    }

    private void ReloadSounds(float from, float to)
    {
        switch (data.mechanism)
        {
            case WeaponMechanism.Pump:
            case WeaponMechanism.Lever:
                if (Passed(from, to, 0.45f)) sound.Mechanics(sound.shellIn, data);
                break;
            case WeaponMechanism.Crossbow:
                if (Passed(from, to, 0.41f)) sound.Mechanics(sound.boltBack, data);
                if (Passed(from, to, 0.77f)) sound.Mechanics(sound.shellIn, data);
                break;
            case WeaponMechanism.Revolver:
            case WeaponMechanism.Break:
                if (Passed(from, to, 0.1f)) sound.Mechanics(sound.cylinderOpen, data);
                if (Passed(from, to, 0.32f)) sound.Mechanics(sound.roundsOut, data);
                if (Passed(from, to, 0.67f)) sound.Mechanics(sound.roundsIn, data);
                if (Passed(from, to, 0.81f)) sound.Mechanics(sound.cylinderClose, data);
                break;
            default:
                if (Passed(MagazineTime(from), MagazineTime(to), 0.23f)) sound.Mechanics(sound.magOut, data);
                if (Passed(MagazineTime(from), MagazineTime(to), 0.72f)) sound.Mechanics(sound.magIn, data);
                if (Passed(RackTime(from), RackTime(to), 0.34f)) sound.Mechanics(sound.boltBack, data);
                if (Passed(RackTime(from), RackTime(to), 0.56f)) sound.Mechanics(sound.boltForward, data);
                if (data.mechanism == WeaponMechanism.Pistol && weapons.ReloadedFromEmpty && Passed(from, to, 0.84f))
                    sound.Mechanics(sound.boltForward, data);
                break;
        }
    }

    private static bool Passed(float from, float to, float moment)
    {
        return from < moment && to >= moment;
    }

    private float CycleTime => data.mechanism == WeaponMechanism.BoltAction
        ? Mathf.Min(0.95f, data.SecondsPerShot * 0.8f)
        : Mathf.Min(0.5f, data.SecondsPerShot * 0.8f);

    private void UpdateMovement(float dt)
    {
        Vector3 velocity = body.linearVelocity;
        float speed = new Vector2(velocity.x, velocity.z).magnitude;
        bool walking = move.IsGrounded && !move.IsSliding && speed > 0.5f;
        bobWeight = Mathf.MoveTowards(bobWeight, walking ? 1f : 0f, dt * 5f);
        bobPhase += speed * bobSpeed * dt;

        // На бігу зброя притиснута до тіла, але для пострілу одразу дивиться вперед
        bool shooting = shotAge < 0.6f || cycle < 1f;
        bool carried = move.IsSprinting && !shooting && !weapons.IsReloading && swing >= 1f;
        sprintWeight = Mathf.MoveTowards(sprintWeight, carried ? 1f : 0f, dt * (shooting ? 14f : 5f));
        crouchWeight = Mathf.MoveTowards(crouchWeight, move.IsCrouching || move.IsSliding ? 1f : 0f, dt * 5f);
        vaultWeight = Mathf.MoveTowards(vaultWeight, vault.IsVaulting ? 1f : 0f, dt * 7f);

        // Приземлення: зброя просідає тим сильніше, чим вище падали
        if (move.IsGrounded && !wasGrounded && fallSpeed > 2f)
            landing.Push(Vector3.down * Mathf.Min(fallSpeed * 0.006f, 0.08f));
        wasGrounded = move.IsGrounded;
        fallSpeed = -velocity.y;

        // Зброя трохи відстає від повороту камери
        Vector2 target = Vector2.zero;
        if (dt > 0f)
        {
            Vector3 turn = (Quaternion.Inverse(lastLook) * eye.rotation).eulerAngles;
            target = Vector2.ClampMagnitude(
                new Vector2(Mathf.DeltaAngle(0f, turn.x), Mathf.DeltaAngle(0f, turn.y)) * (swayAmount / dt), maxSway);
        }
        lastLook = eye.rotation;
        sway = Vector2.Lerp(sway, target, 1f - Mathf.Exp(-12f * dt));
    }

    private Vector3 GunPosition(float reload, out Vector3 angles)
    {
        float aim = Mathf.SmoothStep(0f, 1f, weapons.AimProgress);
        float free = 1f - aim;
        Vector3 aimed = new Vector3(-active.Sight.x, -active.Sight.y, data.aimDistance - active.Sight.z);
        Vector3 position = Vector3.Lerp(data.hipPosition, aimed, aim);
        // Ніж тримаємо вістрям угору, стволи від стегна ледь повернуті до центру
        angles = data.IsMelee ? data.meleeAngles : new Vector3(0f, -2f, -3f) * free;

        // Крок, дихання та поворот камери
        float bob = bobWeight * Mathf.Lerp(1f, 0.08f, aim) * Mathf.Lerp(1f, 1.9f, sprintWeight);
        float side = Mathf.Cos(bobPhase);
        float down = -Mathf.Abs(Mathf.Sin(bobPhase));
        position += new Vector3(side, down, 0f) * (bobAmount * bob);
        angles += new Vector3(down * 1.2f, side * 0.9f, side * -1.4f) * bob;
        position.y += Mathf.Sin(Time.time * 1.7f) * 0.0025f * free;
        float lag = Mathf.Lerp(1f, 0.12f, aim);
        angles += new Vector3(-sway.x, -sway.y, sway.y * 0.6f) * lag;
        position += new Vector3(-sway.y, sway.x, 0f) * (0.0022f * lag);

        position += recoilMove.Value + landing.Value * Mathf.Lerp(1f, 0.3f, aim);
        angles += recoilTurn.Value;

        // Присідання: зброя нахилена. Біг: притиснута до тіла поперек екрана
        angles.z -= 7f * crouchWeight * free;
        float sprint = Mathf.SmoothStep(0f, 1f, sprintWeight);
        position += (data.IsMelee ? new Vector3(0.02f, -0.06f, -0.04f) : new Vector3(-0.05f, -0.05f, -0.06f)) * sprint;
        angles += (data.IsMelee ? new Vector3(12f, 0f, -12f) : new Vector3(16f, -38f, 8f)) * sprint;

        // Діставання: виринає знизу. Під час перелазу зброя опущена
        float drawn = EaseOut(weapons.EquipProgress);
        float lowered = Mathf.Max(1f - drawn, Mathf.SmoothStep(0f, 1f, vaultWeight) * 0.8f);
        position += new Vector3(0.05f, -0.38f, -0.08f) * lowered;
        angles += new Vector3(38f, -18f, 28f) * lowered;

        AddReload(reload, ref position, ref angles);
        AddCycle(free, ref position, ref angles);

        if (swing < 1f)
        {
            Sample(Attacks[attack], swing, out Vector3 strike, out Vector3 strikeAngles);
            position += strike;
            angles += strikeAngles;
        }

        // Біля стіни прибираємо зброю назад, щоб вона не проходила крізь неї
        float reach = position.z + active.Length + 0.05f;
        if (Physics.Raycast(eye.position, eye.forward, out RaycastHit wall, reach,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            position.z -= Mathf.Min(reach - wall.distance, 0.45f);
        return position;
    }

    private void AddReload(float t, ref Vector3 position, ref Vector3 angles)
    {
        float weight = Mathf.SmoothStep(0f, 1f, reloadWeight);
        if (weight <= 0f) return;

        switch (data.mechanism)
        {
            case WeaponMechanism.Pump:
            case WeaponMechanism.Lever:
                // Перевернута до гравця, кожен набій трохи підштовхує її
                position += new Vector3(-0.08f, 0.05f, -0.04f) * weight;
                angles += new Vector3(-16f, 14f, -38f) * weight;
                position.y += Window(t, 0.4f, 0.52f, 0.55f, 0.75f) * 0.012f;
                break;
            case WeaponMechanism.Break:
                // Стволи падають униз, тож казенник відкривається просто перед очима
                position += new Vector3(-0.07f, 0.02f, 0f) * weight;
                angles += new Vector3(-6f, 10f, -14f) * weight;
                angles.x -= Window(t, 0.2f, 0.28f, 0.36f, 0.48f) * 16f;
                angles.x -= Window(t, 0.76f, 0.83f, 0.85f, 0.95f) * 7f;
                break;
            case WeaponMechanism.Crossbow:
                position += new Vector3(-0.1f, 0.03f, 0.02f) * weight;
                angles += new Vector3(14f, 6f, -10f) * weight;
                position.z -= Window(t, 0.2f, 0.4f, 0.43f, 0.52f) * 0.03f;
                break;
            case WeaponMechanism.Revolver:
                position += new Vector3(-0.06f, 0.05f, -0.03f) * weight;
                angles += new Vector3(-6f, 10f, 12f) * weight;
                // Ствол угору, щоб гільзи випали
                angles.x -= Window(t, 0.2f, 0.28f, 0.38f, 0.48f) * 48f;
                angles.x += Window(t, 0.5f, 0.6f, 0.76f, 0.86f) * 14f;
                angles.z -= Window(t, 0.78f, 0.82f, 0.84f, 0.92f) * 18f;
                break;
            default:
                position += (data.mechanism == WeaponMechanism.Pistol ? new Vector3(-0.07f, 0.06f, -0.04f) : new Vector3(-0.07f, 0.07f, -0.05f)) * weight;
                angles += new Vector3(-14f, 12f, -26f) * weight;
                float s = MagazineTime(t);
                // Магазин виривається вниз, новий вбивається знизу
                angles.x += Window(s, 0.2f, 0.27f, 0.3f, 0.42f) * 5f;
                float insert = Window(s, 0.74f, 0.79f, 0.8f, 0.93f);
                position.y += insert * 0.022f;
                angles.x -= insert * 5f;
                float rack = RackPull(t);
                position.z -= rack * 0.018f;
                angles.z -= rack * 7f;
                break;
        }
    }

    private void AddCycle(float free, ref Vector3 position, ref Vector3 angles)
    {
        if (cycle >= 1f || cycleDelay > 0f) return;
        float look = Mathf.Lerp(0.25f, 1f, free);
        if (Pumped)
        {
            float pull = PumpPull;
            position.z -= pull * 0.02f * look;
            angles += (data.mechanism == WeaponMechanism.Lever ? new Vector3(-7f, 2f, -5f) : new Vector3(3f, 0f, 6f)) * (pull * look);
        }
        else
        {
            float hold = Window(cycle, 0f, 0.25f, 0.75f, 1f);
            position += new Vector3(-0.02f, 0.01f, -0.02f) * (hold * look);
            angles += new Vector3(-3f, 4f, 14f) * (hold * look);
        }
    }

    private float PumpPull => cycleDelay > 0f ? 0f : Window(cycle, 0f, 0.38f, 0.45f, 0.85f);

    // Частина перезарядки до вставленого магазину. З порожнього лишається час пересмикнути затвор
    private float MagazineTime(float t)
    {
        return Mathf.Clamp01(t / (weapons.ReloadedFromEmpty && data.mechanism != WeaponMechanism.Pistol ? 0.62f : 0.82f));
    }

    private float RackTime(float t)
    {
        bool racks = weapons.IsReloading && weapons.ReloadedFromEmpty && active.BoltGrip != null;
        return racks ? Mathf.InverseLerp(0.62f, 0.93f, t) : 0f;
    }

    private float RackPull(float t)
    {
        return Window(RackTime(t), 0.32f, 0.52f, 0.56f, 0.66f);
    }

    private void PoseParts(float t, float dt)
    {
        bool reloading = weapons.IsReloading;
        float shot = Window(shotAge, 0f, 0.02f, 0.025f, 0.075f);
        bool melee = data.IsMelee;

        active.Trigger?.Set(Vector3.zero, new Vector3(melee ? 0f : TriggerPull * 18f, 0f, 0f));
        active.Hammer?.Set(Vector3.zero, new Vector3(Window(shotAge, 0f, 0.02f, 0.05f, 0.2f) * 35f, 0f, 0f));
        active.Pump?.Set(Vector3.back * (0.085f * PumpPull), Vector3.zero);
        active.Lever?.Set(Vector3.zero, new Vector3(-50f * PumpPull, 0f, 0f));
        active.Barrel?.Set(Vector3.zero, new Vector3(reloading ? 36f * Window(t, 0.08f, 0.19f, 0.78f, 0.86f) : 0f, 0f, 0f));
        if (data.mechanism == WeaponMechanism.Crossbow) active.SetString(StringPull(reloading, t));

        // Затвор
        float pull = data.mechanism == WeaponMechanism.BoltAction ? 0f : shot;
        float turn = 0f;
        float rack = RackTime(t);
        if (data.mechanism == WeaponMechanism.BoltAction)
        {
            float c = reloading ? rack : cycleDelay > 0f ? 0f : cycle;
            turn = Window(c, 0.22f, 0.34f, 0.66f, 0.78f);
            pull = Window(c, 0.34f, 0.48f, 0.52f, 0.66f);
        }
        else if (Pumped) pull = PumpPull;
        else pull = Mathf.Max(pull, RackPull(t));

        if (data.mechanism == WeaponMechanism.Pistol)
        {
            // Без набоїв затвор лишається позаду, а після нового магазину клацає вперед
            bool locked = weapons.Ammo <= 0 && !(reloading && t > 0.84f);
            slideLock = locked && shotAge > 0.02f ? 1f : Mathf.MoveTowards(slideLock, 0f, dt / 0.05f);
            pull = Mathf.Max(pull, slideLock);
        }
        float travel = data.mechanism == WeaponMechanism.Pistol ? 0.036f : 0.07f;
        // Затвор гвинтівки обертається навколо своєї осі, ручка йде вгору
        active.Bolt?.Set(Vector3.back * (travel * pull), new Vector3(0f, 0f, turn * 60f));

        if (active.Mag != null)
        {
            float s = reloading ? MagazineTime(t) : 1f;
            float removed = Window(s, 0.22f, 0.42f, 0.56f, 0.78f);
            active.Mag.Set(new Vector3(-0.08f, -0.42f, -0.05f) * removed, new Vector3(22f * removed, 0f, 12f * removed));
        }

        if (active.Cylinder != null)
        {
            float open = reloading ? Window(t, 0.1f, 0.2f, 0.78f, 0.85f) : 0f;
            // Барабан відкидається вліво навколо осі під ним
            Quaternion swingOut = Quaternion.Euler(0f, 0f, 85f * open);
            Vector3 arm = new Vector3(0.006f, 0.026f, 0f);
            active.Cylinder.Set(swingOut * arm - arm, new Vector3(0f, 0f, 85f * open + cylinderAngle));
        }
    }

    // Без стріли тятива спущена, доки її не натягне рука
    private float StringPull(bool reloading, float t)
    {
        if (!reloading) return weapons.Ammo > 0 ? 1f : 0f;
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.42f, t));
    }

    private float TriggerPull => Window(shotAge, 0f, 0.015f, 0.06f, 0.13f);

    private void PoseHands(float t, float dt)
    {
        bool reloading = weapons.IsReloading;
        bool cycling = cycle < 1f && cycleDelay <= 0f;
        // Перехід між діями починаємо з поточного положення руки
        int state = reloading ? 1 : cycling && data.mechanism == WeaponMechanism.BoltAction ? 2 : 0;
        if (state != handState)
        {
            right.StartBlend();
            left.StartBlend();
            handState = state;
        }

        Pose rightTarget = Local(active.GripR);
        Pose support = active.GripL != null ? Local(active.GripL) : GuardHand;
        Pose leftTarget = support;
        float rightCurl = 1f;
        float leftCurl = active.GripL == null ? 1.3f : data.IsMelee ? 1f : 0.78f;
        float onTrigger = data.IsMelee ? 0f : 1f;

        // Затвор пересмикує рука з того боку, де ручка
        float rackTime = reloading ? RackTime(t) : state == 2 ? cycle : 0f;
        float onBolt = active.BoltGrip != null ? Window(rackTime, 0f, 0.22f, 0.76f, 1f) : 0f;
        bool boltOnRight = active.BoltGrip != null && active.Root.transform.InverseTransformPoint(active.BoltGrip.position).x > 0f;

        if (reloading) ReloadHand(t, ref leftTarget, ref leftCurl);

        if (onBolt > 0f)
        {
            Pose bolt = Local(active.BoltGrip);
            if (boltOnRight)
            {
                rightTarget = Mix(rightTarget, bolt, onBolt);
                rightCurl = Mathf.Lerp(1f, 0.8f, onBolt);
                onTrigger = 1f - onBolt;
            }
            else leftTarget = Mix(leftTarget, bolt, onBolt);
        }

        // Ліва рука береться за зброю трохи пізніше за праву
        float joined = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.95f, weapons.EquipProgress));
        leftTarget = Mix(PouchHand, leftTarget, joined);
        // Під час удару ножем ліва рука відходить, щоб не заступати
        if (data.IsMelee && active.GripL == null)
        {
            leftTarget.position += new Vector3(-0.05f, -0.07f, -0.06f) * Window(swing, 0f, 0.2f, 0.6f, 1f);
            leftTarget.position += new Vector3(0f, Mathf.Sin(bobPhase) * 0.02f * bobWeight, 0f);
        }

        right.Solve(rightTarget, rightCurl, onTrigger, TriggerPull, dt);
        left.Solve(leftTarget, leftCurl, 0f, 0f, dt);
        PoseLooseAmmo(reloading, t);
    }

    private void ReloadHand(float t, ref Pose target, ref float curl)
    {
        if (Pumped)
        {
            // З пояса до вікна, проштовхнути набій, назад на пояс
            Pose port = Local(active.Port);
            port.position += transform.localRotation * Vector3.forward * (0.03f * Window(t, 0.42f, 0.56f, 0.6f, 0.8f));
            target = Mix(PouchHand, port, Window(t, 0f, 0.4f, 0.62f, 1f));
            curl = 0.7f;
        }
        else if (data.mechanism == WeaponMechanism.Break)
        {
            // Цівка ламає стволи, далі по набої, вкласти їх і закрити
            target = Mix(target, PouchHand, Window(t, 0.28f, 0.42f, 0.5f, 0.66f));
            target = Mix(target, Local(active.Port), Window(t, 0.5f, 0.62f, 0.72f, 0.8f));
            curl = 0.7f;
        }
        else if (data.mechanism == WeaponMechanism.Crossbow)
        {
            // Відтягнути тятиву, взяти стрілу, покласти в жолоб
            Pose hook = Local(active.Port);
            hook.position += transform.localRotation * Vector3.forward * (WeaponModel.StringTravel * (1f - StringPull(true, t)));
            target = Mix(target, hook, Window(t, 0.06f, 0.2f, 0.44f, 0.54f));
            target = Mix(target, PouchHand, Window(t, 0.46f, 0.57f, 0.6f, 0.74f));
            target = Mix(target, Local(active.Port), Window(t, 0.62f, 0.75f, 0.82f, 0.95f));
            curl = 0.75f;
        }
        else if (data.mechanism == WeaponMechanism.Revolver)
        {
            target = Mix(target, Local(active.MagGrip), Window(t, 0f, 0.1f, 0.88f, 1f));
            target = Mix(target, PouchHand, Window(t, 0.32f, 0.44f, 0.5f, 0.66f));
            curl = 0.6f;
        }
        else if (active.MagGrip != null)
        {
            float s = MagazineTime(t);
            float holding = Window(s, 0f, 0.2f, 0.84f, 1f);
            target = Mix(target, Local(active.MagGrip), holding);
            // Долоня розкривається дорогою до магазину і стискається на ньому
            curl = Mathf.Lerp(0.25f, 0.85f, Mathf.Max(Window(s, 0.12f, 0.22f, 0.82f, 0.88f), Window(s, 0.94f, 1f, 2f, 3f)));
        }
    }

    // Набій або патрони револьвера, які несе ліва рука
    private void PoseLooseAmmo(bool reloading, float t)
    {
        if (active.Shell != null)
        {
            bool carried = reloading && t < 0.58f;
            active.Shell.Show(carried);
            if (carried) active.Shell.Transform.position = eye.TransformPoint(left.Pose.position);
        }

        if (active.Arrow != null)
        {
            active.Arrow.Set(Vector3.zero, Vector3.zero);
            active.Arrow.Show(reloading ? t > 0.56f : weapons.Ammo > 0);
            if (reloading)
                active.Arrow.Transform.position = Vector3.Lerp(eye.TransformPoint(left.Pose.position),
                    active.Arrow.RestWorld, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.68f, 0.78f, t)));
        }

        if (active.Rounds == null) return;
        active.Rounds.Set(Vector3.zero, Vector3.zero);
        bool dropped = reloading && t > 0.4f && t < 0.5f;
        active.Rounds.Show(!dropped);
        if (!reloading) return;
        if (t <= 0.4f)
            active.Rounds.Transform.localPosition += Vector3.back * (0.16f * Mathf.Pow(Mathf.InverseLerp(0.27f, 0.4f, t), 2f));
        else if (t >= 0.5f)
            active.Rounds.Transform.position = Vector3.Lerp(eye.TransformPoint(left.Pose.position),
                active.Rounds.RestWorld, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 0.72f, t)));
    }

    private Pose Local(Transform anchor)
    {
        return new Pose(eye.InverseTransformPoint(anchor.position), Quaternion.Inverse(eye.rotation) * anchor.rotation);
    }

    private static Pose Mix(Pose a, Pose b, float t)
    {
        return new Pose(Vector3.Lerp(a.position, b.position, t), Quaternion.Slerp(a.rotation, b.rotation, t));
    }

    // Плавно 0 -> 1 між a і b, та назад 1 -> 0 між c і d
    private static float Window(float t, float a, float b, float c, float d)
    {
        return t < c ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t))
            : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(c, d, t));
    }

    // Швидко на початку, з ледь помітним перельотом у кінці
    private static float EaseOut(float t)
    {
        float x = t - 1f;
        return 1f + 2.2f * x * x * x + 1.2f * x * x;
    }

    private static void Sample(Key[] keys, float t, out Vector3 position, out Vector3 angles)
    {
        int i = 1;
        while (i < keys.Length - 1 && t > keys[i].Time) i++;
        float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(keys[i - 1].Time, keys[i].Time, t));
        position = Vector3.Lerp(keys[i - 1].Position, keys[i].Position, k);
        angles = Vector3.Lerp(keys[i - 1].Angles, keys[i].Angles, k);
    }
}
