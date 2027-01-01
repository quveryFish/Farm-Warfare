using System;
using UnityEngine;

// Здоров'я будь-чого, що можна вбити: гравця, тварин, мішеней
public class Health : MonoBehaviour
{
    [SerializeField] private float maxHealth = 100f;

    public float Max => maxHealth;
    public float Current { get; private set; }
    public bool IsDead => Current <= 0f;
    // Яку частину шкоди поглинає щит, від 0 до 1
    public float Absorb { get; set; }
    // Яка частина шкоди повертається тому, хто її завдав
    public float Reflect { get; set; }

    // Куди й з якого боку влучили востаннє
    public Vector3 HitPoint { get; private set; }
    public Vector3 HitDirection { get; private set; }

    // Чужим здоров'ям керує інший комп'ютер: влучання лише пересилаємо туди
    public Action<float, Vector3, Vector3> Forward { get; set; }

    public event Action<float> Damaged;
    public event Action Died;
    public event Action<float> Reflected;

    private void Awake()
    {
        Current = maxHealth;
    }

    // Більші тварини витриваліші, тож число дає CharacterData
    public void SetMax(float value)
    {
        maxHealth = value;
        Current = value;
    }

    // Повертає true, якщо саме цей удар вбив
    public bool TakeDamage(float amount, Vector3 point, Vector3 direction, Health attacker = null)
    {
        if (Forward != null)
        {
            if (!IsDead) Forward(amount, point, direction);
            return false;
        }

        float returned = amount * Reflect;
        amount *= 1f - Absorb;
        if (IsDead || amount <= 0f) return false;

        HitPoint = point;
        HitDirection = direction;
        Current = Mathf.Max(Current - amount, 0f);
        Damaged?.Invoke(amount);
        // Дрібне не повертаємо, інакше двоє їжаків перекидалися б ним без кінця
        if (returned >= 1f && attacker != null)
        {
            attacker.TakeDamage(returned, attacker.transform.position, -direction);
            Reflected?.Invoke(returned);
        }
        if (!IsDead) return false;

        Died?.Invoke();
        return true;
    }

    // Показує здоров'я, яке порахував інший комп'ютер
    public void Show(float value)
    {
        float lost = Current - value;
        Current = value;
        if (lost > 0.1f && !IsDead) Damaged?.Invoke(lost);
    }

    public void Restore()
    {
        Current = maxHealth;
    }
}
