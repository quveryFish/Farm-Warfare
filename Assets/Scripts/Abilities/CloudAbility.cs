using UnityEngine;

// Вівця кидає густу хмару вовни, крізь яку не видно, а скунс - смердючу, що забирає здоров'я
[CreateAssetMenu(menuName = "Farm Warfare/Abilities/Cloud")]
public class CloudAbility : Ability
{
    public float radius = 4.5f;
    public float cloudTime = 6f;
    [Tooltip("Шкода за секунду всім у хмарі, крім власника")]
    public float damage;
    [Tooltip("Мішені не бачать крізь неї")]
    public bool dense = true;
    public Color color = Color.white;
    public float speed = 15f;
    public float lift = 3f;
    public Material shell;
    public Material puff;
    public AudioClip burst;

    public override void Begin(Pl_ability user)
    {
        Ray aim = user.Aim();
        if (damage > 0f) user.MarkAttack();
        CloudSeed.Launch(this, user, user.Body, aim.origin, Velocity(aim));
    }

    public override void ShowUse(RemoteBody body, Ray aim) => CloudSeed.Launch(this, null, body.Body, aim.origin, Velocity(aim));

    private Vector3 Velocity(Ray aim) => aim.direction * speed + Vector3.up * lift;
}
