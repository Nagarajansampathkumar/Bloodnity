using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Bloodnity.Transport;

namespace Bloodnity
{
    internal static class Persistence
    {
        internal sealed class Patch
        {
            public string id, scene, sceneGuid, objectId, path, property, label, sceneRevision;
            public float baseline, desired;
        }
        const string Baselines="Bloodnity.authoring.v1";
        const string Store="Library/Bloodnity/pending-v1.json";
        static List<Patch> patches;
        static List<Patch> sources;
        static string review;
        static List<Patch> Pending => patches ??= File.Exists(Store)
            ? JsonConvert.DeserializeObject<List<Patch>>(File.ReadAllText(Store)) : new List<Patch>();
        internal static int Count => Pending.Count;
        internal static IReadOnlyList<Patch> Items => Pending;
        internal static void ClearReview() => review=null;
        static string Id() => Guid.NewGuid().ToString("N");
        static string Revision(string path)
        {
            using var file=File.OpenRead(path);
            using var hash=System.Security.Cryptography.SHA256.Create();
            return Convert.ToBase64String(hash.ComputeHash(file));
        }
        static bool Allowed(Component item) => item && item.name.StartsWith("[Bloodnity] ",StringComparison.Ordinal)
            && !PrefabUtility.IsPartOfAnyPrefab(item) && !EditorUtility.IsPersistent(item)
            && (item is Light || item is Camera camera && !camera.orthographic && !camera.usePhysicalProperties);
        static string PathFor(Component item) => item is Camera ? "field of view" : "m_Intensity";
        static string PropertyFor(Component item) => item is Camera ? "camera.fieldOfView" : "light.intensity";
        internal static void Capture()
        {
            sources=new List<Patch>();
            SessionState.EraseString(Baselines);
            var scene=SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.isDirty || !scene.path.StartsWith("Assets/",StringComparison.Ordinal)
                || PrefabStageUtility.GetCurrentPrefabStage()!=null) return;
            string revision=null;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var item in root.GetComponentsInChildren<Component>(true))
            {
                if (!Allowed(item)) continue;
                var gid=GlobalObjectId.GetGlobalObjectIdSlow(item);
                if (gid.targetObjectId==0 || gid.identifierType!=2) continue;
                using var serialized=new SerializedObject(item);
                var prop=serialized.FindProperty(PathFor(item));
                if (prop==null || prop.propertyType!=SerializedPropertyType.Float || !float.IsFinite(prop.floatValue)) continue;
                sources.Add(new Patch { scene=scene.path,sceneGuid=AssetDatabase.AssetPathToGUID(scene.path),
                    objectId=gid.ToString(),path=prop.propertyPath,property=PropertyFor(item),
                    label=item.name,baseline=prop.floatValue,sceneRevision=revision ??= Revision(scene.path) });
            }
            SessionState.SetString(Baselines,JsonConvert.SerializeObject(sources));
        }
        internal static Patch Source(Component item)
        {
            if (!Allowed(item)) return null;
            sources ??= JsonConvert.DeserializeObject<List<Patch>>(SessionState.GetString(Baselines,"[]"));
            string gid=GlobalObjectId.GetGlobalObjectIdSlow(item).ToString();
            return sources.Find(x=>x.objectId==gid && x.scene==item.gameObject.scene.path && x.property==PropertyFor(item));
        }
        static void Save(List<Patch> next)
        {
            Directory.CreateDirectory("Library/Bloodnity");
            string temp=Store+"."+Id();
            try
            {
                File.WriteAllText(temp,JsonConvert.SerializeObject(next,Formatting.Indented));
                if (File.Exists(Store)) File.Replace(temp,Store,null);
                else File.Move(temp,Store);
                patches=next;
                ClearReview();
            }
            finally { File.Delete(temp); }
        }
        internal static JObject Stage(Bridge.Edit edit)
        {
            if (!Bridge.Ready || !Bridge.Armed) return Reply("disarmed");
            if (edit==null || edit.Done || edit.Message!="applied") return Reply("invalid_edit");
            var f=edit.Field;
            if (!f.Valid || f.Value!=edit.After) return Reply("conflict");
            if (f.Source==null || Source(f.Object)!=f.Source) return Reply("not_authorable");
            if (edit.After==f.Source.baseline) return Reply("unchanged");
            var patch=Pending.Find(x=>x.objectId==f.Source.objectId && x.path==f.Source.path);
            if (patch!=null && (patch.desired!=edit.After || patch.baseline!=f.Source.baseline)) return Reply("already_staged");
            if (patch==null)
            {
                patch=JObject.FromObject(f.Source).ToObject<Patch>();
                patch.id=Id(); patch.desired=edit.After;
                Save(new List<Patch>(Pending){patch});
            }
            return new JObject { ["status"]="pending",["patch"]=JObject.FromObject(patch),["persisted"]=false };
        }
        internal static JObject Diff()
        {
            if (Bridge.Editing) review ??= Id();
            return new JObject { ["status"]="ok",["patches"]=JArray.FromObject(Pending),["review"]=Bridge.Editing ? review : null };
        }
        internal static JObject Discard(string id)
        {
            if (!(Bridge.Editing || Bridge.Ready && Bridge.Armed)) return Reply("disarmed");
            if (string.IsNullOrEmpty(id) || !Pending.Any(x=>x.id==id)) return Reply("unknown_patch");
            Save(Pending.Where(x=>x.id!=id).ToList());
            return Reply("discarded");
        }
        internal static JObject Apply(string id,string ticket)
        {
            if (!Bridge.Editing) return Reply("edit_mode_required");
            if (review==null || ticket!=review) return Reply("review_required");
            ClearReview();
            var patch=Pending.Find(x=>x.id==id);
            if (patch==null || string.IsNullOrEmpty(id)) return Reply("unknown_patch");
            var scene=SceneManager.GetActiveScene();
            if (!scene.isLoaded || scene.path!=patch.scene || !scene.path.StartsWith("Assets/",StringComparison.Ordinal)
                || AssetDatabase.AssetPathToGUID(scene.path)!=patch.sceneGuid || PrefabStageUtility.GetCurrentPrefabStage()!=null)
                return Reply("wrong_scene");
            if (!GlobalObjectId.TryParse(patch.objectId,out var gid)) return Reply("stale_target");
            var item=GlobalObjectId.GlobalObjectIdentifierToObjectSlow(gid) as Component;
            if (!Allowed(item) || item.gameObject.scene!=scene || PathFor(item)!=patch.path || PropertyFor(item)!=patch.property)
                return Reply("stale_target");
            float value=patch.desired;
            if (!float.IsFinite(value) || (item is Camera ? value<20 || value>110 : value<0 || value>5)) return Reply("out_of_range");
            using var serialized=new SerializedObject(item);
            var prop=serialized.FindProperty(patch.path);
            if (prop==null || prop.propertyType!=SerializedPropertyType.Float) return Reply("stale_target");
            if (prop.floatValue!=patch.baseline) return new JObject { ["status"]="conflict",["observed"]=prop.floatValue };
            if (scene.isDirty) return Reply("dirty_scene");
            // A clean in-memory scene can still be stale if another editor wrote the file.
            if (!File.Exists(scene.path) || Revision(scene.path)!=patch.sceneRevision) return Reply("scene_changed");
            if (!AssetDatabase.IsOpenForEdit(scene.path)) return Reply("read_only");
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Bloodnity: Keep "+patch.property);
            prop.floatValue=value;
            if (!serialized.ApplyModifiedProperties()) return Reply("apply_failed");
            // Flush deferred Undo records before saving so Unity does not re-dirty the scene next update.
            Undo.FlushUndoRecordObjects();
            serialized.Update();
            if (prop.floatValue!=value || !EditorSceneManager.SaveScene(scene)) return Reply("save_failed");
            var remaining=Pending.Where(x=>x.id!=id).ToList();
            // Our single-field save creates a new disk revision for sibling patches.
            string revision=Revision(scene.path);
            foreach (var sibling in remaining)
                if (sibling.sceneGuid==patch.sceneGuid && sibling.sceneRevision==patch.sceneRevision)
                    sibling.sceneRevision=revision;
            Save(remaining);
            return new JObject { ["status"]="saved",["persisted"]=true,["observed"]=prop.floatValue };
        }
    }
}
