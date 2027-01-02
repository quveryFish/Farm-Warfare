using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// Один учасник мережевої гри. У власника стежить за його гравцем у сцені й розсилає стан,
// а в решти показує цей стан через RemoteBody.
// Здоров'я кожен рахує сам: стрілець лише повідомляє, що влучив. Рахунок веде той, хто створив гру.
public class NetPlayer : NetworkBehaviour
{
    public const ulong Nobody = ulong.MaxValue;
    private const float SendInterval = 0.05f;

    [SerializeField] private GameCatalog catalog;
    [SerializeField] private RemoteBody bodyPrefab;

    private static readonly List<NetPlayer> Players = new List<NetPlayer>();

    private readonly NetworkVariable<Loadout> loadout = new NetworkVariable<Loadout>(
        writePerm: NetworkVariableWritePermission.Owner);
    private readonly NetworkVariable<int> kills = new NetworkVariable<int>();
    private readonly NetworkVariable<int> deaths = new NetworkVariable<int>();

    private NetworkList<SprayMark> sprays;
    private readonly GraffitiWall wall = new GraffitiWall();
    private readonly List<SprayMark> marks = new List<SprayMark>();
    private bool spraysChanged;
    private bool spraysShown;

    private readonly SnapshotBuffer<PlayerState> states = new SnapshotBuffer<PlayerState>();
    private RemoteBody body;

    // Лише у власника
    private Pl_life life;
    private Pl_move move;
    private Pl_disguise disguise;
    private Pl_weapons weapons;
    private Pl_ability ability;
    private Pl_status status;
    private Pl_vault vault;
    private Pl_emote emote;
    private Pl_graffiti graffiti;
    private Pl_cameraMove look;
    private Health health;
    private Rigidbody rb;
    private float sendTimer;
    private byte lifeNumber;
    private bool wasDead;
    private ulong lastAttacker = Nobody;

    public static IReadOnlyList<NetPlayer> All => Players;
    public static NetPlayer Mine { get; private set; }
    // Хто вбив і кого
    public static event Action<NetPlayer, NetPlayer> Killed;

    public string Name => loadout.Value.Name.ToString();
    public CharacterData Character => loadout.Value.Character(catalog);
    public int Kills => kills.Value;
    public int Deaths => deaths.Value;

    public static NetPlayer Find(ulong client)
    {
        foreach (NetPlayer player in Players)
            if (player.OwnerClientId == client) return player;
        return null;
    }

    private void Awake()
    {
        sprays = new NetworkList<SprayMark>(writePerm: NetworkVariableWritePermission.Owner);
    }

    public override void OnNetworkSpawn()
    {
        Players.Add(this);
        sprays.OnListChanged += OnSpraysChanged;
        spraysChanged = true;
        if (!IsOwner) return;
        Mine = this;
        loadout.Value = Loadout.FromChoice(catalog, lifeNumber);
    }

    private void OnSpraysChanged(NetworkListEvent<SprayMark> change) => spraysChanged = true;

    public override void OnNetworkDespawn()
    {
        Players.Remove(this);
        sprays.OnListChanged -= OnSpraysChanged;
        wall.Clear();
        if (Mine == this) Mine = null;
        if (body != null) Destroy(body.gameObject);
        Release();
    }

    private void Update()
    {
        if (!IsSpawned || !Online.InGame) return;
        if (!IsOwner)
        {
            ShowRemote();
            return;
        }

        if (life == null && !Bind()) return;
        if (wasDead && !life.IsDead)
        {
            lifeNumber++;
            lastAttacker = Nobody;
            loadout.Value = Loadout.FromChoice(catalog, lifeNumber);
        }
        wasDead = life.IsDead;

        sendTimer -= Time.unscaledDeltaTime;
        if (sendTimer > 0f) return;
        sendTimer = SendInterval;
        StateRpc(ReadState());
    }

    // ---- Власник ----

    private bool Bind()
    {
        life = FindFirstObjectByType<Pl_life>();
        if (life == null) return false;
        move = life.GetComponent<Pl_move>();
        disguise = life.GetComponent<Pl_disguise>();
        weapons = life.GetComponent<Pl_weapons>();
        ability = life.GetComponent<Pl_ability>();
        status = life.GetComponent<Pl_status>();
        vault = life.GetComponent<Pl_vault>();
        emote = life.GetComponent<Pl_emote>();
        graffiti = life.GetComponent<Pl_graffiti>();
        health = life.GetComponent<Health>();
        rb = life.GetComponent<Rigidbody>();
        look = life.Look;

        weapons.Fired += OnFired;
        ability.Used += OnAbilityUsed;
        graffiti.Sprayed += OnSprayed;
        health.Died += OnDied;

        // Інакше всі з'явилися б в одній точці
        life.MoveToFreePlace();
        if (!TryGetComponent(out NetHud _)) gameObject.AddComponent<NetHud>();
        return true;
    }

    private void Release()
    {
        if (life == null) return;
        weapons.Fired -= OnFired;
        ability.Used -= OnAbilityUsed;
        graffiti.Sprayed -= OnSprayed;
        health.Died -= OnDied;
        life = null;
    }

    private PlayerState ReadState()
    {
        Transform animal = disguise.Animal.transform;
        Vector3 facing = Vector3.ProjectOnPlane(animal.forward, Vector3.up);
        var state = new PlayerState
        {
            Time = Time.realtimeSinceStartup,
            Position = rb.position,
            Velocity = rb.linearVelocity,
            Yaw = look.BodyYaw,
            Pitch = look.Pitch,
            Heading = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg,
            Up = animal.up,
            Ground = move.GroundNormal,
            Rise = disguise.Rise,
            Aim = weapons.AimProgress,
            Vault = vault.Progress,
            VaultHand = vault.HandPoint,
            Health = health.Current,
            Life = lifeNumber,
            Slot = (byte)disguise.HeldSlot,
            Voice = (byte)disguise.Animal.Said,
            Emote = emote.Current
        };
        if (!move.IsGrounded) state.Flags |= PlayerFlags.Airborne;
        if (move.IsSliding) state.Flags |= PlayerFlags.Sliding;
        if (move.IsCrouching) state.Flags |= PlayerFlags.Crouching;
        if (move.IsSprinting) state.Flags |= PlayerFlags.Sprinting;
        if (vault.IsVaulting) state.Flags |= PlayerFlags.Vaulting;
        if (disguise.Animal.Eating) state.Flags |= PlayerFlags.Eating;
        if (disguise.Animal.Lying) state.Flags |= PlayerFlags.Lying;
        if (health.IsDead) state.Flags |= PlayerFlags.Dead;
        if (ability.IsActive) state.Flags |= PlayerFlags.AbilityActive;
        if (status.StunLeft > RemoteBody.StarsFrom) state.Flags |= PlayerFlags.Stunned;
        return state;
    }

    private void OnFired(Vector3[] ends) => FiredRpc((byte)weapons.CurrentSlot, ends);

    private void OnAbilityUsed(Ray aim) => AbilityRpc(aim.origin, aim.direction);

    private void OnSprayed(SprayMark mark)
    {
        sprays.Add(mark);
        if (sprays.Count > GraffitiWall.Limit) sprays.RemoveAt(0);
    }

    private void OnDied()
    {
        DiedRpc(lifeNumber, lastAttacker, rb.linearVelocity, health.HitPoint, health.HitDirection);
    }

    // ---- Чужий гравець на цьому комп'ютері ----

    private void ShowRemote()
    {
        ShowSprays();
        bool known = states.Sample(Time.unscaledDeltaTime, out PlayerState from, out PlayerState to, out float t);
        if (!known || !loadout.Value.IsReady) return;
        if (body == null)
        {
            body = Instantiate(bodyPrefab, to.Position, Quaternion.identity);
            body.Begin(this, catalog);
        }
        body.Show(PlayerState.Lerp(from, to, t), loadout.Value);
    }

    private void ShowSprays()
    {
        if (!spraysChanged) return;
        spraysChanged = false;
        marks.Clear();
        foreach (SprayMark mark in sprays) marks.Add(mark);
        // Те, що намальовано до нашого приходу, вже висохло
        wall.Show(marks, catalog, spraysShown);
        spraysShown = true;
    }

    public void SendHit(float damage, Vector3 point, Vector3 direction, byte victimLife)
    {
        HitRpc(victimLife, damage, point, direction, NetworkManager.LocalClientId);
    }

    public void SendStun(float seconds) => StunRpc(seconds);
    public void SendBlind(float seconds) => BlindRpc(seconds);
    public void SendPush(Vector3 velocity) => PushRpc(velocity);
    public void SendDisarm(float seconds) => DisarmRpc(seconds);

    // ---- Повідомлення ----

    [Rpc(SendTo.NotMe, Delivery = RpcDelivery.Unreliable, InvokePermission = RpcInvokePermission.Owner)]
    private void StateRpc(PlayerState state)
    {
        states.Add(state.Time, state);
    }

    [Rpc(SendTo.NotMe, Delivery = RpcDelivery.Unreliable, InvokePermission = RpcInvokePermission.Owner)]
    private void FiredRpc(byte slot, Vector3[] ends)
    {
        if (body != null) body.Fire(slot, ends);
    }

    [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Owner)]
    private void AbilityRpc(Vector3 origin, Vector3 direction)
    {
        if (body != null) body.UseAbility(new Ray(origin, direction));
    }

    [Rpc(SendTo.Owner)]
    private void HitRpc(byte victimLife, float damage, Vector3 point, Vector3 direction, ulong attacker)
    {
        // Постріл міг летіти ще в попереднє життя
        if (life == null || health.IsDead || victimLife != lifeNumber) return;
        lastAttacker = attacker;
        NetPlayer from = Find(attacker);
        health.TakeDamage(damage, point, direction, from != null && from.body != null ? from.body.Health : null);
    }

    [Rpc(SendTo.Owner)]
    private void StunRpc(float seconds)
    {
        if (life != null) status.Stun(seconds);
    }

    [Rpc(SendTo.Owner)]
    private void BlindRpc(float seconds)
    {
        if (life != null) status.Blind(seconds);
    }

    [Rpc(SendTo.Owner)]
    private void PushRpc(Vector3 velocity)
    {
        if (life != null) status.Push(velocity);
    }

    [Rpc(SendTo.Owner)]
    private void DisarmRpc(float seconds)
    {
        if (life != null) status.Disarm(seconds);
    }

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Owner)]
    private void DiedRpc(byte endedLife, ulong attacker, Vector3 velocity, Vector3 point, Vector3 direction)
    {
        NetPlayer killer = attacker == Nobody ? null : Find(attacker);
        if (IsServer)
        {
            deaths.Value++;
            if (killer != null && killer != this) killer.kills.Value++;
        }
        if (!IsOwner && body != null) body.Die(endedLife, velocity, point, direction);
        if (killer != null && killer == Mine && killer != this) Mine.ConfirmKill();
        Killed?.Invoke(killer, this);
    }

    // Червона позначка влучання: вбив чи ні, вирішує комп'ютер того, в кого влучили
    public void ConfirmKill()
    {
        if (life == null) return;
        weapons.ReportHit(0f, true);
        KillStreak.Add();
    }
}