using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Bloodnity.Transport;

namespace Bloodnity
{
    public static partial class Bridge
    {
        internal static bool Verifying => pending!=null;

        // Only the in-process panel can opt in an unmarked camera or light.
        // Controller discovery continues to follow the existing allowlist.
        internal static Field[] Controls()
        {
            if (!Connected || !Ready) return System.Array.Empty<Field>();
            var go=Selection.activeGameObject;
            if (LocalOnly && go && go.scene==SceneManager.GetActiveScene())
            {
                Attach(go.GetComponent<Camera>());
                Attach(go.GetComponent<Light>());
            }
            return fields.Values.Where(f=>f.Unit!="png-slot" && f.Valid)
                .OrderByDescending(f=>f.Object.gameObject==go).ToArray();
        }

        static void Attach(Component component)
        {
            if (!component || fields.Values.Any(f=>f.Object==component)) return;
            RegisterLensOrLight(component);
        }

        internal static void SetFromPanel(Field field,float expected,float value)
        {
            if (!Connected || !Ready || !Armed || Verifying || !field.Valid) return;
            Dispatch(new Request { Deadline=Now+2000, Body=new JObject {
                ["id"]=Id(),["op"]="set",["target"]=field.Key,["property"]=field.Property,
                ["unit"]=field.Unit,["mode"]="live",["expected"]=expected,["value"]=value
            }});
        }
    }
}
