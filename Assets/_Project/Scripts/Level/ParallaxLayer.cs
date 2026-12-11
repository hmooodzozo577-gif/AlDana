using UnityEngine;

namespace AlDana
{
    /// <summary>
    /// One P3 background layer (sea.meta.json "parallax"). Horizontally the layer moves at 'factor' of the world
    /// (0 = fixed to the screen, 1 = fixed to the world, above 1 = foreground). The sprite is tiled three times its
    /// width and wrapped, so a seamless layer always covers the view. With lockToScreenY the layer stays centred on
    /// the camera vertically (the P3 mockup draws the reef layers over the whole screen); otherwise it keeps its
    /// world height (sky and coast above the waterline). fadeToY fades the layer out between y = 0 and that depth.
    /// </summary>
    public class ParallaxLayer : MonoBehaviour
    {
        public float factor;
        public bool lockToScreenY;
        [Tooltip("Width of one tile of the seamless sprite, in units")] public float tileWidth = 24f;
        public float worldY;
        [Tooltip("0 = no fade; else the layer fades from full at y = 0 to nothing at this y (negative)")] public float fadeToY;
        [Tooltip("Slow sideways sway in units (light rays)")] public float sway;
        public float baseAlpha = 1f;

        SpriteRenderer sr;
        Transform cam;

        void OnEnable()
        {
            sr = GetComponent<SpriteRenderer>();
        }

        void LateUpdate()
        {
            if (cam == null)
            {
                var c = Camera.main;
                if (c == null) return;
                cam = c.transform;
            }
            Vector3 cp = cam.position;
            float shift = cp.x * (1f - factor);              // how far the layer origin travels with the camera
            float x = shift + Mathf.Round((cp.x - shift) / tileWidth) * tileWidth; // the copy nearest the camera
            if (sway != 0f && Application.isPlaying) x += Mathf.Sin(Time.time * 0.25f) * sway;
            float y = lockToScreenY ? cp.y : worldY;
            transform.position = new Vector3(x, y, transform.position.z);
            if (sr != null && fadeToY < 0f)
            {
                float k = Mathf.Clamp01(cp.y / fadeToY);
                var col = sr.color;
                col.a = baseAlpha * (1f - k);
                sr.color = col;
                sr.enabled = col.a > 0.003f;
            }
        }
    }
}
