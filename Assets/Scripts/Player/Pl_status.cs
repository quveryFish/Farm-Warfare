using UnityEngine;

// Що зараз діє на гравця: оглушення, молоко в очах, невидимість
[RequireComponent(typeof(Pl_move), typeof(Health))]
public class Pl_status : MonoBehaviour, IAffected
{
    private Pl_move move;
    private Health health;
    private Rigidbody rb;

    public float StunLeft { get; private set; }
    public float BlindLeft { get; private set; }
    public bool IsStunned => StunLeft > 0f;
    // Мішені не бачать невидимого
    public bool Invisible { get; set; }

    private void Awake()
    {
        move = GetComponent<Pl_move>();
        health = GetComponent<Health>();
        rb = GetComponent<Rigidbody>();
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
        if (!health.IsDead) rb.linearVelocity += velocity;
    }

    public void Clear()
    {
        StunLeft = BlindLeft = 0f;
        Invisible = false;
        move.Stunned = false;
    }
}
