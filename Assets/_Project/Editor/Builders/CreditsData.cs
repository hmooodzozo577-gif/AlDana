using System.Collections.Generic;
using System.IO;
using System.Text;

namespace AlDana.EditorTools
{
    /// <summary>
    /// Credits content: the developer (Mohammed Ziyad), or the members listed in Docs/TEAM/team.json when that file exists;
    /// licences from Tools/data/credits.json. Missing data stays a visible TODO.
    /// </summary>
    public static class CreditsData
    {
        static string Root => BalanceImporter.ProjectRoot;

        public static List<Dictionary<string, object>> Members()
        {
            var list = new List<Dictionary<string, object>>();
            string path = Path.Combine(Root, "Docs", "TEAM", "team.json");
            if (!File.Exists(path)) return list;
            var j = MiniJson.ParseObject(File.ReadAllText(path));
            foreach (var m in j.Arr("members") ?? new List<object>())
                if (m is Dictionary<string, object> d && !string.IsNullOrEmpty(d.Str("name"))) list.Add(d);
            return list;
        }

        public static string TeamName()
        {
            string path = Path.Combine(Root, "Docs", "TEAM", "team.json");
            if (!File.Exists(path)) return null;
            var n = MiniJson.ParseObject(File.ReadAllText(path)).Str("teamName");
            return string.IsNullOrEmpty(n) ? null : n;
        }

        public static string TeamBlock()
        {
            var members = Members();
            if (members.Count == 0) return "Mohammed Ziyad";
            var sb = new StringBuilder();
            string tn = TeamName();
            if (tn != null) sb.Append(tn).Append('\n');
            foreach (var m in members)
            {
                sb.Append(m.Str("name"));
                string role = m.Str("role");
                if (!string.IsNullOrEmpty(role)) sb.Append(" — ").Append(role);
                sb.Append('\n');
            }
            return sb.ToString().TrimEnd();
        }

        /// <summary>The text of a credits entry, or {@string_id} when the entry names a string (shown in both languages).</summary>
        static string Part(Dictionary<string, object> d, string key)
        {
            string id = d.Str(key + "Id");
            return !string.IsNullOrEmpty(id) && Loc.Has(id) ? "{@" + id + "}" : d.Str(key);
        }

        public static string LicenceBlock()
        {
            string path = Path.Combine(Root, "Tools", "data", "credits.json");
            if (!File.Exists(path)) return "TODO (needs: asset licence list)";
            var sb = new StringBuilder();
            foreach (var o in MiniJson.ParseObject(File.ReadAllText(path)).Arr("licences") ?? new List<object>())
                if (o is Dictionary<string, object> d)
                    sb.Append(Part(d, "item")).Append(" — ").Append(Part(d, "licence")).Append('\n');
            return sb.ToString().TrimEnd();
        }
    }
}
