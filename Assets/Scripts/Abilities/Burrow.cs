using UnityEngine;

// Пара нір. Переносить лише того, хто їх викопав, а в решти показує, як він зник і виринув
public class Burrow : MonoBehaviour
{
    private const float EnterRadius = 0.6f;
    private const float LeaveRadius = 1.1f;

    private readonly Vector3[] ends = new Vector3[2];
    private BurrowAbility data;
    private Transform rabbit;
    private Pl_move move;
    private Vector3 lastPlace;
    // Щойно викопав або переніс: спершу треба відійти від нори
    private bool waiting = true;

    public static GameObject Dig(BurrowAbility data, RaycastHit near, RaycastHit far, Transform rabbit, Pl_move move)
    {
        var holder = new GameObject("Burrow");
        Burrow burrow = holder.AddComponent<Burrow>();
        burrow.data = data;
        burrow.rabbit = rabbit;
        burrow.move = move;
        burrow.lastPlace = rabbit.position;
        burrow.Place(0, near);
        burrow.Place(1, far);
        return holder;
    }

    private void Place(int index, RaycastHit ground)
    {
        ends[index] = ground.point;
        Quaternion turn = Quaternion.FromToRotation(Vector3.up, ground.normal) * Quaternion.Euler(0f, index * 140f, 0f);
        Instantiate(data.hole, ground.point, turn, transform);
        Dust(ground.point);
    }

    private void Update()
    {
        if (rabbit == null) return;
        if (move != null) Carry();
        // Стрибок через пів карти - це перенесення
        if ((rabbit.position - lastPlace).sqrMagnitude > 6f)
        {
            Dust(ends[0]);
            Dust(ends[1]);
            data.effects.Play(data.hop, rabbit.position, 1f, 25f);
        }
        lastPlace = rabbit.position;
    }

    private void Carry()
    {
        Vector3 feet = rabbit.position + Vector3.up * move.FeetHeight;
        int near = Distance(feet, 0) < Distance(feet, 1) ? 0 : 1;
        float distance = Distance(feet, near);
        if (waiting)
        {
            waiting = distance < LeaveRadius;
            return;
        }
        if (distance > EnterRadius) return;
        waiting = true;
        move.Teleport(ends[1 - near] + Vector3.up * 0.05f);
    }

    private float Distance(Vector3 feet, int end)
    {
        Vector3 offset = feet - ends[end];
        return Mathf.Abs(offset.y) > 1.2f ? float.MaxValue : new Vector2(offset.x, offset.z).magnitude;
    }

    private void Dust(Vector3 point)
    {
        data.effects.Burst(point, Vector3.up, new Color(0.45f, 0.31f, 0.19f), 35, 5f, 0.22f, 0.7f, 1.1f, 45f);
    }
}
