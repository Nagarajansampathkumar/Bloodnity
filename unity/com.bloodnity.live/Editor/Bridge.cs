using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Newtonsoft.Json.Linq;
using static Bloodnity.Transport;

namespace Bloodnity
{
    [InitializeOnLoad]
    public static partial class Bridge
    {
        public static readonly string Project = Directory.GetParent(Application.dataPath).FullName;
        public static readonly int Pid = System.Diagnostics.Process.GetCurrentProcess().Id;
#if UNITY_EDITOR_OSX || UNITY_EDITOR_LINUX
        static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), ".bloodnity");
        static readonly string Manifest = Path.Combine(Folder, Pid + ".json");
        [DllImport("libc")] static extern int chmod(string path, uint mode);
#endif
        static Transport server;
        public static bool Connected => Session != null;
        public static bool LocalOnly => Connected && server == null;
        public static bool Armed { get; private set; }
        public static string Session { get; private set; }
        public static string Notice { get; private set; }
        public static bool Ready => EditorApplication.isPlaying && EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isPaused && !EditorApplication.isCompiling;
        internal static readonly List<Edit> History = new List<Edit>();
        static readonly Dictionary<string,Field> fields = new Dictionary<string,Field>();
        static readonly Dictionary<string,(JObject payload,JObject reply)> results = new Dictionary<string,(JObject,JObject)>();
        static Pending pending;
        static string Id() => Guid.NewGuid().ToString("N");

        static Bridge()
        {
            EditorApplication.update += Update;
            EditorApplication.playModeStateChanged += state => {
                Disconnect();
                if (state==PlayModeStateChange.ExitingEditMode) Persistence.Capture();
            };
            EditorApplication.pauseStateChanged += _ => Disarm();
            SceneManager.sceneUnloaded += _ => Disconnect();
            AssemblyReloadEvents.beforeAssemblyReload += Disconnect;
            EditorApplication.quitting += Disconnect;
        }
        public static bool Editing => !EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating;
        public static void StartLocal()
        {
            if (!Ready || Connected) return;
            Session = Id();
            try { Register(); Notice=null; }
            catch { Disconnect(); throw; }
        }

        // Preserve the existing CLI entry point on Unix. Panel users opt in explicitly.
        public static void Connect()
        {
#if UNITY_EDITOR_OSX || UNITY_EDITOR_LINUX
            ConnectController();
#else
            StartLocal();
#endif
        }

#if UNITY_EDITOR_OSX || UNITY_EDITOR_LINUX
        internal static void ConnectController()
        {
            if ((!Ready && !(Editing && Persistence.Count>0)) || Connected) return;
            Session = Id();
            string token = Id() + Id();
            string temp = Manifest + "." + Id();
            try
            {
                Directory.CreateDirectory(Folder);
                if ((File.GetAttributes(Folder) & FileAttributes.ReparsePoint) != 0 || chmod(Folder,448) != 0) throw new IOException("Private session directory required");
                server = new Transport(Session,token);
                if (Ready) Register();
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(stream))
                {
                    if (chmod(temp,384) != 0) throw new IOException("Cannot protect credentials");
                    writer.Write(new JObject { ["version"]=1,["project"]=Project,["port"]=server.Port,["pid"]=Pid,["session"]=Session,["token"]=token }.ToString());
                }
                File.Delete(Manifest);
                File.Move(temp,Manifest);
                Notice = null;
            }
            catch { Disconnect(); File.Delete(temp); throw; }
        }
#endif
        public static void Disconnect()
        {
            if (!Connected) return;
            Disarm();
            Persistence.ClearReview();
#if UNITY_EDITOR_OSX || UNITY_EDITOR_LINUX
            bool external=server!=null;
#endif
            server?.Dispose();
            server = null;
            var remaining=History.Where(e=>!e.Done && e.Field.Unit!="png-slot").Select(e=>e.Field.Property).Distinct();
            Notice=remaining.Any() ? "Disconnected. Still live: "+string.Join(", ",remaining) : "Disconnected";
            images?.Clear();
            images=null;
            fields.Clear(); History.Clear(); results.Clear(); pending = null;
            Session = null;
#if UNITY_EDITOR_OSX || UNITY_EDITOR_LINUX
            if (external) File.Delete(Manifest);
#endif
        }
        public static void Arm()
        {
            if (!Ready || !Connected || Armed) return;
            server?.Invalidate();
            Armed = true;
        }
        [MenuItem("Window/Bloodnity/Disarm")]
        public static void Disarm()
        {
            Armed = false;
            server?.Invalidate();
        }
        internal sealed class Field
        {
            internal string Key = Id();
            internal Component Object;
            internal string Property, Unit;
            internal Persistence.Patch Source;
            internal float Min, Max;
            internal Func<bool> Eligible;
            internal Func<float> Read;
            internal Action<float> Write;
            internal bool Valid
            {
                get
                {
                    if (!Object || Object.gameObject.scene!=SceneManager.GetActiveScene()) return false;
                    if (Eligible==null) return !(Object is Camera c) || (!c.orthographic && !c.usePhysicalProperties);
                    try
                    {
                        if (!Eligible()) return false;
                        float current=Read();
                        return current>=Min && current<=Max;
                    }
                    catch (Exception) { return false; }
                }
            }
            internal float Value
            {
                get => Read!=null ? Read() : Object is Camera c ? c.fieldOfView : ((Light)Object).intensity;
                set
                {
                    if (Write!=null) Write(value);
                    else if (Object is Camera c) c.fieldOfView=value;
                    else ((Light)Object).intensity=value;
                }
            }
            internal JObject Describe()
            {
                string path = "";
                for (var t = Object.transform; t; t = t.parent) path = "/" + t.name + "[" + t.GetSiblingIndex() + "]" + path;
                return new JObject { ["target"]=Key,["scene"]=Object.gameObject.scene.name,["path"]=path,["type"]=Object.GetType().Name,["property"]=Property,["unit"]=Unit,["min"]=Min,["max"]=Max,["observed"]=Value,["selected"]=Selection.activeGameObject==Object.gameObject,["canKeep"]=Source!=null };
            }
        }
        static void Register()
        {
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            foreach (var item in root.GetComponentsInChildren<Component>(true))
            {
                if (item is MonoBehaviour && item)
                {
                    foreach (var binding in LiveAdapters.Bind(item)) fields.Add(binding.Key,binding);
                    continue;
                }
                if (!(item is Camera || item is Light) || !item.name.StartsWith("[Bloodnity] ",StringComparison.Ordinal)) continue;
                RegisterLensOrLight(item);
            }
        }
        static Field RegisterLensOrLight(Component item)
        {
            var f = item is Camera ? new Field { Property="camera.fieldOfView",Unit="degrees",Min=20,Max=110 } : new Field { Property="light.intensity",Unit="intensity",Min=0,Max=5 };
            f.Object = item;
            if (!f.Valid) return null;
            f.Source = Persistence.Source(item);
            fields.Add(f.Key,f);
            return f;
        }
        internal sealed class Edit
        {
            internal string Key = Id(), Message, RequestId;
            internal Field Field;
            internal float Before, After;
            internal bool Done;
        }
        sealed class Pending
        {
            internal Edit Edit;
            internal bool Undo;
            internal int Frame;
            internal float Immediate;
            internal Request Request;
        }
        public static int Rows => History.Count;
        public static void UndoRow(int index)
        {
            var e = History[index];
            if (!Armed || !Ready || pending != null || e.Done) return;
            Dispatch(new Request { Deadline=Now+2000, Body=new JObject { ["id"]=Id(),["op"]="undo",["undo"]=e.Key } });
        }
        // Optional observer for the sandbox. Time only service work, not the observer.
        public static event Action<int,double,bool> Sample;
        static void Update()
        {
            if (!Connected) return;
            var observer = Sample;
            if (observer == null) { Pump(); return; }
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            bool active = pending != null || (server!=null && !server.Queue.IsEmpty);
            Pump();
            long elapsed = System.Diagnostics.Stopwatch.GetTimestamp()-start;
            observer(Time.frameCount, elapsed*1000.0/System.Diagnostics.Stopwatch.Frequency,active);
        }
        static void Pump()
        {
            if (EditorApplication.isCompiling) { Disconnect(); return; }
            if (pending != null && Time.frameCount > pending.Frame)
            {
                var p = pending;
                pending = null;
                var e = p.Edit;
                float? observed = e.Field.Valid ? e.Field.Value : (float?)null;
                var wanted = p.Undo ? e.Before : e.After;
                bool ok = observed == wanted && p.Immediate == wanted;
                e.Message = ok ? (p.Undo ? "undone" : "applied") : "overridden";
                e.Done = p.Undo && ok;
                var reply = Reply(e.Message);
                reply["writeFrame"] = p.Frame;
                reply["immediate"] = p.Immediate;
                reply["observed"] = observed;
                reply["before"] = p.Undo ? e.After : e.Before;
                reply["undo"] = e.Key;
                reply["persisted"] = false;
                Complete(p.Request,reply);
            }
            for (int i=0; server!=null && i<4 && server.Queue.TryDequeue(out var q); i++)
            {
                try { Dispatch(q); }
                catch (Exception) { q.Answer.TrySetResult(Reply("invalid_request")); }
            }
        }
        static void Complete(Request q, JObject response)
        {
            response["frame"] = Time.frameCount;
            var body = q.Body;
            results[(string)body["id"]] = (body,response);
            q.Answer.TrySetResult(response);
        }
        static void Dispatch(Request q)
        {
            if (q.Expired) { q.Answer.TrySetResult(Reply("expired")); return; }
            var b = q.Body;
            b.Remove("deadline");
            string id = (string)b["id"], op = (string)b["op"];
            if (results.TryGetValue(id,out var old))
            {
                q.Answer.TrySetResult(JToken.DeepEquals(b,old.payload) ? old.reply : Reply("id_conflict")); return;
            }
            if (pending != null && (string)pending.Request.Body["id"] == id)
            {
                q.Answer.TrySetResult(Reply(JToken.DeepEquals(b,pending.Request.Body) ? "pending" : "id_conflict")); return;
            }
            if (op == "result")
            {
                string key = (string)b["requestId"] ?? "";
                q.Answer.TrySetResult(results.TryGetValue(key,out var hit) ? hit.reply : Reply(pending != null && (string)pending.Request.Body["id"]==key ? "pending" : "unknown")); return;
            }
            if (results.Count>=4096) { q.Answer.TrySetResult(Reply("session_full")); return; }
            var reply = Execute(q,op);
            if (reply != null) Complete(q,reply);
        }
        static JObject Execute(Request q,string op)
        {
            var b = q.Body;
            var reply = Reply("ok");
            if (op == "status") { reply["armed"]=Armed; reply["ready"]=Ready; reply["rows"]=Rows; return reply; }
            if (op == "targets") { reply["targets"]=new JArray(fields.Values.Where(x=>x.Valid).Select(x=>x.Describe())); return reply; }
            // Code is never accepted by the transport. The M5 provider experiment is isolated.
            if (op=="capabilities") return new JObject {
                ["status"]="ok", ["hotReload"]=false, ["provider"]="none"
            };
            if (op=="patch") return new JObject {
                ["status"]="requires_reload", ["applied"]=false, ["nextAction"]="review_in_edit_mode"
            };
            if (op=="diff") return Persistence.Diff();
            if (op=="discard") return Persistence.Discard((string)b["patchId"]);
            if (op=="apply") return Persistence.Apply((string)b["patchId"],(string)b["review"]);
            if (op=="stage") return Persistence.Stage(History.Find(e=>e.Key==(string)b["undo"]));
            if (!Ready) return Reply("not_ready");
            bool undo = op == "undo";
            if (!undo && op != "inspect" && op != "set" && op != "preview") return Reply("unsupported_operation");
            if ((undo || op=="set") && !Armed) return Reply("disarmed");
            Edit edit;
            if (undo)
            {
                edit = History.Find(x=>x.Key==(string)b["undo"]);
                if (edit == null || edit.Done) return Reply("invalid_undo");
                if (!edit.Field.Valid) return Reply(edit.Message="stale_target");
                if (edit.Field.Value!=edit.After) return Reply(edit.Message="conflict");
            }
            else
            {
                if (!fields.TryGetValue((string)b["target"] ?? "",out var f) || !f.Valid) return Reply("stale_target");
                if (op=="inspect") { reply.Merge(f.Describe()); return reply; }
                if ((string)b["property"]!=f.Property || (string)b["unit"]!=f.Unit || (string)b["mode"]!="live") return Reply("invalid_property_unit_or_mode");
                if (!Number(b["value"]) || !Number(b["expected"])) return Reply("invalid_number");
                double value = (double)b["value"];
                if (f.Unit=="png-slot" && value!=Math.Truncate(value)) return Reply("invalid_number");
                if (value<f.Min || value>f.Max) return Reply("out_of_range");
                if ((float)b["expected"]!=f.Value) return Reply("conflict");
                if (op=="preview") return new JObject { ["status"]="preview",["before"]=f.Value,["value"]=value,["unit"]=f.Unit };
                edit = new Edit { Field=f,Before=f.Value,After=(float)value,RequestId=(string)b["id"] };
            }
            if (pending!=null) return Reply("busy");
            if (q.Expired) return Reply("expired");
            edit.Field.Value = undo ? edit.Before : edit.After;
            edit.Message = "verifying";
            if (!undo) History.Add(edit);
            pending = new Pending { Edit=edit,Undo=undo,Request=q,Frame=Time.frameCount,Immediate=edit.Field.Value };
            return null;
        }
        static bool Number(JToken t) => (t?.Type == JTokenType.Integer || t?.Type == JTokenType.Float) && double.IsFinite((double)t);
    }
}
