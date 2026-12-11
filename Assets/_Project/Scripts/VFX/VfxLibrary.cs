using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlDana
{
    [Serializable]
    public class VfxEntry
    {
        public string id;
        public GameObject prefab;
        public bool loop;
    }

    /// <summary>Particle prefabs built by the VFXBuilder from the B8 recipes.</summary>
    public class VfxLibrary : ScriptableObject
    {
        public VfxEntry[] entries = new VfxEntry[0];

        Dictionary<string, VfxEntry> map;

        public VfxEntry Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (map == null)
            {
                map = new Dictionary<string, VfxEntry>();
                foreach (var e in entries)
                    if (e != null && !string.IsNullOrEmpty(e.id)) map[e.id] = e;
            }
            return map.TryGetValue(id, out var v) ? v : null;
        }
    }
}
