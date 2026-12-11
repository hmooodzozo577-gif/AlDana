using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AlDana
{
    /// <summary>Settings: master, music and SFX volume, fullscreen, resolution, tips and language. Saved with PlayerPrefs (B7).</summary>
    public class SettingsController : MonoBehaviour
    {
        public ShellScene shell;
        public Slider master, music, sfx;
        public Toggle fullscreen, tips;
        public TMP_Dropdown resolution;
        public Button language;
        public Button back;

        readonly List<Vector2Int> sizes = new List<Vector2Int>();

        void Awake()
        {
            master.SetValueWithoutNotify(SaveService.MasterVolume);
            music.SetValueWithoutNotify(SaveService.MusicVolume);
            sfx.SetValueWithoutNotify(SaveService.SfxVolume);
            fullscreen.SetIsOnWithoutNotify(SaveService.Fullscreen);
            tips.SetIsOnWithoutNotify(SaveService.ShowTips);

            master.onValueChanged.AddListener(v => { SaveService.MasterVolume = v; AudioManager.Instance?.ApplyVolumes(); });
            music.onValueChanged.AddListener(v => SaveService.MusicVolume = v);
            sfx.onValueChanged.AddListener(v => { SaveService.SfxVolume = v; ShellScene.UiSound("sfx_ui_move"); });
            tips.onValueChanged.AddListener(v => { SaveService.ShowTips = v; ShellScene.UiSound("sfx_ui_confirm"); });
            fullscreen.onValueChanged.AddListener(v => { SaveService.Fullscreen = v; ShellScene.UiSound("sfx_ui_confirm"); ApplyDisplay(); });

            BuildResolutions();
            resolution.onValueChanged.AddListener(i =>
            {
                if (i < 0 || i >= sizes.Count) return;
                SaveService.ResolutionWidth = sizes[i].x;
                SaveService.ResolutionHeight = sizes[i].y;
                ShellScene.UiSound("sfx_ui_confirm");
                ApplyDisplay();
            });
            back.onClick.AddListener(() => { SaveService.Flush(); shell.Back(); });
        }

        void OnEnable()
        {
            Loc.Changed += ApplyDirection;
            ApplyDirection();
        }

        void OnDisable() => Loc.Changed -= ApplyDirection;

        /// <summary>P7: in Arabic the sliders start at the right and fill to the left.</summary>
        void ApplyDirection()
        {
            var dir = Loc.UseArabic ? Slider.Direction.RightToLeft : Slider.Direction.LeftToRight;
            foreach (var s in new[] { master, music, sfx }) if (s != null) s.direction = dir;
        }

        void BuildResolutions()
        {
            sizes.Clear();
            var seen = new HashSet<Vector2Int>();
            foreach (var r in Screen.resolutions)
            {
                var v = new Vector2Int(r.width, r.height);
                if (v.x < 1024 || !seen.Add(v)) continue;
                sizes.Add(v);
            }
            if (sizes.Count == 0) sizes.Add(new Vector2Int(1920, 1080));
            sizes.Sort((a, b) => (b.x * b.y).CompareTo(a.x * a.y));
            resolution.ClearOptions();
            var labels = new List<string>();
            foreach (var s in sizes) labels.Add($"{s.x} × {s.y}");
            resolution.AddOptions(labels);
            int cur = SaveService.ResolutionWidth > 0 ? sizes.IndexOf(new Vector2Int(SaveService.ResolutionWidth, SaveService.ResolutionHeight)) : sizes.IndexOf(new Vector2Int(Screen.width, Screen.height));
            resolution.SetValueWithoutNotify(Mathf.Max(0, cur));
        }

        static void ApplyDisplay()
        {
            SaveService.Flush();
            if (QACommandLine.Active || Application.isEditor) return;
            int w = SaveService.ResolutionWidth > 0 ? SaveService.ResolutionWidth : Screen.currentResolution.width;
            int h = SaveService.ResolutionHeight > 0 ? SaveService.ResolutionHeight : Screen.currentResolution.height;
            Screen.SetResolution(w, h, SaveService.Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }

        void Update()
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            if (resolution.IsExpanded) return;
            if ((kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame))
            {
                SaveService.Flush();
                shell.Back();
            }
        }
    }
}
