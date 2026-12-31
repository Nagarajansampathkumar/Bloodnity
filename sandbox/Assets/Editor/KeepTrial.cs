using System;
using System.IO;
using System.Linq;
using Bloodnity;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Only runs on a disposable test copy launched by tests/m3.py.
[InitializeOnLoad]
public static class KeepTrial
{
    const string Input="Library/keep-in", Output="Library/keep-out", Scene="Assets/Sandbox.unity";
    const string State="Bloodnity.keepTrial";
    static bool Enabled => Environment.GetCommandLineArgs().Contains("-bloodnityM3") &&
        Directory.GetParent(Application.dataPath).Name.StartsWith("sandbox-m3-",StringComparison.Ordinal);
    [Serializable] class Snapshot { public int pid; public float camera,light; public string error; }
    static KeepTrial()
    {
        if (!Enabled) return;
        EditorApplication.update += Step;
    }
    static Camera Lens => UnityEngine.Object.FindAnyObjectByType<Camera>();
    static Light Lamp => UnityEngine.Object.FindAnyObjectByType<Light>();
    public static void Start()
    {
        if (!Enabled) return;
        EditorSceneManager.OpenScene(Scene);
        SessionState.SetString(State,"ready");
    }
    static void Answer(string error=null)
    {
        var snapshot=new Snapshot {pid=Bridge.Pid,camera=Lens?Lens.fieldOfView:-1,light=Lamp?Lamp.intensity:-1,error=error};
        File.WriteAllText(Output+".tmp",JsonUtility.ToJson(snapshot));
        File.Move(Output+".tmp",Output);
    }
    static void Step()
    {
        if (File.Exists(Input) && File.ReadAllText(Input)=="quit")
        {
            File.Delete(Input); Bridge.Disconnect(); Answer(); EditorApplication.Exit(0); return;
        }
        string state=SessionState.GetString(State,"");
        if (state=="") return;
        if (state=="play" && (!Bridge.Ready || Time.frameCount<10)) return;
        if (state=="stop" && (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isPlaying)) return;
        if (state!="waiting")
        {
            if (state=="play") { Bridge.Connect(); Bridge.Arm(); }
            SessionState.SetString(State,"waiting"); Answer(); return;
        }
        if (!File.Exists(Input)) return;
        string cmd=File.ReadAllText(Input);
        if (cmd.Length==0) return;
        File.Delete(Input);
        switch (cmd)
        {
            case "play": SessionState.SetString(State,cmd); EditorApplication.EnterPlaymode(); return;
            case "stop": SessionState.SetString(State,cmd); EditorApplication.ExitPlaymode(); return;
            case "runtime": Lens.fieldOfView=63; break;
            case "review": Panel.Open(); Bridge.Connect(); break;
            case "keep":
                Panel.Open();
                Answer(Panel.KeepRow(1)); return;
            case "clone":
                Bridge.Disconnect();
                var clone=UnityEngine.Object.Instantiate(Lens);
                clone.name="[Bloodnity] Runtime clone";
                Bridge.Connect(); Bridge.Arm(); break;
            case "external":
                AssetDatabase.DisallowAutoRefresh();
                File.AppendAllText(Scene,"\n# external edit\n"); break;
            case "restore":
                File.WriteAllText(Scene,File.ReadAllText(Scene).Replace("\n# external edit\n",""));
                AssetDatabase.AllowAutoRefresh(); break;
            case "conflict": Lens.fieldOfView=65; EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene()); break;
            case "dirty": Lamp.intensity=2; EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene()); break;
            case "reload": Bridge.Disconnect(); EditorSceneManager.OpenScene(Scene); Bridge.Connect(); break;
            case "undo": Undo.PerformUndo(); break;
            default: Answer("unknown action"); return;
        }
        Answer();
    }
}
