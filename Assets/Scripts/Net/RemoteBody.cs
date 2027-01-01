using UnityEngine;

// Інший гравець, яким його бачать на цьому комп'ютері: та сама тварина або озброєна модель.
// Влучання й чужі здібності не діють тут, а пересилаються його власникові.
[RequireComponent(typeof(Health), typeof(Rigidbody), typeof(CapsuleCollider))]
[RequireComponent(typeof(WeaponEffects))]
public class RemoteBody : MonoBehaviour, IAffected
{
    // Коротке оглушення, як від удару коня, зірочок не показує
    public const float StarsFrom = 0.7f;
    private const float StarsTime = 1.8f;
    private const float FeetHeight = -1f;
    private const float PushSpeed = 3f;
    private const float LiftSpeed = 2f;
    private const float BodyTime = 10f;

    private NetPlayer player;
    private CharacterData character;
    private readonly WeaponData[] weapons = new WeaponData[PlayerChoice.WeaponSlots];
    private readonly AttachmentData[][] mods = new AttachmentData[PlayerChoice.WeaponSlots][];
    private Transform armedPlace;
    private AnimalModel animal;
    private CharacterModel standing;
    private CapsuleCollider capsule;
    private WeaponEffects effects;
    private PlayerState state;
    private int heldSlot = -1;
    private int endedLife = -1;
    private byte voice;
    private bool started;
    private bool abilityActive;
    private bool wasStunned;
    private float starsUntil;
    private float capsuleRadius;
    private float size = 1f;

    public Health Health { get; private set; }
    public Rigidbody Body { get; private set; }
    public CharacterData Character => character;
    public bool IsArmed => state.Rise >= 1f;
    public WeaponData HeldWeapon => weapons[state.Slot];
    public AttachmentData[] HeldMods => mods[state.Slot];
    public bool Hidden { get; private set; }
    // Що показує здібність, поки діє. Прибирається разом із нею
    public GameObject Made { get; set; }
    // Миша зменшується
    public float Size { get; set; } = 1f;

    public void Begin(NetPlayer owner, GameCatalog catalog, Loadout loadout)
    {
        player = owner;
        name = "Remote " + owner.Name;
        character = loadout.Character(catalog);
        for (int i = 0; i < weapons.Length; i++)
        {
            weapons[i] = loadout.Weapon(catalog, i);
            mods[i] = loadout.Mods(catalog, i);
        }

        Health = GetComponent<Health>();
        Body = GetComponent<Rigidbody>();
        capsule = GetComponent<CapsuleCollider>();
        capsuleRadius = capsule.radius;
        effects = GetComponent<WeaponEffects>();
        Health.SetMax(character.maxHealth);
        Health.Forward = (damage, point, direction) => player.SendHit(damage, point, direction, state.Life);

        armedPlace = new GameObject("Armed").transform;
        armedPlace.SetParent(transform, false);
        animal = Instantiate(character.animal, transform);
        standing = Instantiate(character.model, armedPlace);
        animal.transform.localPosition = standing.transform.localPosition = Vector3.up * FeetHeight;

        // Голова - окрема ціль, як і в тварин на карті
        BoxCollider head = standing.Head.gameObject.AddComponent<BoxCollider>();
        if (standing.Head.TryGetComponent(out MeshFilter shape))
        {
            head.center = shape.sharedMesh.bounds.center;
            head.size = shape.sharedMesh.bounds.size;
        }
        head.gameObject.AddComponent<HeadHitbox>();
    }

    public void Show(PlayerState next)
    {
        state = next;
        // Повідомлення про смерть приходить раніше за затриманий рух
        bool dead = state.Has(PlayerFlags.Dead) || state.Life == endedLife;
        Health.Show(dead ? 0f : state.Health);
        transform.position = state.Position;
        ShowAbility(!dead && state.Has(PlayerFlags.AbilityActive));

        if (dead)
        {
            animal.gameObject.SetActive(false);
            standing.gameObject.SetActive(false);
            capsule.enabled = false;
            return;
        }

        if (heldSlot != state.Slot)
        {
            heldSlot = state.Slot;
            standing.Hold(weapons[heldSlot], mods[heldSlot]);
        }
        size = Mathf.MoveTowards(size, Size, Time.deltaTime * 3f);
        animal.transform.localScale = Vector3.one * size;
        Pl_disguise.PoseTransition(animal, standing, state.Rise, size);
        capsule.enabled = standing.gameObject.activeSelf;
        MoveAnimal();
        MoveStanding();
        if (Hidden) SetRendering(false);

        bool stunned = state.Has(PlayerFlags.Stunned);
        // Хто оглушив сам, той уже бачить зірочки
        if (stunned && !wasStunned && Time.time > starsUntil) character.ability.effects.Stars(Health, StarsTime);
        wasStunned = stunned;
    }

    private void MoveAnimal()
    {
        Vector3 velocity = state.Velocity;
        velocity.y = 0f;
        animal.Speed = velocity.magnitude;
        animal.Eating = state.Has(PlayerFlags.Eating);
        animal.Lying = state.Has(PlayerFlags.Lying);
        animal.Airborne = state.Has(PlayerFlags.Airborne);
        animal.transform.rotation = Quaternion.FromToRotation(Vector3.up, state.Up) * Quaternion.Euler(0f, state.Heading, 0f);
        if (started && voice != state.Voice && animal.gameObject.activeSelf) animal.Say();
        voice = state.Voice;
        started = true;
    }

    private void MoveStanding()
    {
        bool armed = state.Rise >= 1f;
        bool vaulting = state.Has(PlayerFlags.Vaulting);
        Quaternion toLook = Quaternion.Euler(0f, -state.Yaw, 0f);
        armedPlace.localRotation = Quaternion.Euler(0f, state.Yaw, 0f);
        standing.Velocity = toLook * state.Velocity;
        standing.GroundNormal = toLook * state.Ground;
        standing.Airborne = state.Has(PlayerFlags.Airborne) && !vaulting;
        standing.Sliding = state.Has(PlayerFlags.Sliding);
        standing.Crouching = armed && !vaulting && state.Has(PlayerFlags.Crouching);
        standing.Sprinting = armed && state.Has(PlayerFlags.Sprinting);
        standing.Aim = state.Aim;
        standing.Pitch = armed ? state.Pitch : 0f;
        standing.Vault = vaulting ? state.Vault : -1f;
        standing.VaultHand = state.VaultHand;

        // Тулуб до шиї, а вище вже влучання в голову
        float neck = Mathf.Clamp(standing.Head.position.y - transform.position.y - FeetHeight, 0.7f * size, 1.8f);
        capsule.radius = capsuleRadius * size;
        capsule.height = neck;
        capsule.center = Vector3.up * (FeetHeight + neck / 2f);
    }

    private void ShowAbility(bool active)
    {
        if (abilityActive == active) return;
        abilityActive = active;
        character.ability.ShowActive(this, active);
        if (!active && Made != null) Destroy(Made);
    }

    public void UseAbility(Ray aim)
    {
        Ability ability = character.ability;
        ability.effects.Play(ability.sound, transform.position, 1f, 45f);
        ability.ShowUse(this, aim);
    }

    private void OnDestroy()
    {
        if (Made != null) Destroy(Made);
    }

    // Невидимість кота або їжак, замість якого котиться клубок
    public void SetHidden(bool value)
    {
        Hidden = value;
        SetRendering(!value);
    }

    private void SetRendering(bool visible)
    {
        foreach (Renderer part in GetComponentsInChildren<Renderer>(true)) part.forceRenderingOff = !visible;
    }

    public void Fire(int slot, Vector3[] ends)
    {
        if (Health.IsDead) return;
        WeaponData weapon = weapons[slot];
        AbilityEffects sounds = character.ability.effects;
        if (weapon.IsMelee)
        {
            standing.Jolt(0.35f);
            foreach (Vector3 end in ends) ShowImpact(transform.position + Vector3.up * 0.6f, end);
            return;
        }

        bool quiet = weapon.suppressed;
        foreach (AttachmentData item in mods[slot]) quiet |= item != null && item.suppressed;
        standing.Jolt(-0.05f);
        Vector3 muzzle = standing.Muzzle;
        sounds.Play(quiet ? weapon.suppressedSound : weapon.shotSound, muzzle, 0.8f, quiet ? 20f : 90f);
        AnimalNpc.ScareAround(muzzle, quiet ? Pl_weapons.SuppressedScareRadius : Pl_weapons.ShotScareRadius);
        if (!quiet) effects.ShowFlash(muzzle);
        foreach (Vector3 end in ends)
        {
            if (!quiet) effects.ShowTracer(muzzle, end);
            ShowImpact(muzzle, end);
        }
    }

    // Слід лишаємо лише на стінах і землі
    private void ShowImpact(Vector3 from, Vector3 end)
    {
        Vector3 direction = (end - from).normalized;
        if (Physics.Raycast(end - direction * 0.3f, direction, out RaycastHit hit, 0.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && hit.collider.GetComponentInParent<Health>() == null)
            effects.ShowImpact(hit.point, hit.normal);
    }

    public void Die(byte life, Vector3 velocity, Vector3 point, Vector3 direction)
    {
        if (endedLife == life) return;
        endedLife = life;
        ShowAbility(false);
        if (!animal.gameObject.activeSelf && !standing.gameObject.activeSelf) return;
        Ragdoll doll = standing.gameObject.activeSelf ? standing.MakeRagdoll() : animal.MakeRagdoll();
        Vector3 away = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
        doll.Launch(velocity, away * PushSpeed + Vector3.up * LiftSpeed, point);
        Destroy(doll.gameObject, BodyTime);
    }

    public void Stun(float seconds)
    {
        starsUntil = Time.time + seconds + 0.5f;
        player.SendStun(seconds);
    }

    public void Blind(float seconds) => player.SendBlind(seconds);
    public void Push(Vector3 velocity) => player.SendPush(velocity);
    public void Disarm(float seconds) => player.SendDisarm(seconds);
}