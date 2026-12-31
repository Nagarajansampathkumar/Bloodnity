using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Bloodnity
{
    public static partial class Bridge
    {
        // Paths are chosen locally. The wire protocol can only reference approved slots.
        static Images images;
        public static int LoadPng(Component target, string path)
        {
            if (!Ready || !Armed || pending!=null) throw new InvalidOperationException("Arm edits and wait for verification.");
            if (!target || target.gameObject.scene!=SceneManager.GetActiveScene())
                throw new InvalidOperationException("Select a target in the active scene.");
            if (images!=null && images.Target!=target)
                throw new InvalidOperationException("Disconnect to clear previews before changing target.");
            var set=images ?? new Images(target);
            int slot=set.Load(path);
            if (images==null)
            {
                images=set;
                fields.Add(set.Replace.Key,set.Replace);
                fields.Add(set.Add.Key,set.Add);
            }
            return slot;
        }

        internal static void DrawImages()
        {
            using (new EditorGUI.DisabledScope(!Ready || !Armed || pending!=null))
            {
                if (GUILayout.Button(images==null ? "Load PNG for selected sprite or UI Image" : "Load another PNG"))
                {
                    var go=Selection.activeGameObject;
                    Component target=images?.Target;
                    if (images==null && go)
                    {
                        target=go.GetComponent<SpriteRenderer>();
                        if (!target && Images.UI!=null) target=go.GetComponent(Images.UI);
                    }
                    string path=EditorUtility.OpenFilePanel("Live PNG preview","","png");
                    if (path.Length>0)
                    {
                        try { LoadPng(target,path); }
                        catch (Exception ex) { EditorUtility.DisplayDialog("Bloodnity",ex.Message,"OK"); }
                    }
                }
                if (images==null) return;
                GUILayout.Label(images.Target ? images.Target.name+" · cleared on disconnect" : "Target lost. Disconnect to clear.");
                for (int i=1;i<images.Slots.Count;i++)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(i+"  "+images.Slots[i].name,EditorStyles.miniLabel);
                    ImageButton(images.Replace,i,"Swap");
                    ImageButton(images.Add,i,"Add");
                    GUILayout.EndHorizontal();
                }
            }
        }

        static void ImageButton(Field field,int slot,string label)
        {
            using (new EditorGUI.DisabledScope(!field.Valid || field.Value==slot))
            if (GUILayout.Button(label,GUILayout.Width(54)))
            {
                SetFromPanel(field,field.Value,slot);
                GUIUtility.ExitGUI();
            }
        }

        sealed class Images
        {
            // UGUI is optional. Resolve the public Image API only when present.
            internal static readonly Type UI=Type.GetType("UnityEngine.UI.Image, UnityEngine.UI");
            internal readonly Component Target;
            internal readonly List<Sprite> Slots=new List<Sprite>();
            internal readonly Field Replace,Add;
            Component child;
            readonly SpriteRenderer world;
            int pixels;
            bool added;

            internal Images(Component target)
            {
                Target=target;
                world=target as SpriteRenderer;
                if (!world && (UI==null || !UI.IsInstanceOfType(target)))
                    throw new ArgumentException("Select a SpriteRenderer or UI Image.");
                if (!world && UI.GetProperty("type").GetValue(target).ToString()!="Simple")
                    throw new ArgumentException("Select a Simple UI Image.");
                var original=Read(target);
                if (!original) throw new ArgumentException("Select an existing sprite.");
                Slots.Add(original);
                Replace=Make("image.swap",()=>Index(Target),i=>Write(Target,Slots[i]));
                Add=Make("image.add",()=>!added ? 0 : child ? Index(child) : -1,SetChild);
            }
            Field Make(string name,Func<int> get,Action<int> put) => new Field {
                Object=Target,Property=name,Unit="png-slot",Min=0,Max=0,
                Eligible=()=>Target && Target.gameObject.activeInHierarchy && Slots[0],
                Read=()=>get(),Write=v=>put((int)v)
            };
            static Sprite Read(Component c) => c is SpriteRenderer r ? r.sprite : (Sprite)UI.GetProperty("sprite").GetValue(c);
            static void Write(Component c,Sprite sprite)
            {
                if (c is SpriteRenderer r) r.sprite=sprite;
                else UI.GetProperty("sprite").SetValue(c,sprite);
            }
            int Index(Component c)
            {
                Sprite current=Read(c);
                if (!current || (!(c is SpriteRenderer) && (Sprite)UI.GetProperty("overrideSprite").GetValue(c)!=current)) return -1;
                return Slots.IndexOf(current);
            }

            static uint UInt(byte[] b,int i) => ((uint)b[i]<<24)|((uint)b[i+1]<<16)|((uint)b[i+2]<<8)|b[i+3];
            internal int Load(string path)
            {
                if (Slots.Count>8) throw new InvalidOperationException("Eight PNGs maximum per connection.");
                byte[] data;
                using (var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
                {
                    if (input.Length<33 || input.Length>8388608) throw new InvalidDataException("PNG must be at most 8 MiB.");
                    data=new BinaryReader(input).ReadBytes((int)input.Length);
                }
                uint w=UInt(data,16),h=UInt(data,20);
                if (UInt(data,0)!=0x89504e47 || UInt(data,4)!=0x0d0a1a0a || UInt(data,8)!=13 ||
                    UInt(data,12)!=0x49484452 || w==0 || h==0 || w>2048 || h>2048 || pixels+w*h>8388608)
                    throw new InvalidDataException("Invalid PNG or exceeded 2048 per side / 8 megapixel session limit.");
                var texture=new Texture2D(2,2,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave};
                try
                {
                    if (!texture.LoadImage(data,true) || texture.width!=w || texture.height!=h)
                        throw new InvalidDataException("PNG decode failed.");
                    var source=Slots[0];
                    var rect=source.rect;
                    var pivot=new Vector2(source.pivot.x/rect.width,source.pivot.y/rect.height);
                    float ppu=source.pixelsPerUnit*w/rect.width;
                    var sprite=Sprite.Create(texture,new Rect(0,0,w,h),pivot,ppu,0,SpriteMeshType.FullRect);
                    sprite.hideFlags=HideFlags.HideAndDontSave;
                    sprite.name=Path.GetFileName(path);
                    Slots.Add(sprite);
                    pixels+=(int)(w*h);
                    Replace.Max=Add.Max=Slots.Count-1;
                    return Slots.Count-1;
                }
                catch { Object.Destroy(texture); throw; }
            }
            void SetChild(int slot)
            {
                if (slot==0)
                {
                    added=false;
                    if (child)
                    {
                        child.gameObject.SetActive(false);
                        child.transform.SetParent(null,false);
                        Object.Destroy(child.gameObject);
                        child=null;
                    }
                    return;
                }
                if (!child)
                {
                    const string name="Bloodnity PNG preview";
                    var go=world ? new GameObject(name) : new GameObject(name,typeof(RectTransform));
                    go.hideFlags=HideFlags.DontSave;
                    go.transform.SetParent(Target.transform,false);
                    if (world)
                    {
                        var r=go.AddComponent<SpriteRenderer>();
                        r.sortingLayerID=world.sortingLayerID;
                        r.sortingOrder=Math.Min(32767,world.sortingOrder+1);
                        r.transform.localPosition=Vector3.right*Slots[0].rect.width/Slots[0].pixelsPerUnit;
                        child=r;
                    }
                    else
                    {
                        var rt=(RectTransform)go.transform;
                        rt.sizeDelta=((RectTransform)Target.transform).rect.size;
                        rt.anchoredPosition=Vector2.right*rt.sizeDelta.x;
                        child=go.AddComponent(UI);
                        UI.GetProperty("raycastTarget").SetValue(child,false);
                        UI.GetProperty("preserveAspect").SetValue(child,true);
                    }
                }
                Write(child,Slots[slot]);
                added=true;
            }
            internal void Clear()
            {
                if (Target && Slots.Contains(Read(Target)) && Slots[0]) Write(Target,Slots[0]);
                SetChild(0);
                for (int i=1;i<Slots.Count;i++) if (Slots[i])
                {
                    Object.Destroy(Slots[i].texture);
                    Object.Destroy(Slots[i]);
                }
            }
        }
    }
}
