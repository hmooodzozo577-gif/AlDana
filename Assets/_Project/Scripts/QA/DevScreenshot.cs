using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AlDana
{
    /// <summary>F12 saves a screenshot in development builds (7.3).</summary>
    public class DevScreenshot : MonoBehaviour
    {
        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || !kb.f12Key.wasPressedThisFrame) return;
            string dir = Path.Combine(Application.persistentDataPath, "Screenshots");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "AlDana_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("Screenshot saved: " + path);
        }
    }
}
