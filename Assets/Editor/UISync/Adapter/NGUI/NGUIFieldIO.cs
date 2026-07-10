using UnityEngine;
using MLBB.UISync.Schema;

namespace MLBB.UISync.Adapter.NGUI
{
    /// <summary>
    /// NGUI 字段与 Schema 的双向转换工具。集中处理颜色、枚举映射、UIWidget 基类字段、
    /// transform 读写。这是 NGUI 类型与 Schema 之间的唯一翻译点，便于审查与扩展。
    /// 读/写均直接访问 NGUI 公共属性（操作的是已加载到内存的 GameObject 实例，
    /// 预制件资产走 PrefabUtility.LoadPrefabContents/SaveAsPrefabAsset，不文本解析二进制预制件）。
    /// </summary>
    internal static class NGUIFieldIO
    {
        // ───────── 颜色（hex RRGGBBAA ↔ UnityEngine.Color） ─────────

        public static string ToSchema(Color c)
        {
            Color32 c32 = c;
            return string.Format("{0:X2}{1:X2}{2:X2}{3:X2}", c32.r, c32.g, c32.b, c32.a);
        }

        public static Color ToUnity(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return Color.white;
            if (hex.Length < 8)
            {
                if (hex.Length == 6) hex += "FF";
                else return Color.white;
            }
            byte r = ParseHex(hex, 0);
            byte g = ParseHex(hex, 2);
            byte b = ParseHex(hex, 4);
            byte a = ParseHex(hex, 6);
            return new Color32(r, g, b, a);
        }

        private static byte ParseHex(string s, int start)
        {
            int hi = HexVal(s[start]);
            int lo = HexVal(s[start + 1]);
            return (byte)((hi << 4) | lo);
        }

        private static int HexVal(char ch)
        {
            if (ch >= '0' && ch <= '9') return ch - '0';
            if (ch >= 'a' && ch <= 'f') return ch - 'a' + 10;
            if (ch >= 'A' && ch <= 'F') return ch - 'A' + 10;
            return 0;
        }

        // ───────── 枚举映射 ─────────

        public static SchemaPivot ToSchemaPivot(UIWidget.Pivot p) { return (SchemaPivot)(int)p; }
        public static UIWidget.Pivot ToNGUIPivot(SchemaPivot p) { return (UIWidget.Pivot)(int)p; }

        public static SchemaSpriteType ToSchemaSpriteType(UIBasicSprite.Type t) { return (SchemaSpriteType)(int)t; }
        public static UIBasicSprite.Type ToNGUISpriteType(SchemaSpriteType t) { return (UIBasicSprite.Type)(int)t; }

        public static SchemaFlip ToSchemaFlip(UIBasicSprite.Flip f) { return (SchemaFlip)(int)f; }
        public static UIBasicSprite.Flip ToNGUIFlip(SchemaFlip f) { return (UIBasicSprite.Flip)(int)f; }

        public static SchemaFontStyle ToSchemaFontStyle(FontStyle s) { return (SchemaFontStyle)(int)s; }
        public static FontStyle ToNGUIFontStyle(SchemaFontStyle s) { return (FontStyle)(int)s; }

        public static SchemaOverflow ToSchemaOverflow(UILabel.Overflow o) { return (SchemaOverflow)(int)o; }
        public static UILabel.Overflow ToNGUIOverflow(SchemaOverflow o) { return (UILabel.Overflow)(int)o; }

        // NGUIText.Alignment: Automatic, Left, Center, Right, Justified
        public static SchemaAlignment ToSchemaAlignment(NGUIText.Alignment a)
        {
            switch (a)
            {
                case NGUIText.Alignment.Left: return SchemaAlignment.Left;
                case NGUIText.Alignment.Center: return SchemaAlignment.Center;
                case NGUIText.Alignment.Right: return SchemaAlignment.Right;
                case NGUIText.Alignment.Justified: return SchemaAlignment.Justified;
                case NGUIText.Alignment.Automatic: return SchemaAlignment.Automatic; // 无损保留，Figma 侧按 pivot 解析
                default: return SchemaAlignment.Automatic;
            }
        }

        public static NGUIText.Alignment ToNGUIAlignment(SchemaAlignment a)
        {
            switch (a)
            {
                case SchemaAlignment.Left: return NGUIText.Alignment.Left;
                case SchemaAlignment.Center: return NGUIText.Alignment.Center;
                case SchemaAlignment.Right: return NGUIText.Alignment.Right;
                case SchemaAlignment.Justified: return NGUIText.Alignment.Justified;
                case SchemaAlignment.Automatic: return NGUIText.Alignment.Automatic;
                default: return NGUIText.Alignment.Automatic;
            }
        }

        // UILabel.Effect: None, Shadow, Outline, Outline8, OutlineAct, OutlineNew
        public static SchemaEffectStyle ToSchemaEffect(UILabel.Effect e)
        {
            switch (e)
            {
                case UILabel.Effect.Shadow: return SchemaEffectStyle.Shadow;
                case UILabel.Effect.Outline: return SchemaEffectStyle.Outline;
                case UILabel.Effect.Outline8: return SchemaEffectStyle.Outline8;
                case UILabel.Effect.OutlineAct:
                case UILabel.Effect.OutlineNew:
                    return SchemaEffectStyle.Outline;
                default: return SchemaEffectStyle.None;
            }
        }

        public static UILabel.Effect ToNGUIEffect(SchemaEffectStyle e)
        {
            switch (e)
            {
                case SchemaEffectStyle.Shadow: return UILabel.Effect.Shadow;
                case SchemaEffectStyle.Outline: return UILabel.Effect.Outline;
                case SchemaEffectStyle.Outline8: return UILabel.Effect.Outline8;
                default: return UILabel.Effect.None;
            }
        }

        // ───────── UIWidget 基类 + transform ─────────

        /// <summary>把 UIWidget 基类字段与 transform 读入 UINode 基类字段。</summary>
        public static void ReadWidgetBase(UIWidget w, UINode node)
        {
            if (w == null) return;
            node.Width = w.width;
            node.Height = w.height;
            node.Pivot = ToSchemaPivot(w.pivot);
            node.Depth = w.depth;
            node.Color = ToSchema(w.color);
            node.Visible = w.gameObject.activeSelf;
            ReadTransform(w.transform, node);
        }

        public static void ReadTransform(Transform t, UINode node)
        {
            if (t == null) return;
            Vector3 p = t.localPosition;
            node.X = p.x; node.Y = p.y;
            Vector3 s = t.localScale;
            node.ScaleX = s.x; node.ScaleY = s.y;
            Vector3 e = t.localEulerAngles;
            node.RotationZ = e.z;
        }

        /// <summary>把 UINode 基类字段与 transform 写到 GameObject（含 UIWidget 基类字段，若 widget 非空）。</summary>
        public static void WriteNodeBase(GameObject go, UINode node, UIWidget widget)
        {
            go.name = node.Name;
            go.SetActive(node.Visible);
            Vector3 p = go.transform.localPosition;
            p.x = node.X; p.y = node.Y; p.z = 0;
            go.transform.localPosition = p;
            Vector3 s = go.transform.localScale;
            s.x = node.ScaleX; s.y = node.ScaleY; s.z = 1;
            go.transform.localScale = s;
            go.transform.localEulerAngles = new Vector3(0, 0, node.RotationZ);

            if (widget != null)
            {
                widget.width = node.Width;
                widget.height = node.Height;
                // 用 rawPivot 而非 pivot：pivot 的 setter 会为了保持 worldTopLeft 不变而反向平移
                // transform.localPosition，覆盖掉上面刚写入的 node.X/Y，导致还原位置偏移。
                widget.rawPivot = ToNGUIPivot(node.Pivot);
                widget.depth = node.Depth;
                widget.color = ToUnity(node.Color);
            }
        }
    }
}
