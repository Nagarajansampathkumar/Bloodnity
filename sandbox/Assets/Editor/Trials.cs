using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Bloodnity;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Isolated, opt-in fixture. No test commands are registered on the bridge.
[InitializeOnLoad]
public static class Trials
{
    const string Input = "Library/m2-in", Output = "Library/m2-out", Key = "Bloodnity.trial";
    static Marker marker;
    static Camera camera;
    static SpriteRenderer image;
    static Sprite original;
    static string play, fault;
    static int before;
    static Record recording;
    [Serializable] public class Work { public int frame; public double ms; public bool active; }
    [Serializable] public class Record
    {
        public int pid, ticks, frame, rows, cap, vsync;
        public string marker, scene, session, play, error, unity, pipeline, options;
        public float seconds;
        public int children;
        public string sprite, child;
        public int spinWrites;
        public float spinSpeed;
        public List<float> yaw;
        public bool connected, armed;
        public List<float> frames = new List<float>(1024);
        public List<Work> work = new List<Work>(1024);
    }
    static bool Enabled => Environment.GetCommandLineArgs().Contains("-bloodnityM2");
    static Trials()
    {
        if (!Enabled) return;
        EditorApplication.playModeStateChanged += state => {
            if (!SessionState.GetBool(Key,false)) return;
            if (state==PlayModeStateChange.EnteredEditMode) EditorApplication.update += Restart;
            if (state==PlayModeStateChange.EnteredPlayMode) EditorApplication.update += Begin;
        };
    }
    public static void Start()
    {
        if (!Enabled) return;
        Demo.Open();
        EditorWindow.GetWindow<Panel>().Close();
        SessionState.SetBool(Key,true);
        EditorApplication.EnterPlaymode();
    }
    static double restartAt;
    static void Restart()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.timeSinceStartup<restartAt) return;
        EditorApplication.update -= Restart;
        EditorApplication.EnterPlaymode();
    }
    static void Begin()
    {
        if (!Bridge.Ready || Time.frameCount<15) return;
        EditorApplication.update -= Begin;
        SessionState.SetBool(Key,false);
        marker = UnityEngine.Object.FindAnyObjectByType<Marker>();
        camera = UnityEngine.Object.FindAnyObjectByType<Camera>();
        play = Guid.NewGuid().ToString("N");
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 60;
        Marker.Frame += Frame;
        Bridge.Sample += Sample;
        EditorApplication.update += Step;
        Respond(new Record());
    }
    static void Frame(float ms)
    {
        if (recording==null) return;
        // Marker.Frame fires just before Rotate. Pair each yaw with the following step duration.
        recording.frames.Add(recording.yaw==null ? ms : Time.deltaTime*1000f);
        recording.yaw?.Add(marker.transform.localEulerAngles.y);
    }
    static void Sample(int frame,double ms,bool active)
    {
        if (recording!=null)
        {
            var work = recording.work;
            if (work.Count==0 || work[work.Count-1].frame!=frame) work.Add(new Work {frame=frame});
            var item = work[work.Count-1];
            item.ms+=ms;
            item.active |= active;
        }
        if (fault==null || Bridge.Rows==before) return;
        var current = fault;
        fault=null;
        // After commit, before next-frame readback. Never inside measured trials.
        if (current=="stall") System.Threading.Thread.Sleep(2300);
        else if (current=="spin-override") marker.SetSpinSpeed(90);
        else camera.fieldOfView=66;
    }
    static void Respond(Record data)
    {
        data.pid=Bridge.Pid; data.play=play; data.ticks=marker.ticks; data.frame=Time.frameCount;
        data.marker=marker.GetEntityId().ToString(); data.scene=SceneManager.GetActiveScene().handle.ToString();
        data.session=Bridge.Session ?? ""; data.rows=Bridge.Rows; data.seconds=Time.time;
        data.connected=Bridge.Connected; data.armed=Bridge.Armed;
        data.spinSpeed=marker.SpinSpeed; data.spinWrites=MarkerAdapter.Writes;
        data.unity=Application.unityVersion; data.cap=Application.targetFrameRate; data.vsync=QualitySettings.vSyncCount;
        data.pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline?.name ?? "built-in";
        data.options=EditorSettings.enterPlayModeOptionsEnabled ? EditorSettings.enterPlayModeOptions.ToString() : "default";
        File.WriteAllText(Output+".tmp",JsonUtility.ToJson(data));
        File.Move(Output+".tmp",Output);
    }
    static void Detach()
    {
        Marker.Frame -= Frame;
        Bridge.Sample -= Sample;
        EditorApplication.update -= Step;
    }
    static void Step()
    {
        if (!File.Exists(Input)) return;
        var cmd=File.ReadAllText(Input);
        File.Delete(Input);
        var data=new Record();
        switch (cmd)
        {
            case "png":
                try
                {
                    image=new GameObject("PNG fixture").AddComponent<SpriteRenderer>();
                    original=Sprite.Create(Texture2D.whiteTexture,new Rect(0,0,2,2),Vector2.one*.5f,2);
                    image.sprite=original;
                    for (int i=1;i<=2;i++)
                    {
                        string file="Library/preview-"+i+".png";
                        File.WriteAllBytes(file,(i==1 ? Texture2D.blackTexture : Texture2D.whiteTexture).EncodeToPNG());
                        try { Bridge.LoadPng(image,file); }
                        finally { File.Delete(file); }
                    }
                }
                catch(Exception ex) { data.error=ex.ToString(); }
                break;
            case "png-check":
                data.sprite=image.sprite==original ? "original" : image.sprite.name;
                data.children=image.transform.childCount;
                if (data.children>0) data.child=image.transform.GetChild(0).GetComponent<SpriteRenderer>().sprite.name;
                break;
            case "png-external": image.sprite=null; break;
            case "connect": Bridge.Connect(); break;
            case "arm": Bridge.Arm(); break;
            case "disconnect": Bridge.Disconnect(); break;
            case "pause": EditorApplication.isPaused=true; break;
            case "resume": EditorApplication.isPaused=false; break;
            case "stall": case "override": case "spin-override": before=Bridge.Rows; fault=cmd; break;
            case "external": camera.fieldOfView=66; break;
            case "reset": camera.fieldOfView=60; break;
            case "delete": UnityEngine.Object.Destroy(camera.gameObject); break;
            case "reenter":
                Detach(); SessionState.SetBool(Key,true);
                restartAt=EditorApplication.timeSinceStartup+1;
                EditorApplication.ExitPlaymode(); return;
            case "snapshot": break;
            case "spin-begin": recording=new Record { yaw=new List<float>(256) }; break;
            case "spin-external": marker.SetSpinSpeed(90); break;
            case "spin-disable": marker.enabled=false; break;
            case "spin-enable": marker.enabled=true; break;
            case "begin": recording=new Record(); break;
            case "end": data=recording; recording=null; break;
            case "quit": Bridge.Disconnect(); Detach(); Respond(data); EditorApplication.Exit(0); return;
            default: data.error="Bad trial command"; break;
        }
        Respond(data);
    }
}
