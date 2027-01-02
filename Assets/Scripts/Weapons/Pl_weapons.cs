using System;
using UnityEngine;
using UnityEngine.InputSystem;

// Зброя гравця: вибір, стрільба, прицілювання, перезарядка, удари ножем.
// Три зброї та їхні модифікації вибирають у головному меню (PlayerChoice).
// Характеристики лежать у WeaponData, вигляд у руках показує Pl_weaponView.
[RequireComponent(typeof(Pl_move), typeof(Pl_vault), typeof(WeaponEffects))]
public class Pl_weapons : MonoBehaviour
{
    private const float KnifeRadius = 0.25f;
    // Натискання трохи раніше, ніж зброя готова, не губиться
    private const float AttackBufferTime = 0.12f;
    // На якій відстані постріл лякає тварин
    public const float ShotScareRadius = 22f;

    // Набої пам'ятаються окремо для кожної зброї
    private class Slot
    {
        // Копія ассета, в якій характеристики вже враховують модифікації
        public WeaponData Data;
        public WeaponData Stock;
        public AttachmentData[] Fitted;
        public int Ammo;
        public int Reserve;
    }

    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private Pl_cameraMove look;
    [SerializeField] private Pl_weaponView view;
    [SerializeField] private GameCatalog catalog;
    [SerializeField] private LayerMask hitMask = Physics.DefaultRaycastLayers;
    [Tooltip("Для тестів: запас набоїв не закінчується")]
    [SerializeField] private bool infiniteReserve = true;
    [Tooltip("Чи можна стріляти на бігу. Прицілювання біг зупиняє завжди")]
    [SerializeField] private bool sprintWhileShooting = true;

    private Pl_move move;
    private Pl_vault vault;
    private WeaponEffects effects;
    private Rigidbody rb;
    private Collider ownCollider;
    private InputAction attackAction;
    private InputAction aimAction;
    private InputAction reloadAction;
    private InputAction nextAction;
    private InputAction previousAction;
    private readonly InputAction[] slotActions = new InputAction[PlayerChoice.WeaponSlots];

    private CharacterData character;
    private Slot[] slots;
    private int current;
    private float cooldown;
    private float equipTimer;
    private float reloadTimer;
    private float attackBuffer;
    // Скільки пострілів черги ще лишилося
    private int burstLeft;
    private bool locked;

    public WeaponData Weapon => slots[current].Data;
    public GameCatalog Catalog => catalog;
    // Ким гравець є в цьому житті. Вибір у меню після смерті діє з наступного
    public CharacterData Character
    {
        get
        {
            if (character == null) character = PlayerChoice.Character(catalog);
            return character;
        }
    }
    public bool MenuOpen => look.MenuOpen;
    public int Ammo => slots[current].Ammo;
    public int Reserve => slots[current].Reserve;
    public bool InfiniteReserve => infiniteReserve;
    // Зброю сховано: гравець удає тварину (Pl_disguise)
    public bool Holstered { get; private set; }
    public int CurrentSlot => current;

    // Підсилення від здібностей: темп стрільби з перезарядкою та шкода
    public float Haste { get; set; } = 1f;
    public float DamageBoost { get; set; } = 1f;
    // Скільки ще не можна взяти нічого, крім ножа
    public float DisarmLeft { get; private set; }

    // Руки зайняті: зброю не видно, і користуватися нею не можна
    public bool Locked
    {
        get => locked;
        set
        {
            if (locked == value) return;
            locked = value;
            if (Holstered) return;
            if (!locked)
            {
                Equip(Allowed(current));
                return;
            }
            IsReloading = false;
            AimProgress = 0f;
            view.Hide();
            ReleaseMovement();
        }
    }
    public float LastAttackTime { get; private set; } = float.NegativeInfinity;
    public bool IsReloading { get; private set; }
    // Чи почалась остання перезарядка з порожнього магазину
    public bool ReloadedFromEmpty { get; private set; }
    // Від 0 (від стегна) до 1 (повністю прицілився)
    public float AimProgress { get; private set; }
    public float EquipProgress => 1f - Mathf.Clamp01(equipTimer / Weapon.equipTime);
    public float ReloadProgress => IsReloading ? 1f - Mathf.Clamp01(reloadTimer / Weapon.reloadTime) : 0f;

    // Шкода, чи в голову, чи вбив
    public event Action<float, bool, bool> HitLanded;

    // Постріл або удар: куди прилетіла кожна куля. За цим його показують інші гравці
    public event Action<Vector3[]> Fired;

    // Поточний розкид у градусах, його ж показує приціл
    public float Spread
    {
        get
        {
            WeaponData data = Weapon;
            Vector3 velocity = rb.linearVelocity;
            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            float moving = Mathf.Clamp01(speed / 9f) * data.moveSpread;
            if (!move.IsGrounded) moving = data.moveSpread * 2f;
            return Mathf.Lerp(data.hipSpread, data.aimSpread, AimProgress)
                + moving * Mathf.Lerp(1f, 0.4f, AimProgress);
        }
    }

    private void Awake()
    {
        move = GetComponent<Pl_move>();
        vault = GetComponent<Pl_vault>();
        effects = GetComponent<WeaponEffects>();
        rb = GetComponent<Rigidbody>();
        ownCollider = GetComponent<Collider>();

        attackAction = inputActions.FindAction("Player/Attack", true);
        aimAction = inputActions.FindAction("Player/Aim", true);
        reloadAction = inputActions.FindAction("Player/Reload", true);
        nextAction = inputActions.FindAction("Player/Next", true);
        previousAction = inputActions.FindAction("Player/Previous", true);
        for (int i = 0; i < slotActions.Length; i++)
            slotActions[i] = inputActions.FindAction("Player/Weapon" + (i + 1), true);

        CreateSlots();
    }

    // Нове життя: гравець міг вибрати іншого персонажа та іншу зброю
    public void LoadChoice()
    {
        character = PlayerChoice.Character(catalog);
        DestroySlots();
        CreateSlots();
        current = 0;
        view.Reload();
    }

    private void CreateSlots()
    {
        slots = new Slot[PlayerChoice.WeaponSlots];
        for (int i = 0; i < slots.Length; i++)
        {
            WeaponData stock = PlayerChoice.Weapon(catalog, (WeaponSlot)i);
            AttachmentData[] fitted = PlayerChoice.Mods(stock);
            WeaponData copy = Instantiate(stock);
            copy.name = stock.name;
            copy.ApplyAttachments(stock, fitted);
            slots[i] = new Slot { Data = copy, Stock = stock, Fitted = fitted, Ammo = copy.magazineSize, Reserve = copy.reserveAmmo };
        }
    }

    private void OnDestroy()
    {
        DestroySlots();
    }

    private void DestroySlots()
    {
        foreach (Slot slot in slots) Destroy(slot.Data);
    }

    private void Start()
    {
        if (!Holstered) Equip(0);
    }

    public WeaponData SlotWeapon(int index) => slots[index].Data;
    public AttachmentData[] SlotMods(int index) => slots[index].Fitted;

    public void Draw(int index)
    {
        Holstered = false;
        Equip(index);
    }

    public void Holster()
    {
        Holstered = true;
        IsReloading = false;
        AimProgress = 0f;
        attackBuffer = 0f;
        view.Hide();
        ReleaseMovement();
    }

    // Нове життя починається з повними магазинами
    public void Refill()
    {
        foreach (Slot slot in slots)
        {
            slot.Ammo = slot.Data.magazineSize;
            slot.Reserve = slot.Data.reserveAmmo;
        }
        LastAttackTime = float.NegativeInfinity;
    }

    public int Allowed(int slot) => DisarmLeft > 0f ? (int)WeaponSlot.Melee : slot;

    public void Disarm(float seconds)
    {
        DisarmLeft = seconds;
        if (!Holstered && !Locked && current != Allowed(current)) Equip(Allowed(current));
    }

    // Для здібностей, що теж нападають
    public void MarkAttack()
    {
        LastAttackTime = Time.time;
    }

    public void ReportHit(float damage, bool killed)
    {
        HitLanded?.Invoke(damage, false, killed);
    }

    public void ProjectileHit(WeaponData data, Collider target, Vector3 point, Vector3 direction, float boost)
    {
        float total = 0f;
        bool head = false;
        bool killed = false;
        ApplyDamage(target, point, direction, data.damage * boost, data.headMultiplier, ref total, ref head, ref killed);
        if (total > 0f) HitLanded?.Invoke(total, head, killed);
    }

    public void ExplodeHit(WeaponData data, Vector3 point, float boost)
    {
        float total = Blast.Hurt(point, data.blastRadius, data.damage * boost, data.edgeDamage, GetComponent<Health>(), out bool killed);
        if (total > 0f) HitLanded?.Invoke(total, false, killed);
    }

    private void OnEnable()
    {
        SetActionsEnabled(true);
    }

    private void OnDisable()
    {
        SetActionsEnabled(false);
        ReleaseMovement();
    }

    private void ReleaseMovement()
    {
        move.SprintBlocked = false;
        move.SpeedMultiplier = 1f;
        look.SetAim(0f, 0f);
    }

    private void Update()
    {
        DisarmLeft = Mathf.Max(DisarmLeft - Time.deltaTime, 0f);
        if (!Holstered && !Locked) Tick(Time.deltaTime);
    }

    private void Tick(float dt)
    {
        // Поки курсор вільний (меню, Esc), зброя не реагує
        bool active = look.HasControl && !vault.IsVaulting && !move.Stunned;

        float work = dt * Haste;
        cooldown = Mathf.Max(cooldown - work, -work);
        equipTimer -= dt;
        attackBuffer -= dt;

        if (active && DisarmLeft <= 0f) ReadSwitching();
        if (vault.IsVaulting) IsReloading = false;

        bool attackHeld = active && attackAction.IsPressed();
        if (active && attackAction.WasPressedThisFrame()) attackBuffer = AttackBufferTime;

        UpdateReload(active, work);
        UpdateAim(active, dt);

        move.SprintBlocked = !Weapon.IsMelee && (AimProgress > 0.1f || (attackHeld && !sprintWhileShooting));
        move.SpeedMultiplier = Weapon.moveSpeedMultiplier * Mathf.Lerp(1f, 0.65f, AimProgress);

        if (active) UpdateAttack(attackHeld);
    }

    private void ReadSwitching()
    {
        if (nextAction.WasPressedThisFrame()) Equip((current + 1) % slots.Length);
        else if (previousAction.WasPressedThisFrame()) Equip((current + slots.Length - 1) % slots.Length);

        for (int i = 0; i < slotActions.Length; i++)
            if (i != current && slotActions[i].WasPressedThisFrame()) Equip(i);
    }

    private void Equip(int index)
    {
        current = index;
        IsReloading = false;
        AimProgress = 0f;
        cooldown = 0f;
        attackBuffer = 0f;
        burstLeft = 0;
        equipTimer = Weapon.equipTime;
        view.Show(Weapon, slots[current].Fitted);
    }

    private void UpdateAim(bool active, float dt)
    {
        bool wantsAim = active && !Weapon.IsMelee && !IsReloading && equipTimer <= 0f && aimAction.IsPressed();
        AimProgress = Mathf.MoveTowards(AimProgress, wantsAim ? 1f : 0f, dt / Weapon.aimTime);
        look.SetAim(Mathf.SmoothStep(0f, 1f, AimProgress), Weapon.aimFov);
    }

    private void UpdateReload(bool active, float dt)
    {
        // Арбалет після пострілу одразу натягують знову
        bool spent = Weapon.mechanism == WeaponMechanism.Crossbow && slots[current].Ammo <= 0 && cooldown <= 0f;
        if (active && (spent || reloadAction.WasPressedThisFrame())) StartReload();
        if (!IsReloading) return;

        reloadTimer -= dt;
        if (reloadTimer > 0f) return;

        Slot slot = slots[current];
        int amount = slot.Data.reloadOneByOne ? 1 : slot.Data.magazineSize - slot.Ammo;
        if (!infiniteReserve)
        {
            amount = Mathf.Min(amount, slot.Reserve);
            slot.Reserve -= amount;
        }
        slot.Ammo += amount;

        IsReloading = false;
        if (slot.Data.reloadOneByOne) ContinueReload();
    }

    private void StartReload()
    {
        bool empty = slots[current].Ammo <= 0;
        if (!IsReloading && ContinueReload()) ReloadedFromEmpty = empty;
    }

    private bool ContinueReload()
    {
        Slot slot = slots[current];
        bool hasReserve = infiniteReserve || slot.Reserve > 0;
        if (IsReloading || slot.Data.IsMelee || equipTimer > 0f || !hasReserve
            || slot.Ammo >= slot.Data.magazineSize) return false;

        IsReloading = true;
        reloadTimer = slot.Data.reloadTime;
        return true;
    }

    private void UpdateAttack(bool attackHeld)
    {
        if (equipTimer > 0f) return;
        WeaponData data = Weapon;
        Slot slot = slots[current];

        bool wantsAttack = attackBuffer > 0f || burstLeft > 0 || (data.automatic && attackHeld);
        if (!wantsAttack) return;

        if (data.IsMelee)
        {
            if (cooldown > 0f) return;
            attackBuffer = 0f;
            cooldown = data.SecondsPerShot;
            Stab();
            return;
        }

        if (slot.Ammo <= 0)
        {
            burstLeft = 0;
            StartReload();
            return;
        }

        if (IsReloading)
        {
            // Дробовик можна перервати пострілом, магазин - ні
            if (!data.reloadOneByOne) return;
            IsReloading = false;
        }

        // Цикл, щоб темп стрільби не залежав від FPS
        while (cooldown <= 0f && slot.Ammo > 0)
        {
            cooldown += data.SecondsPerShot;
            attackBuffer = 0f;
            slot.Ammo--;
            if (data.burst > 1)
            {
                if (burstLeft == 0) burstLeft = data.burst;
                if (--burstLeft == 0) cooldown += data.burstPause;
            }
            Shoot();
            if (!data.automatic) break;
        }
    }

    private void Shoot()
    {
        LastAttackTime = Time.time;
        WeaponData data = Weapon;
        Transform eye = look.transform;
        if (!data.quiet) AnimalNpc.ScareAround(eye.position, ShotScareRadius);
        // В оптиці моделі не видно, тож куля летить з-під прицілу і спалах не засліплює
        bool throughScope = data.scoped && AimProgress > 0.9f;
        Vector3 muzzle = throughScope ? eye.position + eye.forward - eye.up * 0.1f : view.MuzzlePosition;
        float spread = Mathf.Tan(Spread * Mathf.Deg2Rad);

        if (data.projectile != null) ShootProjectile(data, SpreadDirection(eye, spread), muzzle);
        else ShootBullets(data, eye, spread, muzzle);

        if (!throughScope && !data.quiet) effects.ShowFlash(muzzle);
        view.Kick();
        float control = Mathf.Lerp(1f, 0.75f, AimProgress);
        look.AddRecoil(data.recoilUp * control,
            UnityEngine.Random.Range(-data.recoilSide, data.recoilSide) * control);
    }

    private static Vector3 SpreadDirection(Transform eye, float spread)
    {
        Vector2 offset = UnityEngine.Random.insideUnitCircle * spread;
        return (eye.forward + eye.right * offset.x + eye.up * offset.y).normalized;
    }

    private void ShootProjectile(WeaponData data, Vector3 direction, Vector3 muzzle)
    {
        Vector3 from = look.transform.position;
        Vector3 velocity = direction * data.projectileSpeed;
        Projectile.Launch(slots[current].Stock, this, rb, from, velocity, muzzle, DamageBoost);
        // Інші гравці повторять цей політ самі
        Fired?.Invoke(new[] { from, velocity });
    }

    private void ShootBullets(WeaponData data, Transform eye, float spread, Vector3 muzzle)
    {
        float totalDamage = 0f;
        bool anyHead = false;
        bool killed = false;
        var ends = new Vector3[data.pellets];

        for (int i = 0; i < data.pellets; i++)
        {
            Vector3 direction = SpreadDirection(eye, spread);

            if (!CastRay(eye.position, direction, data.range, out RaycastHit hit))
            {
                ends[i] = eye.position + direction * data.range;
                effects.ShowTracer(muzzle, ends[i]);
                continue;
            }

            ends[i] = hit.point;
            effects.ShowTracer(muzzle, hit.point);
            float distance = Vector3.Distance(eye.position, hit.point);
            float damage = data.DamageAt(distance) * DamageBoost;
            if (!ApplyDamage(hit.collider, hit.point, direction, damage, data.headMultiplier, ref totalDamage, ref anyHead, ref killed))
                effects.ShowImpact(hit.point, hit.normal);
        }

        if (totalDamage > 0f) HitLanded?.Invoke(totalDamage, anyHead, killed);

        Fired?.Invoke(ends);
    }

    private void Stab()
    {
        LastAttackTime = Time.time;
        WeaponData data = Weapon;
        Transform eye = look.transform;
        view.Swing();

        // Спершу точний промінь, а якщо не влучив - товща сфера, щоб ніж не був надто вибагливим
        if (!CastRay(eye.position, eye.forward, data.range, out RaycastHit hit)
            && !CastSphere(eye.position, eye.forward, data.range - KnifeRadius, out hit))
        {
            Fired?.Invoke(Array.Empty<Vector3>());
            return;
        }

        Fired?.Invoke(new[] { hit.point });
        view.Strike();
        float totalDamage = 0f;
        bool head = false;
        bool killed = false;
        if (ApplyDamage(hit.collider, hit.point, eye.forward, data.damage * DamageBoost, data.headMultiplier, ref totalDamage, ref head, ref killed))
        {
            if (totalDamage > 0f) HitLanded?.Invoke(totalDamage, head, killed);
        }
        else effects.ShowImpact(hit.point, hit.normal);
    }

    // Повертає false, якщо це не жива ціль, а стіна чи підлога
    private static bool ApplyDamage(Collider target, Vector3 point, Vector3 direction, float damage, float headMultiplier,
        ref float total, ref bool anyHead, ref bool killed)
    {
        Health health = target.GetComponentInParent<Health>();
        if (health == null) return false;
        if (health.IsDead) return true;

        bool head = target.TryGetComponent(out HeadHitbox _);
        if (head) damage *= headMultiplier;

        total += damage * (1f - health.Absorb);
        anyHead |= head;
        killed |= health.TakeDamage(damage, point, direction);
        return true;
    }

    private bool CastRay(Vector3 origin, Vector3 direction, float range, out RaycastHit hit)
    {
        if (!Physics.Raycast(origin, direction, out hit, range, hitMask, QueryTriggerInteraction.Ignore)) return false;
        if (hit.collider != ownCollider) return true;
        // Камера ще не опустилася в капсулу після присідання: продовжуємо промінь за собою
        Vector3 inside = hit.point + direction * 0.01f;
        return Physics.Raycast(inside, direction, out hit, range, hitMask, QueryTriggerInteraction.Ignore);
    }

    private bool CastSphere(Vector3 origin, Vector3 direction, float range, out RaycastHit hit)
    {
        return Physics.SphereCast(origin, KnifeRadius, direction, out hit, range, hitMask,
            QueryTriggerInteraction.Ignore) && hit.collider != ownCollider;
    }

    private void SetActionsEnabled(bool value)
    {
        SetEnabled(attackAction, value);
        SetEnabled(aimAction, value);
        SetEnabled(reloadAction, value);
        SetEnabled(nextAction, value);
        SetEnabled(previousAction, value);
        foreach (InputAction action in slotActions) SetEnabled(action, value);
    }

    private static void SetEnabled(InputAction action, bool value)
    {
        if (value) action.Enable();
        else action.Disable();
    }
}
