using UnityEngine;

namespace AlDana
{
    /// <summary>
    /// Follows the diver with damping and a small look-ahead, clamps to the camera bounds, frames the dhow in Boat mode
    /// and shakes only on a shark bite (7.3). Orthographic size 6 (B1).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFollow : MonoBehaviour
    {
        public Transform target;
        public Vector2 boundsMin = new Vector2(0f, -40f), boundsMax = new Vector2(64f, 6f);
        public float smoothTime = 0.25f, lookAhead = 1.5f;
        public Vector2 boatFocus;
        public bool framingBoat;

        Camera cam;
        Vector3 vel;
        Vector2 look;
        float shakeUntil, shakeAmp, shakeLen;

        void Awake()
        {
            cam = GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 6f;
        }

        public void Shake(float amplitude, float seconds)
        {
            shakeAmp = amplitude;
            shakeLen = seconds;
            shakeUntil = Time.unscaledTime + seconds;
        }

        public void SnapToTarget()
        {
            Vector3 p = Desired();
            transform.position = p;
            vel = Vector3.zero;
        }

        Vector3 Desired()
        {
            Vector2 focus;
            if (framingBoat) focus = boatFocus;
            else if (target != null)
            {
                var rb = target.GetComponent<Rigidbody2D>();
                Vector2 v = rb != null ? rb.linearVelocity : Vector2.zero;
                look = Vector2.Lerp(look, Vector2.ClampMagnitude(v * 0.35f, lookAhead), Time.unscaledDeltaTime * 3f);
                focus = (Vector2)target.position + look;
            }
            else focus = transform.position;
            return Clamp(focus);
        }

        Vector3 Clamp(Vector2 p)
        {
            float h = cam.orthographicSize, w = h * cam.aspect;
            float x = boundsMax.x - boundsMin.x <= 2f * w ? (boundsMin.x + boundsMax.x) * 0.5f : Mathf.Clamp(p.x, boundsMin.x + w, boundsMax.x - w);
            float y = boundsMax.y - boundsMin.y <= 2f * h ? (boundsMin.y + boundsMax.y) * 0.5f : Mathf.Clamp(p.y, boundsMin.y + h, boundsMax.y - h);
            return new Vector3(x, y, -10f);
        }

        void LateUpdate()
        {
            Vector3 p = Vector3.SmoothDamp(transform.position, Desired(), ref vel, framingBoat ? 0.5f : smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
            if (Time.unscaledTime < shakeUntil)
            {
                float k = (shakeUntil - Time.unscaledTime) / Mathf.Max(0.01f, shakeLen);
                p += (Vector3)(Random.insideUnitCircle * shakeAmp * k);
            }
            p.z = -10f;
            transform.position = p;
        }
    }
}
