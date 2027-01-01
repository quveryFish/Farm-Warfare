using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Здібність вибраного персонажа: клавіша, заряди, відновлення. Що саме вона робить, знає Ability.
// Працює і в тварини, і в озброєного гравця.
[RequireComponent(typeof(Pl_disguise), typeof(Pl_status), typeof(Pl_weapons))]
[RequireComponent(typeof(AudioSource))]
public class Pl_ability : MonoBehaviour
{
    private static readonly RaycastHit[] Hits = new RaycastHit[16];

    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private Pl_cameraMove look;

    private Pl_disguise disguise;
    private Pl_weapons weapons;
    private Pl_vault vault;
    private Collider capsule;
    private AudioSource voice;
    private InputAction useAction;
    private readonly HashSet<Health> touched = new HashSet<Health>();
    private readonly List<Collider> passed = new List<Collider>();
    private float recharge;

    public Ability Data { get; private set; }
    public Pl_move Move { get; private set; }
    public Pl_status Status { get; private set; }
    public Health Health { get; private set; }
    public Rigidbody Body { get; private set; }

    public int Charges { get; private set; }
    public float ActiveLeft { get; private set; }
    public bool IsActive => ActiveLeft > 0f;
    // Скільки секунд до наступного заряду
    public float RechargeLeft => Charges < Data.charges ? recharge : 0f;

    // Звідки й куди спрямована використана здібність. За цим її показують інші гравці
    public event System.Action<Ray> Used;

    private void Awake()
    {
        disguise = GetComponent<Pl_disguise>();
        weapons = GetComponent<Pl_weapons>();
        vault = GetComponent<Pl_vault>();
        capsule = GetComponent<Collider>();
        voice = GetComponent<AudioSource>();
        Move = GetComponent<Pl_move>();
        Status = GetComponent<Pl_status>();
        Health = GetComponent<Health>();
        Body = GetComponent<Rigidbody>();
        Data = weapons.Character.ability;
        useAction = inputActions.FindAction("Player/Ability", true);
        Refill();
    }

    private void OnEnable()
    {
        useAction.Enable();
    }

    private void OnDisable()
    {
        useAction.Disable();
        Cancel();
    }

    private void Update()
    {
        if (IsActive)
        {
            Data.Tick(this);
            ActiveLeft -= Time.deltaTime;
            if (!IsActive) Finish();
        }
        else if (Charges < Data.charges)
        {
            recharge -= Time.deltaTime;
            if (recharge <= 0f)
            {
                Charges++;
                recharge = Data.cooldown;
            }
        }

        bool ready = look.HasControl && !Health.IsDead && !Status.IsStunned
            && !vault.IsVaulting && (disguise.IsAnimal || disguise.IsArmed);
        if (ready && Charges > 0 && !IsActive && useAction.WasPressedThisFrame()) Use();
    }

    private void Use()
    {
        if (Charges == Data.charges) recharge = Data.cooldown;
        Charges--;
        ActiveLeft = Data.duration;
        voice.pitch = Random.Range(0.97f, 1.03f);
        if (Data.sound != null) voice.PlayOneShot(Data.sound);
        Used?.Invoke(Aim());
        Data.Begin(this);
    }

    public void Cancel()
    {
        if (!IsActive) return;
        ActiveLeft = 0f;
        Finish();
    }

    public void Refill()
    {
        Charges = Data.charges;
        recharge = Data.cooldown;
    }

    private void Finish()
    {
        ActiveLeft = 0f;
        Data.End(this);
        foreach (Collider part in passed)
            if (part != null) Physics.IgnoreCollision(capsule, part, false);
        passed.Clear();
        touched.Clear();
    }

    // true - цю ціль за одну здібність зачепили вперше. Далі вона не зупиняє гравця
    public bool Touch(Health target)
    {
        if (!touched.Add(target)) return false;
        foreach (Collider part in target.GetComponentsInChildren<Collider>())
        {
            Physics.IgnoreCollision(capsule, part, true);
            passed.Add(part);
        }
        return true;
    }

    // Після нападу якийсь час не можна знову сховатися, як і після пострілу
    public void MarkAttack()
    {
        weapons.MarkAttack();
    }

    public void ReportHit(float damage, bool killed)
    {
        weapons.ReportHit(damage, killed);
    }

    // Звідки й куди летить те, що кидає гравець. У тварини камера позаду,
    // тож цілимося в те, що посередині екрана
    public Ray Aim()
    {
        Transform eye = look.transform;
        Vector3 forward = eye.forward;
        Vector3 origin = disguise.IsArmed
            ? eye.position - eye.up * 0.18f
            : transform.position + Vector3.up * (Move.FeetHeight + disguise.MouthHeight);
        Vector3 ahead = eye.position + forward * Mathf.Max(Vector3.Dot(origin - eye.position, forward), 0f);

        float nearest = 60f;
        int count = Physics.RaycastNonAlloc(ahead, forward, Hits, nearest, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (Hits[i].rigidbody != Body) nearest = Mathf.Min(nearest, Hits[i].distance);

        Vector3 direction = ahead + forward * nearest - origin;
        // Впритул до стіни напрямок на точку нічого не означає
        if (nearest < 1.5f) direction = forward;
        return new Ray(origin, direction.normalized);
    }
}
