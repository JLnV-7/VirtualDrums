using UnityEngine;

/// <summary>
/// Una lectura de posición de una mano.
/// Position normalizada 0..1, con Y hacia abajo (0 = arriba de la imagen).
/// </summary>
public readonly struct HandSample
{
    public readonly int HandId;       // 0 = una mano, 1 = la otra
    public readonly Vector2 Position;
    public readonly double Timestamp; // segundos

    public HandSample(int handId, Vector2 position, double timestamp)
    {
        HandId = handId;
        Position = position;
        Timestamp = timestamp;
    }
}

/// <summary>
/// Un golpe detectado.
/// </summary>
public readonly struct HitEvent
{
    public readonly int HandId;
    public readonly Vector2 Position;
    public readonly float Intensity;  // 0..1
    public readonly double Timestamp;

    public HitEvent(int handId, Vector2 position, float intensity, double timestamp)
    {
        HandId = handId;
        Position = position;
        Intensity = intensity;
        Timestamp = timestamp;
    }
}
