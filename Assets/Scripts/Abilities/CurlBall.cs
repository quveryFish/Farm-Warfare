using UnityEngine;

// Колючий клубок на місці гравця: котиться так, як той рухається
public class CurlBall : MonoBehaviour
{
    private const float Radius = 0.42f;
    private const float FeetHeight = -1f;

    private Transform target;
    private float grown;

    public static GameObject Show(GameObject model, Transform target)
    {
        GameObject shape = Instantiate(model);
        CurlBall ball = shape.AddComponent<CurlBall>();
        ball.target = target;
        ball.transform.position = ball.Place;
        ball.transform.localScale = Vector3.zero;
        return shape;
    }

    private Vector3 Place => target.position + Vector3.up * (FeetHeight + Radius);

    private void LateUpdate()
    {
        if (target == null) return;
        grown = Mathf.MoveTowards(grown, 1f, Time.deltaTime * 6f);
        transform.localScale = Vector3.one * Mathf.SmoothStep(0.3f, 1f, grown);
        Vector3 step = Place - transform.position;
        transform.position = Place;
        step.y = 0f;
        // Вісь лежить на землі впоперек руху
        transform.rotation = Quaternion.AngleAxis(step.magnitude / Radius * Mathf.Rad2Deg, Vector3.Cross(Vector3.up, step)) * transform.rotation;
    }
}
