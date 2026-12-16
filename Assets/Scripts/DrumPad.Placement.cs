using UnityEngine;

// Parte extra de DrumPad: permite reubicar el pad sin que la animación lo "teletransporte" de vuelta.
public partial class DrumPad
{
    /// <summary>
    /// Mueve el pad a una posición de mundo y la toma como nueva posición de reposo.
    /// </summary>
    public void MoveTo(Vector3 worldPosition)
    {
        if (hitRoutine != null)
        {
            StopCoroutine(hitRoutine);
            hitRoutine = null;
        }
        ResetVisuals();

        transform.position = worldPosition;
        restLocalPosition = transform.localPosition;
    }
}
