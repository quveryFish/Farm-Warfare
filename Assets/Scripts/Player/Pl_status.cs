using UnityEngine;

// Що зараз діє на гравця: оглушення, молоко в очах, невидимість
[RequireComponent(typeof(Pl_move), typeof(Health), typeof(Pl_weapons))]
public class Pl_status : MonoBehaviour, IAffected
{
    private Pl_move move;
    private Health health;
    private Pl_weapons weapons;

    public float StunLeft { get; private set; }
    public float BlindLeft { get; private set; }
    public float DisarmLeft => weapons.DisarmLeft;
    public bool IsStunned => StunLeft > 0f;
    // Мішені не бачать невидимого
    public bool Invisible { get; set; }

    private void Awake()
    {
        move = GetComponent<Pl_move>();
        health = GetComponent<Health>();
        weapons = GetComponent<Pl_weapons>();
    }

    private void Update()
    {
        StunLeft = Mathf.Max(StunLeft - Time.deltaTime, 0f);
        BlindLeft = Mathf.Max(BlindLeft - Time.deltaTime, 0f);
        move.Stunned = IsStunned;
    }

    public void Stun(float seconds)
    {
        if (health.IsDead) return;
        StunLeft = Mathf.Max(StunLeft, seconds);
        move.Stunned = true;
    }

    public void Blind(float seconds)
    {
        if (!health.IsDead) BlindLeft = Mathf.Max(BlindLeft, seconds);
    }

    public void Push(Vector3 velocity)
    {
        if (!health.IsDead) move.Push(velocity);
    }

    public void Disarm(float seconds)
    {
        if (!health.IsDead) weapons.Disarm(seconds);
    }

    public void Clear()
    {
        StunLeft = BlindLeft = 0f;
        Invisible = false;
        weapons.Disarm(0f);
        move.Stunned = false;
    }
}
