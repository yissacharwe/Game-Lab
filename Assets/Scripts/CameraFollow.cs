using UnityEngine;

/// <summary>
/// Keeps the camera centred on the player. Put this on the Main Camera.
/// If Target is empty it finds the object with the PlayerController (Orpheus) automatically.
/// </summary>
public class CameraFollow : MonoBehaviour
{
    [Tooltip("What to follow. Leave empty to follow the player automatically.")]
    [SerializeField] private Transform target;
    [Tooltip("0 = locked exactly on the player. Higher = the camera lags behind and catches up smoothly (try 0.1–0.2).")]
    [SerializeField] private float smoothTime = 0f;
    [Tooltip("Shift the view, e.g. (0, 0.5) to show a bit more above the player.")]
    [SerializeField] private Vector2 offset = Vector2.zero;

    private Vector3 velocity;

    private void Start()
    {
        if (target == null)
        {
            var player = FindFirstObjectByType<PlayerController>();
            if (player != null) target = player.transform;
            else Debug.LogWarning("CameraFollow: no target set and no PlayerController found.", this);
        }
        SnapToTarget();
    }

    // LateUpdate runs after the player has moved this frame, so the camera never lags a frame behind.
    private void LateUpdate()
    {
        if (target == null) return;

        Vector3 desired = new Vector3(target.position.x + offset.x, target.position.y + offset.y, transform.position.z);
        transform.position = smoothTime <= 0f
            ? desired
            : Vector3.SmoothDamp(transform.position, desired, ref velocity, smoothTime);
    }

    /// <summary>Jump straight to the target (e.g. after a respawn or level load).</summary>
    public void SnapToTarget()
    {
        if (target == null) return;
        transform.position = new Vector3(target.position.x + offset.x, target.position.y + offset.y, transform.position.z);
        velocity = Vector3.zero;
    }
}
