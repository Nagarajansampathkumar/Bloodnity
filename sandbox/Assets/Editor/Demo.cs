using System;
using System.IO;
using System.Linq;
using Bloodnity;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class Demo
{
    const string Signal = "Library/demo-action";
    const string Scene = "Assets/Sandbox.unity";
    static Marker marker;
    static EditorWindow game;
    static int ticks;
    static string generation;
    static bool Test => Environment.GetCommandLineArgs().Contains("-bloodnityTest");
    static Demo()
    {
        if (Test) EditorApplication.playModeStateChanged += state => {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool("Bloodnity.test",false))
            {
                SessionState.SetBool("Bloodnity.test",false);
                EditorApplication.update += Begin;
            }
        };
    }
    [MenuItem("Bloodnity Demo/Open Sandbox")]
    public static void Open()
    {
        if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (File.Exists(Scene)) EditorSceneManager.OpenScene(Scene);
        else
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var cam = new GameObject("[Bloodnity] Fixture").AddComponent<Camera>();
            cam.transform.position = new Vector3(0,0,-8);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.05f,.12f,.21f);
            cam.fieldOfView = 60;
            var sun = new GameObject("[Bloodnity] Fixture").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1;
            sun.transform.rotation = Quaternion.Euler(35,30,0);
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "Marker";
            cube.AddComponent<Marker>();
            EditorSceneManager.SaveScene(scene,Scene);
        }
        Panel.Open();
    }
    public static void Start()
    {
        if (!Test) return;
        File.Delete(Signal);
        Open();
        SessionState.SetBool("Bloodnity.test",true);
        EditorApplication.EnterPlaymode();
    }
    static void Begin()
    {
        if (!Bridge.Ready || Time.frameCount < 5) return;
        EditorApplication.update -= Begin;
        marker = UnityEngine.Object.FindAnyObjectByType<Marker>();
        game = EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));
        Bridge.Connect();
        Bridge.Arm();
        generation = Bridge.Session;
        EditorApplication.update += Step;
        Log("armed");
    }
    static void Log(string stage) => Debug.Log($"DEMO {stage} generation={generation} scene={SceneManager.GetActiveScene().handle} marker={marker.GetEntityId()} ticks={marker.ticks} frame={Time.frameCount} time={Time.time} rows={Bridge.Rows} docked={Resources.FindObjectsOfTypeAll<Panel>().Any(x=>x.docked)} maximized={game.maximized} focus={EditorWindow.focusedWindow == game}");
    static void Step()
    {
        if (!EditorApplication.isPlaying || !Bridge.Connected) { EditorApplication.update -= Step; return; }
        if (!File.Exists(Signal)) return;
        string action = File.ReadAllText(Signal);
        if (action.Length==0) return;
        if (!marker || generation != Bridge.Session || marker.ticks <= ticks) return;
        switch (action)
        {
            case "hide":
                EditorWindow.GetWindow<Panel>().Close();
                game.Focus(); game.maximized=true; break;
            case "reopen":
                if (!game.maximized || EditorWindow.focusedWindow!=game || EditorWindow.HasOpenInstances<Panel>() || Bridge.Rows!=2) throw new Exception("Hidden view continuity failed");
                Log("hidden-light");
                game.maximized=false; Panel.Open(); break;
            case "undo-light":
                if (!EditorWindow.HasOpenInstances<Panel>() || Bridge.Rows!=2) throw new Exception("History failed");
                Bridge.UndoRow(1); break;
            case "disarm":
                EditorWindow.GetWindow<Panel>().Close();
                EditorApplication.ExecuteMenuItem("Window/Bloodnity/Disarm"); break;
            case "finish":
                Bridge.Disconnect(); EditorApplication.update -= Step; break;
            default: return;
        }
        ticks = marker.ticks;
        Log(action);
        File.Delete(Signal);
    }
}
