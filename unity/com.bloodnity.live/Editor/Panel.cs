using UnityEditor;
using UnityEngine;

namespace Bloodnity
{
    public sealed class Panel : EditorWindow
    {
        Vector2 scroll;
        string selected, ticket, notice;
        [MenuItem("Window/Bloodnity/Panel")]
        public static void Open() => GetWindow<Panel>("Bloodnity",true,typeof(EditorWindow).Assembly.GetType("UnityEditor.ConsoleWindow"));
        void OnInspectorUpdate() => Repaint();

        public static string KeepRow(int index)
        {
            if (index<0 || index>=Bridge.Rows) return "invalid_edit";
            string status=(string)Persistence.Stage(Bridge.History[index])["status"];
            return status=="pending" ? null : status;
        }
        void OnGUI()
        {
            string state=Bridge.Ready ? "Playing" : Bridge.Editing ? "Edit Mode" : "Paused / switching";
            GUILayout.Label($"{Application.productName} · PID {Bridge.Pid} · {state}",EditorStyles.boldLabel);
            GUILayout.Label(Bridge.Project,EditorStyles.wordWrappedMiniLabel);
            if (!Bridge.Connected)
            {
                GUILayout.Label(Bridge.Notice ?? "Disconnected",EditorStyles.wordWrappedLabel);
                using (new EditorGUI.DisabledScope(!Bridge.Ready))
                    if (GUILayout.Button("Start local session",GUILayout.Height(28)))
                    {
                        Bridge.StartLocal();
                        notice=null;
                        GUIUtility.ExitGUI();
                    }
                GUILayout.Label(Bridge.Ready ? "Local editing stays inside Unity." : "Enter Play Mode to start editing.",EditorStyles.wordWrappedMiniLabel);
#if UNITY_EDITOR_OSX || UNITY_EDITOR_LINUX
                bool review=Bridge.Editing && Persistence.Count>0;
                using (new EditorGUI.DisabledScope(!Bridge.Ready && !review))
                    if (GUILayout.Button(review ? "Connect for CLI review" : "Connect external controller"))
                    {
                        try { Bridge.ConnectController(); notice=null; }
                        catch (System.Exception ex) { notice=ex.Message; }
                        GUIUtility.ExitGUI();
                    }
#endif
            }
            else
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(Bridge.Editing ? "Review connected" : (Bridge.LocalOnly ? "Local" : "Controller") + (Bridge.Armed ? " · Armed" : " · Read only"));
                if (GUILayout.Button("Disconnect")) { Bridge.Disconnect(); GUIUtility.ExitGUI(); }
                GUILayout.EndHorizontal();
                if (!Bridge.Editing)
                {
                    using (new EditorGUI.DisabledScope(!Bridge.Ready))
                        if (GUILayout.Button(Bridge.Armed ? "Disarm" : "Arm live edits",GUILayout.Height(30)))
                        { if (Bridge.Armed) Bridge.Disarm(); else Bridge.Arm(); }
                    GUILayout.Label("Closing the panel leaves the session running.",EditorStyles.wordWrappedMiniLabel);
                }
            }
            if (!string.IsNullOrEmpty(notice)) EditorGUILayout.HelpBox(notice,MessageType.Info);
            scroll=GUILayout.BeginScrollView(scroll);
            if (Bridge.Connected && !Bridge.Editing)
            {
                DrawControls();
                Bridge.DrawImages();
            }
            if (Persistence.Count>0) DrawPending();
            for (int i=Bridge.Rows-1; i>=0; i--)
            {
                var e=Bridge.History[i];
                bool wide=position.width>420;
                if (wide) GUILayout.BeginHorizontal();
                GUILayout.Label($"{e.Field.Property}   {e.Before:R} → {e.After:R}   {e.Message}",EditorStyles.wordWrappedLabel);
                if (!wide) GUILayout.BeginHorizontal();
                using (new EditorGUI.DisabledScope(!Bridge.Armed || Bridge.Verifying || e.Done || e.Message=="verifying"))
                {
                    if (GUILayout.Button("Undo",GUILayout.Width(65))) Bridge.UndoRow(i);
                    if (e.Field.Source!=null && e.Message=="applied" && GUILayout.Button("Keep",GUILayout.Width(65)))
                    {
                        notice=KeepRow(i) ?? "Pending only. Exit Play yourself to review.";
                        GUIUtility.ExitGUI();
                    }
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
        }
        void OnSelectionChange() { activeKey=null; Repaint(); }
        string activeKey;
        float initial, draft;
        void DrawControls()
        {
            var options=Bridge.Controls();
            if (options.Length==0)
            {
                GUILayout.Label("Select a perspective camera, light, sprite or UI Image in the active scene.",EditorStyles.wordWrappedMiniLabel);
                return;
            }
            var labels=System.Array.ConvertAll(options, f=>f.Object.name+" · "+f.Property+"  #"+f.Key.Substring(0,5));
            int index=System.Array.FindIndex(options,f=>f.Key==activeKey);
            index=EditorGUILayout.Popup(System.Math.Max(0,index),labels);
            var field=options[index];
            float value=field.Value;
            if (activeKey!=field.Key)
            {
                activeKey=field.Key;
                initial=draft=value;
            }
            using (new EditorGUI.DisabledScope(!Bridge.Armed || !Bridge.Ready || Bridge.Verifying))
            {
                draft=EditorGUILayout.Slider(draft,field.Min,field.Max);
                GUILayout.BeginHorizontal();
                GUILayout.Label($"Live {value:G5} {field.Unit}",EditorStyles.miniLabel);
                if (GUILayout.Button("Reset",GUILayout.Width(54))) initial=draft=value;
                using (new EditorGUI.DisabledScope(initial!=value || value==draft))
                if (GUILayout.Button("Apply",GUILayout.Width(64)))
                {
                    Bridge.SetFromPanel(field,initial,draft);
                    activeKey=null;
                    GUIUtility.ExitGUI();
                }
                GUILayout.EndHorizontal();
                if (initial!=value) GUILayout.Label("Value changed. Reset before editing.",EditorStyles.wordWrappedMiniLabel);
            }
        }

        void DrawPending()
        {
            GUILayout.Label("Pending · not saved",EditorStyles.boldLabel);
            if (!Bridge.Editing) GUILayout.Label("Live Undo does not discard a pending change.",EditorStyles.wordWrappedMiniLabel);
            foreach (var patch in Persistence.Items)
            {
                GUILayout.BeginVertical(EditorStyles.helpBox);
                GUILayout.Label($"{patch.scene} · {patch.label}\n{patch.property}   {patch.baseline:R} → {patch.desired:R}",EditorStyles.wordWrappedLabel);
                if (Bridge.Editing && selected==patch.id)
                {
                    GUILayout.Label($"{patch.objectId}\nSerialized field: {patch.path}",EditorStyles.wordWrappedMiniLabel);
                    if (GUILayout.Button("Apply & save this field"))
                    {
                        var result=Persistence.Apply(patch.id,ticket);
                        selected=ticket=null;
                        notice=(string)result["status"] switch {
                            "saved" => "Saved. Unity Undo changes the open scene; save again to commit that undo.",
                            "conflict" => $"Conflict: current value is {result["observed"]}. No save.",
                            "scene_changed" => "Scene file changed on disk. Reopen it and restage the field.",
                            "dirty_scene" => "Scene has unsaved edits. Resolve them first, then review again.",
                            _ => (string)result["status"]
                        };
                        GUIUtility.ExitGUI();
                    }
                }
                GUILayout.BeginHorizontal();
                if (Bridge.Editing && GUILayout.Button("Review"))
                {
                    selected=patch.id;
                    ticket=(string)Persistence.Diff()["review"];
                    notice=null;
                }
                using (new EditorGUI.DisabledScope(!Bridge.Editing && !Bridge.Armed))
                    if (GUILayout.Button("Discard"))
                    {
                        notice=(string)Persistence.Discard(patch.id)["status"];
                        selected=ticket=null;
                        GUIUtility.ExitGUI();
                    }
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
            }
        }
    }
}
