using System;
using UnityEngine;
using UnityEngine.InputSystem;

// Зброя гравця: вибір, стрільба, прицілювання, перезарядка, удари ножем.
// Характеристики лежать у WeaponData, вигляд у руках показує Pl_weaponView.
[RequireComponent(typeof(Pl_move), typeof(Pl_vault), typeof(WeaponEffects))]
public class Pl_weapons : MonoBehaviour
{
    private const float KnifeRadius = 0.25f;
    // Натискання трохи раніше, ніж зброя готова, не губиться
    private const float AttackBufferTime = 0.12f;

    // Набої пам'ятаються окремо для кожної зброї
    private class Slot
    {
        public WeaponData Data;
        public int Ammo;
        public int Reserve;
    }

    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private Pl_cameraMove look;
    [SerializeField] private Pl_weaponView view;
    [SerializeField] private WeaponData[] weapons;
    [SerializeField] private LayerMask hitMask = Physics.DefaultRaycastLayers;
    [Tooltip("Для тестів: запас набоїв не закінчується")]
    [SerializeField] private bool infiniteReserve = true;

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
    private readonly InputAction[] typeActions = new InputAction[5];

    private Slot[] slots;
    private int current;
    private float cooldown;
    private float equipTimer;
    private float reloadTimer;
    private float attackBuffer;

    public WeaponData Weapon => slots[current].Data;
    public int Ammo => slots[current].Ammo;
    public int Reserve => slots[current].Reserve;
    public bool InfiniteReserve => infiniteReserve;
    public bool IsReloading { get; private set; }
    // Чи почалась остання перезарядка з порожнього магазину
    public bool ReloadedFromEmpty { get; private set; }
    // Від 0 (від стегна) до 1 (повністю прицілився)
    public float AimProgress { get; private set; }
    public float EquipProgress => 1f - Mathf.Clamp01(equipTimer / Weapon.equipTime);
    public float ReloadProgress => IsReloading ? 1f - Mathf.Clamp01(reloadTimer / Weapon.reloadTime) : 0f;

    // Шкода, чи в голову, чи вбив
    public event Action<float, bool, bool> HitLanded;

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
        for (int i = 0; i < typeActions.Length; i++)
            typeActions[i] = inputActions.FindAction("Player/Weapon" + (i + 1), true);

        slots = new Slot[weapons.Length];
        for (int i = 0; i < weapons.Length; i++)
            slots[i] = new Slot { Data = weapons[i], Ammo = weapons[i].magazineSize, Reserve = weapons[i].reserveAmmo };
    }

    private void Start()
    {
        Equip(0);
    }

    private void OnEnable()
    {
        SetActionsEnabled(true);
    }

    private void OnDisable()
    {
        SetActionsEnabled(false);
        move.SprintBlocked = false;
        move.SpeedMultiplier = 1f;
        look.SetAim(0f, 0f);
    }

    private void Update()
    {
        Tick(Time.deltaTime);
    }

    private void Tick(float dt)
    {
        // Поки курсор вільний (меню, Esc), зброя не реагує
        bool active = Cursor.lockState == CursorLockMode.Locked && !vault.IsVaulting;

        cooldown = Mathf.Max(cooldown - dt, -dt);
        equipTimer -= dt;
        attackBuffer -= dt;

        if (active) ReadSwitching();
        if (vault.IsVaulting) IsReloading = false;

        bool attackHeld = active && attackAction.IsPressed();
        if (active && attackAction.WasPressedThisFrame()) attackBuffer = AttackBufferTime;

        UpdateReload(active, dt);
        UpdateAim(active, dt);

        // Під час стрільби та прицілювання не бігаємо
        move.SprintBlocked = !Weapon.IsMelee && (attackHeld || AimProgress > 0.1f);
        move.SpeedMultiplier = Weapon.moveSpeedMultiplier * Mathf.Lerp(1f, 0.65f, AimProgress);

        if (active) UpdateAttack(attackHeld);
    }

    private void ReadSwitching()
    {
        if (nextAction.WasPressedThisFrame()) Equip((current + 1) % slots.Length);
        else if (previousAction.WasPressedThisFrame()) Equip((current + slots.Length - 1) % slots.Length);

        for (int i = 0; i < typeActions.Length; i++)
            if (typeActions[i].WasPressedThisFrame()) EquipType((WeaponType)i);
    }

    // Повторне натискання тієї ж цифри дає наступну зброю цього виду
    private void EquipType(WeaponType type)
    {
        for (int offset = 1; offset <= slots.Length; offset++)
        {
            int index = Weapon.type == type ? (current + offset) % slots.Length : offset - 1;
            if (slots[index].Data.type != type) continue;
            if (index != current) Equip(index);
            return;
        }
    }

    private void Equip(int index)
    {
        current = index;
        IsReloading = false;
        AimProgress = 0f;
        cooldown = 0f;
        attackBuffer = 0f;
        equipTimer = Weapon.equipTime;
        view.Show(Weapon);
    }

    private void UpdateAim(bool active, float dt)
    {
        bool wantsAim = active && !Weapon.IsMelee && !IsReloading && equipTimer <= 0f && aimAction.IsPressed();
        AimProgress = Mathf.MoveTowards(AimProgress, wantsAim ? 1f : 0f, dt / Weapon.aimTime);
        look.SetAim(Mathf.SmoothStep(0f, 1f, AimProgress), Weapon.aimFov);
    }

    private void UpdateReload(bool active, float dt)
    {
        if (active && reloadAction.WasPressedThisFrame()) StartReload();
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

        bool wantsAttack = data.automatic ? attackHeld : attackBuffer > 0f;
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
            Shoot();
            if (!data.automatic) break;
        }
    }

    private void Shoot()
    {
        WeaponData data = Weapon;
        Transform eye = look.transform;
        // В оптиці моделі не видно, тож куля летить з-під прицілу і спалах не засліплює
        bool throughScope = data.scoped && AimProgress > 0.9f;
        Vector3 muzzle = throughScope ? eye.position + eye.forward - eye.up * 0.1f : view.MuzzlePosition;
        float spread = Mathf.Tan(Spread * Mathf.Deg2Rad);

        float totalDamage = 0f;
        bool anyHead = false;
        bool killed = false;

        for (int i = 0; i < data.pellets; i++)
        {
            Vector2 offset = UnityEngine.Random.insideUnitCircle * spread;
            Vector3 direction = (eye.forward + eye.right * offset.x + eye.up * offset.y).normalized;

            if (!CastRay(eye.position, direction, data.range, out RaycastHit hit))
            {
                effects.ShowTracer(muzzle, eye.position + direction * data.range);
                continue;
            }

            effects.ShowTracer(muzzle, hit.point);
            float distance = Vector3.Distance(eye.position, hit.point);
            if (!ApplyDamage(hit.collider, data.DamageAt(distance), ref totalDamage, ref anyHead, ref killed))
                effects.ShowImpact(hit.point, hit.normal);
        }

        if (totalDamage > 0f) HitLanded?.Invoke(totalDamage, anyHead, killed);

        if (!throughScope) effects.ShowFlash(muzzle);
        view.Kick();
        float control = Mathf.Lerp(1f, 0.75f, AimProgress);
        look.AddRecoil(data.recoilUp * control,
            UnityEngine.Random.Range(-data.recoilSide, data.recoilSide) * control);
    }

    private void Stab()
    {
        WeaponData data = Weapon;
        Transform eye = look.transform;
        view.Swing();

        // Спершу точний промінь, а якщо не влучив - товща сфера, щоб ніж не був надто вибагливим
        if (!CastRay(eye.position, eye.forward, data.range, out RaycastHit hit)
            && !CastSphere(eye.position, eye.forward, data.range - KnifeRadius, out hit)) return;

        float totalDamage = 0f;
        bool head = false;
        bool killed = false;
        if (ApplyDamage(hit.collider, data.damage, ref totalDamage, ref head, ref killed))
        {
            if (totalDamage > 0f) HitLanded?.Invoke(totalDamage, head, killed);
        }
        else effects.ShowImpact(hit.point, hit.normal);
    }

    // Повертає false, якщо це не жива ціль, а стіна чи підлога
    private bool ApplyDamage(Collider target, float damage, ref float total, ref bool anyHead, ref bool killed)
    {
        Health health = target.GetComponentInParent<Health>();
        if (health == null) return false;
        if (health.IsDead) return true;

        bool head = target.TryGetComponent(out HeadHitbox _);
        if (head) damage *= Weapon.headMultiplier;

        total += damage;
        anyHead |= head;
        killed |= health.TakeDamage(damage);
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
        foreach (InputAction action in typeActions) SetEnabled(action, value);
    }

    private static void SetEnabled(InputAction action, bool value)
    {
        if (value) action.Enable();
        else action.Disable();
    }
}
