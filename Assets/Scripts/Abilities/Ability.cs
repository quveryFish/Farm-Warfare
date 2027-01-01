using UnityEngine;

// Здібність персонажа. Сам ассет нічого не пам'ятає: таймери й заряди має Pl_ability,
// тож та сама здібність може бути одразу в кількох гравців.
public abstract class Ability : ScriptableObject
{
    public string title = "Ability";
    [TextArea] public string description;
    public Texture2D icon;
    public AudioClip sound;
    public AbilityEffects effects;
    [Tooltip("Скільки секунд діє. 0 - спрацьовує одразу")]
    public float duration;
    [Tooltip("Скільки секунд відновлюється один заряд. Починається, коли дія закінчилась")]
    public float cooldown = 12f;
    public int charges = 1;
    [Tooltip("Колір країв екрана, поки діє. Прозорий - без них")]
    public Color screenTint = Color.clear;
    [Tooltip("Що написати, коли CanUse не дозволила")]
    public string denied = "";

    // Чи є сенс використовувати зараз. Якщо ні, заряд не витрачається
    public virtual bool CanUse(Pl_ability user) => true;

    public abstract void Begin(Pl_ability user);
    public virtual void Tick(Pl_ability user) { }
    // Викликається завжди, навіть якщо гравця вбито посеред дії
    public virtual void End(Pl_ability user) { }

    // Те саме очима інших гравців: лише вигляд і звук, без шкоди
    public virtual void ShowUse(RemoteBody body, Ray aim) { }
    // Поки діє. Викликається і для того, хто приєднався посеред дії
    public virtual void ShowActive(RemoteBody body, bool active) { }
}
