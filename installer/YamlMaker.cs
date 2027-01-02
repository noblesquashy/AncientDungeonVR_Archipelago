using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;

namespace ADVRSetup
{
    /// <summary>The apworld's options (options.json, embedded) and the YAML they make.</summary>
    public sealed class OptionSet
    {
        public sealed class Option
        {
            public string Key, Name, Kind, Description;
            public int Default, Min, Max;
            public List<KeyValuePair<string, int>> Choices = new List<KeyValuePair<string, int>>(); // name, value
            public bool IsToggle => Kind == "toggle";
            public bool IsChoice => Kind == "choice";

            /// <summary>What the YAML says for a value: true/false, the choice's name, or the number.</summary>
            public string YamlValue(int v)
            {
                if (IsToggle) return v != 0 ? "true" : "false";
                if (IsChoice) { foreach (var c in Choices) if (c.Value == v) return c.Key; }
                return v.ToString();
            }
        }

        public sealed class Group
        {
            public string Title;
            public List<Option> Options = new List<Option>();
        }

        public string GameName, WorldVersion, MinimumApVersion;
        public List<Group> Groups = new List<Group>();
        public Dictionary<string, Dictionary<string, int>> Presets = new Dictionary<string, Dictionary<string, int>>();

        public IEnumerable<Option> All => Groups.SelectMany(g => g.Options);

        public static OptionSet Load()
        {
            string json;
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("options.json"))
            using (var r = new StreamReader(s, Encoding.UTF8))
                json = r.ReadToEnd();
            var d = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(json);
            var set = new OptionSet
            {
                GameName = (string)d["game"],
                WorldVersion = (string)d["world_version"],
                MinimumApVersion = (string)d["minimum_ap_version"],
            };
            foreach (Dictionary<string, object> g in (object[])d["groups"])
            {
                var group = new Group { Title = (string)g["title"] };
                foreach (Dictionary<string, object> o in (object[])g["options"])
                    group.Options.Add(new Option
                    {
                        Key = (string)o["key"],
                        Name = (string)o["display_name"],
                        Kind = (string)o["kind"],
                        Description = (string)o["description"],
                        Default = Convert.ToInt32(o["default"]),
                        Min = o.ContainsKey("min") ? Convert.ToInt32(o["min"]) : 0,
                        Max = o.ContainsKey("max") ? Convert.ToInt32(o["max"]) : 1,
                        Choices = o.ContainsKey("choices")
                            ? ((object[])o["choices"]).Cast<Dictionary<string, object>>()
                                .Select(c => new KeyValuePair<string, int>((string)c["name"], Convert.ToInt32(c["value"]))).ToList()
                            : new List<KeyValuePair<string, int>>(),
                    });
                set.Groups.Add(group);
            }
            foreach (var kv in (Dictionary<string, object>)d["presets"])
                set.Presets[kv.Key] = ((Dictionary<string, object>)kv.Value).ToDictionary(p => p.Key, p => Convert.ToInt32(p.Value));
            return set;
        }

        /// <summary>Why a slot name can't be used, or null. Archipelago allows up to 16 characters.</summary>
        public static string NameProblem(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "Type the name you'll play as (your slot name).";
            if (name.Trim() != name) return "The name can't start or end with a space.";
            if (name.Length > 16) return "The name can be at most 16 characters.";
            if (name.IndexOfAny(new[] { '{', '}', '\n', '\r', '\t' }) >= 0) return "The name can't contain { } or line breaks.";
            return null;
        }

        public string ToYaml(string name, IDictionary<string, int> values, string appVersion)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"# {GameName}: Archipelago player settings.");
            sb.AppendLine($"# Made with ADVR Archipelago Setup {appVersion}. Send this file to the person generating the seed.");
            sb.AppendLine($"name: {Quote(name)}");
            sb.AppendLine($"description: {Quote("Made with ADVR Archipelago Setup " + appVersion)}");
            sb.AppendLine($"game: {GameName}");
            sb.AppendLine("requires:");
            sb.AppendLine($"  version: {MinimumApVersion}");
            sb.AppendLine("  game:");
            sb.AppendLine($"    {GameName}: {WorldVersion}");
            sb.AppendLine($"{GameName}:");
            sb.AppendLine("  progression_balancing: 50");
            sb.AppendLine("  accessibility: full");
            foreach (var g in Groups)
            {
                sb.AppendLine($"  # {g.Title}");
                foreach (var o in g.Options)
                {
                    int v = values.TryGetValue(o.Key, out var x) ? x : o.Default;
                    sb.AppendLine($"  {o.Key}: {o.YamlValue(v)}   # {o.Name}");
                }
            }
            return sb.ToString();
        }

        static string Quote(string s) => "'" + s.Replace("'", "''") + "'";
    }
}
