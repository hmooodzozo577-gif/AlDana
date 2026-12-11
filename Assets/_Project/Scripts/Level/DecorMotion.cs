using UnityEngine;

namespace AlDana
{
    /// <summary>Gentle motion for non-solid decor: seaweed sways, fish schools swim back and forth.</summary>
    public class DecorMotion : MonoBehaviour
    {
        public enum Kind { Sway, Swim }
        public Kind kind = Kind.Sway;
        public float amplitude = 6f, speed = 0.6f;

        Vector3 home;
        float phase;

        void Awake()
        {
            home = transform.localPosition;
            phase = (home.x * 0.37f + home.y * 0.11f) % 6.28f;
        }

        void Update()
        {
            float t = Time.time * speed + phase;
            if (kind == Kind.Sway)
                transform.localRotation = Quaternion.Euler(0f, 0f, amplitude * Mathf.Sin(t));
            else
            {
                float x = Mathf.PingPong(t, 2f * amplitude) - amplitude;
                bool right = Mathf.Repeat(t, 4f * amplitude) < 2f * amplitude;
                transform.localPosition = home + new Vector3(x, 0.15f * Mathf.Sin(t * 2f), 0f);
                transform.localScale = new Vector3(right ? 1f : -1f, 1f, 1f);
            }
        }
    }
}
