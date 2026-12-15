using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string,object>;

// Kettu 0.1.73 internal format. Never select by display name or launch a path from state.
sealed class PluginControl {
    internal const string Github = "https://github.com/kongshan-zhuyu/kettu-plugins/tree/main/plugins/kettu-pulse";
    internal readonly string Local, LocalId, GithubId;
    readonly string file;

    internal PluginControl(string stateFile, string folder) {
        file = stateFile;
        Local = Path.GetFullPath(folder).TrimEnd('\\');
        LocalId = Id("local:" + Local.ToLowerInvariant());
        GithubId = Id("github:kongshan-zhuyu/kettu-plugins/plugins/kettu-pulse");
    }

    internal static PluginControl Installed() {
        return new PluginControl(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                         "Kettu", "state", "kettu-plugins.json"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                         "Programs", "KettuPulse", "plugin"));
    }

    // Matches Kettu's SHA-256 sourceKey for these two supported sources.
    static string Id(string key) {
        using (var sha = SHA256.Create()) {
            var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(key));
            return "p" + BitConverter.ToString(bytes, 0, 6).Replace("-", "").ToLowerInvariant();
        }
    }

    internal sealed class Options {
        public string Id;
        public bool OnlyAlerts, Bottom, HideFullscreen, Sound;
        public bool HoverExpand=true, HideIdle=true, NotifyEnd=true, NotifyWaiting=true;
        public bool ShowModel=true, ShowDuration=true, ShowPlan=true, ShowSessions=true, ShowSource=true;
        public string Style="pill", Size="normal", Align="center", Monitor="primary";
        public int Opacity=100, CollapseSeconds=6;
        public double Scale { get { return Size=="small" ? .86 : Size=="large" ? 1.2 : 1; } }
    }

    static object Field(Map map, string key) {
        object value;
        return map != null && map.TryGetValue(key, out value) ? value : null;
    }

    static bool Flag(Map values, string key, bool fallback=false) {
        if (!values.ContainsKey(key)) return fallback;
        if (!(values[key] is bool)) throw new InvalidDataException();
        return (bool)values[key];
    }

    static string Choice(Map values, string key, params string[] choices) {
        if (!values.ContainsKey(key)) return choices[0];
        string value=values[key] as string;
        if (Array.IndexOf(choices,value)<0) throw new InvalidDataException();
        return value;
    }

    Options Parse(Map root) {
        if (!Object.Equals(Field(root, "version"), 1)) return null;
        var plugins = Field(root, "plugins") as Map;
        if (plugins == null || plugins.ContainsKey(LocalId) == plugins.ContainsKey(GithubId)) return null;
        bool local = plugins.ContainsKey(LocalId);
        string id = local ? LocalId : GithubId;
        var record = plugins[id] as Map;
        var source = Field(record, "source") as Map;
        var contents = Field(record, "contents") as Map;
        var values = Field(record, "values") as Map;
        if (!Object.Equals(Field(record, "enabled"), true) || values == null ||
            Field(record, "id") as string != id || Field(contents, "name") as string != "kettu-pulse")
            return null;
        if (local) {
            var path = Field(source, "path") as string;
            if (Field(source, "kind") as string != "local" || path == null ||
                !String.Equals(path.Replace('/', '\\').TrimEnd('\\'), Local, StringComparison.OrdinalIgnoreCase))
                return null;
        } else if (Field(source, "kind") as string != "github" || Field(source, "url") as string != Github)
            return null;
        return new Options {
            Id=id, OnlyAlerts=Flag(values,"onlyAlerts"), Bottom=Flag(values,"bottom"),
            Style=Choice(values,"style","pill","notch"), Size=Choice(values,"size","normal","small","large"),
            Opacity=int.Parse(Choice(values,"opacity","100","85","70")),
            Align=Choice(values,"align","center","left","right"),
            Monitor=Choice(values,"monitor","primary","cursor","foreground"),
            CollapseSeconds=int.Parse(Choice(values,"collapseSeconds","6","3","10")),
            HoverExpand=Flag(values,"hoverExpand",true), HideIdle=Flag(values,"hideIdle",true),
            HideFullscreen=Flag(values,"hideFullscreen"), Sound=Flag(values,"sound"),
            NotifyEnd=Flag(values,"notifyEnd",true), NotifyWaiting=Flag(values,"notifyWaiting",true),
            ShowModel=Flag(values,"showModel",true), ShowDuration=Flag(values,"showDuration",true),
            ShowPlan=Flag(values,"showPlan",true), ShowSessions=Flag(values,"showSessions",true),
            ShowSource=Flag(values,"showSource",true)
        };
    }

    // No caching across polls. A removed, locked or unreadable record must pause Pulse.
    internal Options Read() {
        try {
            const int limit = 4194304;
            using (var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete)) {
                if (input.Length > limit) return null;
                using (var reader = new StreamReader(input, new UTF8Encoding(false, true))) {
                    var json = new JavaScriptSerializer { MaxJsonLength = limit, RecursionLimit = 64 };
                    return Parse(json.DeserializeObject(reader.ReadToEnd()) as Map);
                }
            }
        } catch (Exception ex) {
            if (ex is OutOfMemoryException) throw;
            // Do not log state, which may contain private settings of other plugins.
            return null;
        }
    }
}
