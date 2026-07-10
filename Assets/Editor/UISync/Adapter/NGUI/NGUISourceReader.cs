using UnityEngine;
using UnityEditor;
using System.IO;
using MLBB.UISync.Adapter;
using MLBB.UISync.Exporter;
using MLBB.UISync.Importer;
using MLBB.UISync.Schema;

namespace MLBB.UISync.Adapter.NGUI
{
    /// <summary>
    /// IComponentSourceReader 的 NGUI 实现。遍历 root GameObject：
    /// 1) 经 ComponentApplierRegistry.Detect 识别组件类型；
    /// 2) 读 root 基础字段 + 子 UISprite（Background）+ 子 UILabel（Label）为原始节点；
    /// 3) 委托对应 IComponentApplier.Read 读组件 Props（UIButton 状态色/sprite/boxCollider）。
    /// 产出 ComponentSource 交给 ButtonMapper 组装，本类不做组件语义组装。
    /// </summary>
    public sealed class NGUISourceReader : IComponentSourceReader
    {
        public ComponentSource Read(GameObject root, Schema.Metadata meta)
        {
            var src = new ComponentSource { Metadata = meta };

            // 组件类型识别（按已注册 Applier 的 Detect）
            IComponentApplier applier = ComponentApplierRegistry.Detect(root);
            src.ComponentType = applier != null ? applier.ComponentType : MLBB.UISync.Mapper.ContainerMapper.Type;
            if (applier != null)
                applier.Read(root, src.Props);

            // 根基础字段（用 UIButton 所在 GO 的 transform；UIWidget 基类字段在子节点上读）
            src.RootName = root.name;
            src.Visible = root.activeSelf;
            ReadTransformInto(root.transform, src);

            // 子节点：递归读取整棵子树（思路一）。每个直接子 GO → ReadNode 产出一个 UINode，
            // 其自身的深层子节点填入该 UINode.Children，层级与 Unity 1:1 对齐。
            // - 挂 UISprite 的 GO → ImageNode（若还有子节点，Figma 侧建带 IMAGE fill 的 Frame 承载子节点）
            // - 挂 UILabel 的 GO → TextNode
            // - 纯容器 GO（无 widget）→ FrameNode
            for (int i = 0; i < root.transform.childCount; i++)
            {
                GameObject childGo = root.transform.GetChild(i).gameObject;
                UINode childNode = ReadNode(childGo);
                src.Children.Add(new PrimitiveChild
                {
                    Role = RoleOf(childNode),
                    Node = childNode
                });
            }

            // 根 GO 自身的 UISprite/UILabel（如 m_Button_Mid01 背景切图挂在根节点而非子节点）。
            // 标 root-* 角色随 UINode 序列化，回导入时写回根 GO 而非新建子节点（保结构无损）。
            UISprite rootSprite = root.GetComponent<UISprite>();
            if (rootSprite != null)
            {
                ImageNode img = ReadImage(rootSprite);
                img.Role = UINodeRole.RootBackground;
                src.Children.Add(new PrimitiveChild { Role = UINodeRole.RootBackground, Node = img });
            }
            UILabel rootLabel = root.GetComponent<UILabel>();
            if (rootLabel != null)
            {
                TextNode txt = ReadText(rootLabel);
                txt.Role = UINodeRole.RootLabel;
                src.Children.Add(new PrimitiveChild { Role = UINodeRole.RootLabel, Node = txt });
            }

            return src;
        }

        // ───────── 递归子树读取（思路一） ─────────

        /// <summary>
        /// 递归读取一个 GO 及其整棵子树为 UINode：
        /// - 挂 UISprite → ImageNode（若还有子节点，Figma 侧建带 IMAGE fill 的 Frame 承载子节点）
        /// - 挂 UILabel  → TextNode
        /// - 纯容器(无 widget) → FrameNode
        /// 每个 GO 的直接子节点递归填入 node.Children，层级与 Unity 1:1 对齐。
        /// </summary>
        private static UINode ReadNode(GameObject go)
        {
            UINode node;
            UISprite sp = go.GetComponent<UISprite>();
            if (sp != null)
            {
                node = ReadImage(sp);
            }
            else
            {
                UILabel lb = go.GetComponent<UILabel>();
                if (lb != null)
                {
                    node = ReadText(lb);
                }
                else
                {
                    var frame = new FrameNode { Name = go.name, Visible = go.activeSelf };
                    NGUIFieldIO.ReadTransform(go.transform, frame);
                    node = frame;
                }
            }

            // 递归子树：每个直接子 GO 产出一个 UINode 填入 Children，深层继续递归。
            int childCount = go.transform.childCount;
            for (int i = 0; i < childCount; i++)
            {
                GameObject sub = go.transform.GetChild(i).gameObject;
                UINode subNode = ReadNode(sub);
                if (node.Children == null)
                    node.Children = new System.Collections.Generic.List<UINode>();
                node.Children.Add(subNode);
            }
            return node;
        }

        /// <summary>
        /// PrimitiveChild.Role 在 Mapper.Compose 时被丢弃（角色随 UINode.Role 序列化），
        /// 此处仅为可读性标注 background/label，非承载语义。
        /// </summary>
        private static string RoleOf(UINode node)
        {
            if (node is ImageNode) return "background";
            if (node is TextNode) return "label";
            return "";
        }

        // ───────── 原始节点读取 ─────────

        private static ImageNode ReadImage(UISprite sp)
        {
            var node = new ImageNode { Name = sp.gameObject.name };
            NGUIFieldIO.ReadWidgetBase(sp, node);

            node.SpriteName = sp.spriteName;
            node.SpriteType = NGUIFieldIO.ToSchemaSpriteType(sp.type);
            node.Flip = NGUIFieldIO.ToSchemaFlip(sp.flip);
            node.FillCenter = sp.fillCenter;

            // atlas GUID
            UIAtlas atlas = sp.atlas;
            if (atlas != null)
            {
                string path = AssetDatabase.GetAssetPath(atlas);
                if (!string.IsNullOrEmpty(path))
                    node.AtlasRef = AssetDatabase.AssetPathToGUID(path);
            }

            // 九宫格边框（只读，来自 atlas UISpriteData；NGUI 存为四个独立 int：borderLeft/Bottom/Right/Top）。
            // UIMirrorSprite（镜像切图）的九宫格与否不看 sp.type（该字段常年是 Simple），
            // 而是看 TypeMirror 是否带 "Sliced" 前缀——两个独立维度，缺这个分支会导致镜像九宫格图
            // 读不到 border（sp.type==Sliced 恒为 false）。
            bool isSlicedMirror = sp is UIMirrorSprite ms && ms.TypeMirror.ToString().StartsWith("Sliced");
            if ((sp.type == UIBasicSprite.Type.Sliced || isSlicedMirror) && atlas != null && !string.IsNullOrEmpty(sp.spriteName))
            {
                UISpriteData sd = atlas.GetSprite(sp.spriteName);
                if (sd != null)
                {
                    node.Border = new SchemaEdges(sd.borderLeft, sd.borderTop, sd.borderRight, sd.borderBottom);
                }
            }

            // 抠图 PNG（保持原始尺寸，不在 Unity 侧合成 9-slice）。
            // 9-slice 由 Figma 侧用 9 块 Rectangle + constraints + CROP imageTransform 模拟，
            // 避免重复生成合成资源。border 无效时 Figma 侧 clamp。
            if (atlas != null && !string.IsNullOrEmpty(node.AtlasRef) && !string.IsNullOrEmpty(sp.spriteName))
            {
                node.SpritePngPath = ExportSpriteSheet.ExportSprite(node.AtlasRef, sp.spriteName);
                if (!string.IsNullOrEmpty(node.SpritePngPath))
                {
                    string absPath = ExportSpriteSheet.ToAbsolutePath(node.SpritePngPath);
                    if (!string.IsNullOrEmpty(absPath) && File.Exists(absPath))
                    {
                        byte[] bytes = File.ReadAllBytes(absPath);
                        // NGUI mColor 是顶点色，渲染即逐像素乘法（含 alpha）：finalPixel = spritePixel * mColor，
                        // 透明像素乘完仍透明。Figma 的 SOLID fill 会铺满整个节点矩形、无法按 IMAGE 层 alpha 裁剪，
                        // 故非白 tint 直接烘焙进 PNG 像素（仅用于 Figma 显示），透明边缘保持透明。
                        // node.Color 仍保留原始 tint（走 pluginData 无损回程），Unity 侧仍对原图集切图重放 mColor。
                        bytes = BakeTintIntoPng(bytes, sp.color);
                        node.SpritePngData = System.Convert.ToBase64String(bytes);
                    }
                }
            }

            // 镜像切图（UIMirrorSprite : UISprite，GetComponent<UISprite> 探测路径天然能拿到实例）。
            // TypeMirror/ClipOff 是公开属性，不用反射；null=普通 UISprite，非镜像。
            if (sp is UIMirrorSprite mirror)
            {
                node.MirrorType = mirror.TypeMirror.ToString();
                node.MirrorClipOff = mirror.ClipOff;
            }
            return node;
        }

        /// <summary>
        /// 把 NGUI 顶点色 tint 逐像素乘进 PNG（RGBA 全通道，尊重原图 alpha）。纯白 tint 直接返回原字节。
        /// 仅供 Figma 显示还原 mColor 乘法效果，不改变 Unity 侧的原图集切图与 node.Color。
        /// </summary>
        private static byte[] BakeTintIntoPng(byte[] pngBytes, Color tint)
        {
            if (pngBytes == null || pngBytes.Length == 0) return pngBytes;
            if (tint.r >= 0.999f && tint.g >= 0.999f && tint.b >= 0.999f && tint.a >= 0.999f)
                return pngBytes;

            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!tex.LoadImage(pngBytes)) return pngBytes;
                Color32[] px = tex.GetPixels32();
                for (int i = 0; i < px.Length; i++)
                {
                    Color32 c = px[i];
                    c.r = (byte)Mathf.RoundToInt(c.r * tint.r);
                    c.g = (byte)Mathf.RoundToInt(c.g * tint.g);
                    c.b = (byte)Mathf.RoundToInt(c.b * tint.b);
                    c.a = (byte)Mathf.RoundToInt(c.a * tint.a);
                    px[i] = c;
                }
                tex.SetPixels32(px);
                tex.Apply(false);
                return tex.EncodeToPNG();
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }
        }

        private static TextNode ReadText(UILabel lb)
        {
            var node = new TextNode { Name = lb.gameObject.name };
            NGUIFieldIO.ReadWidgetBase(lb, node);

            node.Text = lb.text ?? "";
            node.FontSize = lb.fontSize;
            node.FontStyle = NGUIFieldIO.ToSchemaFontStyle(lb.fontStyle);
            node.Alignment = NGUIFieldIO.ToSchemaAlignment(lb.alignment);
            node.EffectStyle = NGUIFieldIO.ToSchemaEffect(lb.effectStyle);
            node.EffectColor = NGUIFieldIO.ToSchema(lb.effectColor);
            node.EffectDistance = new SchemaVec2(lb.effectDistance.x, lb.effectDistance.y);
            node.Overflow = NGUIFieldIO.ToSchemaOverflow(lb.overflowMethod);
            node.MaxLineCount = lb.maxLineCount;
            node.ApplyGradient = lb.applyGradient;
            node.GradientTop = NGUIFieldIO.ToSchema(lb.gradientTop);
            node.GradientBottom = NGUIFieldIO.ToSchema(lb.gradientBottom);

            // 字体 GUID：优先 TTF，次选 UIFont
            Font ttf = lb.trueTypeFont;
            if (ttf != null)
            {
                string path = AssetDatabase.GetAssetPath(ttf);
                if (!string.IsNullOrEmpty(path))
                    node.FontRef = AssetDatabase.AssetPathToGUID(path);
            }
            else if (lb.bitmapFont != null)
            {
                string path = AssetDatabase.GetAssetPath(lb.bitmapFont);
                if (!string.IsNullOrEmpty(path))
                    node.FontRef = AssetDatabase.AssetPathToGUID(path);
            }
            return node;
        }

        private static void ReadTransformInto(Transform t, ComponentSource src)
        {
            if (t == null) return;
            Vector3 p = t.localPosition;
            src.X = p.x; src.Y = p.y;
            Vector3 s = t.localScale;
            src.ScaleX = s.x; src.ScaleY = s.y;
            Vector3 e = t.localEulerAngles;
            src.RotationZ = e.z;
        }
    }
}
