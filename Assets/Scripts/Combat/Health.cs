using System;
using UnityEngine;

// Здоров'я будь-чого, що можна вбити: мішені, а згодом і гравців-тварин
public class Health : MonoBehaviour
{
    [SerializeField] private float maxHealth = 100f;

    public float Max => maxHealth;
    public float Current { get; private set; }
    public bool IsDead => Current <= 0f;

    public event Action<float> Damaged;
    public event Action Died;

    private void Awake()
    {
        Current = maxHealth;
    }

    // Повертає true, якщо саме цей удар вбив
    public bool TakeDamage(float amount)
    {
        if (IsDead || amount <= 0f) return false;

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
