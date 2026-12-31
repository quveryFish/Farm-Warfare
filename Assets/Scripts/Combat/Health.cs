using System;
using UnityEngine;

// Здоров'я будь-чого, що можна вбити: гравця, тварин, мішеней
public class Health : MonoBehaviour
{
    [SerializeField] private float maxHealth = 100f;

    public float Max => maxHealth;
    public float Current { get; private set; }
    public bool IsDead => Current <= 0f;

    // Куди й з якого боку влучили востаннє
    public Vector3 HitPoint { get; private set; }
    public Vector3 HitDirection { get; private set; }

    public event Action<float> Damaged;
    public event Action Died;

    private void Awake()
    {
        Current = maxHealth;
    }

    // Повертає true, якщо саме цей удар вбив
    public bool TakeDamage(float amount, Vector3 point, Vector3 direction)
    {
        if (IsDead || amount <= 0f) return false;

        HitPoint = point;
        HitDirection = direction;
        Current = Mathf.Max(Current - amount, 0f);
        Damaged?.Invoke(amount);
        if (!IsDead) return false;

        Died?.Invoke();
        return true;
    }

    public void Restore()
    {
        Current = maxHealth;
    }
}
