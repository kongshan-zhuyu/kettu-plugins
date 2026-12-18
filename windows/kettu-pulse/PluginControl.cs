using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string,object>;

// Kettu 0.1.73/74 internal format. Never select by display name or launch a path from state.
sealed class PluginControl {
    internal const string Github = "https://github.com/kongshan-zhuyu/kettu-plugins/tree/main/plugins/kettu-pulse";
    internal readonly string Local, LocalId, GithubId;
    readonly string file, bindingFile;
    internal static readonly string Version = typeof(PluginControl).Assembly.GetName().Version.ToString(3);

    // Copy only from the author's release. Never infer trust from the install itself.
    sealed class Binding {
        internal readonly string Listing, Origin, Key;
        internal Binding(string line) {
            var match = Regex.Match(line, @"\Akettu:([a-z2-7]{10}) (@[a-z0-9](?:[a-z0-9-]{0,30}[a-z0-9])?/kettu-pulse)\z");
            if (!match.Success) throw new InvalidDataException();
            Listing = match.Groups[1].Value;
            Origin = match.Groups[2].Value;
            Key = Id("kettu:" + Listing);
        }
    }

    internal PluginControl(string stateFile, string folder, string bindingPath) {
        bindingFile = bindingPath;
        file = stateFile;
        Local = Path.GetFullPath(folder).TrimEnd('\\');
        LocalId = Id("local:" + Local.ToLowerInvariant());
        GithubId = Id("github:kongshan-zhuyu/kettu-plugins/plugins/kettu-pulse");
    }

    internal static PluginControl Installed() {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return new PluginControl(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                         "Kettu", "state", "kettu-plugins.json"),
            Path.Combine(local, "Programs", "KettuPulse", "plugin"),
            Path.Combine(local, "KettuPulse", "market-binding.json"));
    }

    // Matches Kettu's SHA-256 sourceKey for the supported sources.
    static string Id(string key) {
        using (var sha = SHA256.Create()) {
            var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(key));
            return "p" + BitConverter.ToString(bytes, 0, 6).Replace("-", "").ToLowerInvariant();
        }
    }

    internal sealed class Options {
        public string Id;
        public bool NativeAppearance, CapsuleMotion=true;
        public string CapsuleMode="classic";
        public int BandBrightness=100, FlowSpeed=100;
        public bool LocalEndpoint, BareLocalEndpoint, Preview;
        public string EndpointFingerprint, ClientFingerprint;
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

    static readonly Regex AutoEndpointPattern = new Regex(@"\Ahttp://127\.0\.0\.1:49371/p/([0-9a-f]{32})/?\z", RegexOptions.CultureInvariant);
    static readonly Regex ClientFpPattern = new Regex(@"(?:^|\s)id:([0-9a-f]{32})(?:\s|$)", RegexOptions.CultureInvariant);
    static string ParseEndpointFingerprint(object raw) {
        var s = raw as string;
        if (s == null) return null;
        var m = AutoEndpointPattern.Match(s.Trim());
        return m.Success ? m.Groups[1].Value : null;
    }
    static bool IsBareLocalEndpoint(object raw) {
        var s = raw as string;
        if (s == null) return false;
        s = s.Trim();
        return s == PulseBridge.Origin || s == PulseBridge.Origin + "/";
    }
    static string ParseClientFingerprint(object raw) {
        var s = raw as string;
        if (s == null) return null;
        var m = ClientFpPattern.Match(s);
        return m.Success ? m.Groups[1].Value : null;
    }

    static string Choice(Map values, string key, params string[] choices) {
        if (!values.ContainsKey(key)) return choices[0];
        string value=values[key] as string;
        if (Array.IndexOf(choices,value)<0) throw new InvalidDataException();
        return value;
    }

    // Count before looking at enabled. An unbound lookalike can block a conflicting
    // installation, but can never authorize a snapshot read.
    string UniqueSource(Map plugins, Binding binding) {
        string selected = null;
        foreach (var pair in plugins) {
            var record = pair.Value as Map;
            var source = Field(record, "source") as Map;
            var contents = Field(record, "contents") as Map;
            string origin = Field(record, "origin") as string;
            bool sameName = Field(contents, "name") as string == "kettu-pulse";
            bool community = Field(source, "kind") as string == "kettu" &&
                ((origin != null && origin.EndsWith("/kettu-pulse", StringComparison.Ordinal)) ||
                 (binding != null && Field(source, "id") as string == binding.Listing));
            if (!sameName && !community && pair.Key != LocalId && pair.Key != GithubId &&
                (binding == null || pair.Key != binding.Key)) continue;
            if (selected != null) return null;
            selected = pair.Key;
        }
        return selected;
    }

    internal string Problem {get;private set;}
    Options Parse(Map root, Binding binding) {
        if (!Object.Equals(Field(root, "version"), 1)) return null;
        var plugins = Field(root, "plugins") as Map;
        if (plugins == null) return null;
        Problem="请检查是否只安装了一份 Kettu Pulse，并核对插件来源。社区版需在托盘绑定来源。";
        if(!plugins.Values.OfType<Map>().Any(p=>Field(Field(p,"contents") as Map,"name") as string=="kettu-pulse")){
            Problem="尚未安装 Kettu Pulse 插件。请在 Kettu 市场安装并启用，社区版还需在托盘绑定来源。";
            return null;
        }
        string id = UniqueSource(plugins, binding);
        if (id == null) return null;
        var record = plugins[id] as Map;
        var source = Field(record, "source") as Map;
        var contents = Field(record, "contents") as Map;
        var values = Field(record, "values") as Map;
        if(Object.Equals(Field(record,"enabled"),false)){
            Problem="插件已停用。请在 Kettu 市场的已安装列表中启用 Kettu Pulse。";
            return null;
        }
        if(Field(source,"kind") as string=="kettu" && (Field(record,"revision") as string!=Version ||
            Field(contents,"version") as string!=Version))
            Problem="社区插件与 Windows 程序版本不匹配。请使用配套的 "+Version+" 版本。";
        if (!Object.Equals(Field(record, "enabled"), true) || values == null ||
            Field(record, "id") as string != id || Field(contents, "name") as string != "kettu-pulse")
            return null;
        if (id == LocalId) {
            var path = Field(source, "path") as string;
            if (Field(source, "kind") as string != "local" || path == null ||
                !String.Equals(path.Replace('/', '\\').TrimEnd('\\'), Local, StringComparison.OrdinalIgnoreCase))
                return null;
        } else if (id == GithubId) {
            if (Field(source, "kind") as string != "github" || Field(source, "url") as string != Github)
                return null;
        } else if (binding == null || id != binding.Key ||
                   Field(source, "kind") as string != "kettu" ||
                   Field(source, "id") as string != binding.Listing ||
                   Field(record, "origin") as string != binding.Origin ||
                   !Object.Equals(Field(record, "development"), false) ||
                   Field(record, "revision") as string != Version ||
                   Field(contents, "version") as string != Version) return null;
        Problem="请在 Kettu Pulse 插件设置中检查选项并重新保存。";
        string endpointFp = ParseEndpointFingerprint(Field(values, "endpoint"));
        bool bareLocal = IsBareLocalEndpoint(Field(values, "endpoint"));
        // The manifest declares capabilities even when Kettu omits untouched defaults
        // from values. Ignore stale values left behind after a downgrade.
        var settings=Field(contents,"settings") as object[];
        bool native=settings!=null && settings.Any(item=>Field(item as Map,"key") as string=="capsuleMode");
        return new Options {
            NativeAppearance=native,
            CapsuleMode=native?Choice(values,"capsuleMode","classic","flow","minimal"):"classic",
            CapsuleMotion=!native || Flag(values,"capsuleMotion",true),
            BandBrightness=native?Int32.Parse(Choice(values,"bandBrightness","100","40","70","125","150")):100,
            FlowSpeed=native?Int32.Parse(Choice(values,"flowSpeed","100","50","75","150","200")):100,
            Id=id, Preview=Flag(values,"preview"),
            BareLocalEndpoint=bareLocal,
            EndpointFingerprint=endpointFp,
            ClientFingerprint=ParseClientFingerprint(Field(record, "status")),
            LocalEndpoint=bareLocal || endpointFp!=null,
            OnlyAlerts=Flag(values,"onlyAlerts"), Bottom=Flag(values,"bottom"),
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

    static string ReadText(string path, int limit) {
        using (var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete)) {
            if (input.Length > limit) throw new InvalidDataException();
            using (var reader = new StreamReader(input, new UTF8Encoding(false, true), false))
                return reader.ReadToEnd();
        }
    }

    Binding LoadBinding() {
        string text;
        try { text = ReadText(bindingFile, 512); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
        // Only accept the exact JSON string written here. No extra fields or loose JSON.
        var json = new JavaScriptSerializer();
        var line = json.DeserializeObject(text) as string;
        if (line == null || text != json.Serialize(line)) throw new InvalidDataException();
        return new Binding(line);
    }

    Options ReadState(Binding binding) {
        const int limit = 4194304;
        var json = new JavaScriptSerializer { MaxJsonLength = limit, RecursionLimit = 64 };
        return Parse(json.DeserializeObject(ReadText(file, limit)) as Map, binding);
    }

    internal bool Bind(string line, Func<string,bool> confirm) {
        try {
            var binding = new Binding(line);
            var active = ReadState(binding);
            if (active == null || active.Id != binding.Key || !confirm(line)) return false;
            // The installation could have changed while the confirmation was open.
            active = ReadState(binding);
            if (active == null || active.Id != binding.Key) return false;
            Directory.CreateDirectory(Path.GetDirectoryName(bindingFile));
            string temp = bindingFile + "." + Guid.NewGuid().ToString("N");
            try {
                File.WriteAllText(temp, new JavaScriptSerializer().Serialize(line), new UTF8Encoding(false));
                if (File.Exists(bindingFile)) File.Replace(temp, bindingFile, null);
                else File.Move(temp, bindingFile);
            } finally { File.Delete(temp); }
            return true;
        } catch (Exception ex) {
            if (ex is OutOfMemoryException) throw;
            return false;
        }
    }

    internal bool Unbind() {
        try { File.Delete(bindingFile); return true; }
        catch (DirectoryNotFoundException) { return true; }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    // No caching across polls. Never log state or other plugins' private settings.
    internal Options Read() {
        Problem="无法读取插件状态或来源绑定。请检查 Kettu 是否已启动、插件是否已安装。";
        try {
            var result=ReadState(LoadBinding());
            if(result!=null)Problem=null;
            return result;
        }
        catch (Exception ex) {
            if (ex is OutOfMemoryException) throw;
            return null;
        }
    }
}
