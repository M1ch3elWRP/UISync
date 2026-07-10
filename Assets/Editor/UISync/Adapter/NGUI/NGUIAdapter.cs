using UnityEngine;
using UnityEditor;
using MLBB.UISync.Adapter;
using MLBB.UISync.Builder;
using MLBB.UISync.Schema;
using Schema = MLBB.UISync.Schema;
using MLBB.UISync.Metadata;

namespace MLBB.UISync.Adapter.NGUI
{
    /// <summary>
    /// IBuilderAdapter 的 NGUI 实现。是 Builder/Schema 侧唯一知道 NGUI 类型的类：
    /// 创建 GameObject + UISprite/UILabel，按 Schema 字段写入，atlas/font 按 GUID 解析。
    /// 组件级 UIButton 重建委托给 <see cref="ComponentApplierRegistry"/>，本类不感知 Button。
    /// </summary>
    public sealed class NGUIAdapter : IBuilderAdapter
    {
        private GameObject _root;

        public object CreateContainer(UINode node, object parentHandle, BuildCtx ctx)
        {
            var go = new GameObject(node.Name ?? "Container");
            NGUIFieldIO.WriteNodeBase(go, node, null); // 纯容器无 UIWidget
            Attach(go, parentHandle);
            if (_root == null) _root = go;
            return go;
        }

        public object CreateImage(ImageNode node, object parentHandle, BuildCtx ctx)
        {
            var go = new GameObject(node.Name ?? "Image");
            UISprite sprite = AddSpriteComponent(go, node);
            WriteSpriteFields(sprite, node);
            NGUIFieldIO.WriteNodeBase(go, node, sprite);
            Attach(go, parentHandle);
            if (_root == null) _root = go;
            return go;
        }

        public object CreateText(TextNode node, object parentHandle, BuildCtx ctx)
        {
            var go = new GameObject(node.Name ?? "Label");
            UILabel label = go.AddComponent<UILabel>();
            WriteLabelFields(label, node);
            NGUIFieldIO.WriteNodeBase(go, node, label);
            Attach(go, parentHandle);
            if (_root == null) _root = go;
            return go;
        }

        public void ApplyRootWidget(UINode node, object rootHandle, BuildCtx ctx)
        {
            var go = rootHandle as GameObject;
            if (go == null || node == null) return;

            // root-* widget 写回根 GO 本身（get-or-AddComponent），不新建子节点。
            var imgNode = node as ImageNode;
            if (imgNode != null)
            {
                UISprite sprite = go.GetComponent<UISprite>();
                if (sprite == null) sprite = AddSpriteComponent(go, imgNode);
                WriteSpriteFields(sprite, imgNode);
                NGUIFieldIO.WriteNodeBase(go, node, sprite);
                return;
            }
            var txtNode = node as TextNode;
            if (txtNode != null)
            {
                UILabel label = go.GetComponent<UILabel>();
                if (label == null) label = go.AddComponent<UILabel>();
                WriteLabelFields(label, txtNode);
                NGUIFieldIO.WriteNodeBase(go, node, label);
            }
        }

        // ───────── widget 字段写入（CreateImage/CreateText 与 ApplyRootWidget 复用） ─────────

        /// <summary>
        /// 按 node.MirrorType 选择 AddComponent&lt;UISprite&gt; 还是 AddComponent&lt;UIMirrorSprite&gt;，
        /// 并在镜像类型时写回 TypeMirror/ClipOff。不调用 WriteSpriteFields——基类字段仍由调用方
        /// 显式调用 WriteSpriteFields 写入，职责分离，避免重复赋值。
        /// </summary>
        private static UISprite AddSpriteComponent(GameObject go, ImageNode node)
        {
            bool isMirror = !string.IsNullOrEmpty(node.MirrorType) && node.MirrorType != "Simple";
            UISprite sprite = isMirror ? (UISprite)go.AddComponent<UIMirrorSprite>() : go.AddComponent<UISprite>();
            if (isMirror)
            {
                var mirror = (UIMirrorSprite)sprite;
                mirror.TypeMirror = (UIMirrorSprite.MirrorType)System.Enum.Parse(typeof(UIMirrorSprite.MirrorType), node.MirrorType);
                mirror.ClipOff = node.MirrorClipOff;
            }
            return sprite;
        }

        private static void WriteSpriteFields(UISprite sprite, ImageNode node)
        {
            // atlas 按 GUID 解析
            UIAtlas atlas = ResolveAtlas(node.AtlasRef);
            if (atlas != null) sprite.atlas = atlas;
            sprite.spriteName = node.SpriteName;
            sprite.type = NGUIFieldIO.ToNGUISpriteType(node.SpriteType);
            sprite.flip = NGUIFieldIO.ToNGUIFlip(node.Flip);
            sprite.fillCenter = node.FillCenter;
            // 九宫格 border 在 atlas 资源上，MVP 不写回（见 README 风险项）
        }

        private static void WriteLabelFields(UILabel label, TextNode node)
        {
            // 字体：优先 TTF，次选 UIFont；FontRef 未记录资产（GUID 为空/资产缺失）时
            // 回退到 Unity 内置 Arial，避免 trueTypeFont 为 null 导致 UILabel 报错或不显示文字。
            Font ttf = ResolveFont(node.FontRef);
            if (ttf != null) label.trueTypeFont = ttf;
            else
            {
                UIFont bm = ResolveUIFont(node.FontRef);
                if (bm != null) label.bitmapFont = bm;
                else label.trueTypeFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
            label.text = node.Text ?? "";
            label.fontSize = node.FontSize;
            label.fontStyle = NGUIFieldIO.ToNGUIFontStyle(node.FontStyle);
            label.alignment = NGUIFieldIO.ToNGUIAlignment(node.Alignment);
            label.effectStyle = NGUIFieldIO.ToNGUIEffect(node.EffectStyle);
            label.effectColor = NGUIFieldIO.ToUnity(node.EffectColor);
            label.effectDistance = new Vector2(node.EffectDistance.X, node.EffectDistance.Y);
            label.overflowMethod = NGUIFieldIO.ToNGUIOverflow(node.Overflow);
            label.maxLineCount = node.MaxLineCount;
            label.applyGradient = node.ApplyGradient;
            label.gradientTop = NGUIFieldIO.ToUnity(node.GradientTop);
            label.gradientBottom = NGUIFieldIO.ToUnity(node.GradientBottom);
        }

        public void ApplyMetadata(object rootHandle, Schema.Metadata metadata)
        {
            var go = rootHandle as GameObject;
            if (go != null) MetadataStore.Write(go, metadata);
        }

        public void ApplyComponent(object rootHandle, ComponentNode compNode)
        {
            var go = rootHandle as GameObject;
            if (go == null || compNode == null) return;
            IComponentApplier applier = ComponentApplierRegistry.Get(compNode.ComponentType);
            if (applier != null)
                applier.Apply(go, compNode);
            else
                Debug.LogWarning("[UISync] 未注册的组件类型，跳过组件重建: " + compNode.ComponentType);
        }

        public object GetRootHandle() { return _root; }

        // ───────── 资源解析（GUID → 资产） ─────────

        private static UIAtlas ResolveAtlas(string guid)
        {
            if (string.IsNullOrEmpty(guid)) return null;
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(path)) return null;
            return AssetDatabase.LoadAssetAtPath<UIAtlas>(path);
        }

        private static Font ResolveFont(string guid)
        {
            if (string.IsNullOrEmpty(guid)) return null;
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(path)) return null;
            return AssetDatabase.LoadAssetAtPath<Font>(path);
        }

        private static UIFont ResolveUIFont(string guid)
        {
            if (string.IsNullOrEmpty(guid)) return null;
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(path)) return null;
            return AssetDatabase.LoadAssetAtPath<UIFont>(path);
        }

        private static void Attach(GameObject go, object parentHandle)
        {
            var parent = parentHandle as GameObject;
            if (parent != null)
                go.transform.SetParent(parent.transform, false);
        }
    }
}
