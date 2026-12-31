using UnityEngine;

// Той, на кого діють чужі здібності: гравець, тварина на карті, мішень, що стріляє
public interface IAffected
{
    void Stun(float seconds);
    // Молоко в очах
    void Blind(float seconds);
    void Push(Vector3 velocity);
}
