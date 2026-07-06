using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace MLBB.UISync.Schema
{
    /// <summary>
    /// UI Schema 节点抽象基类。所有具体节点（Frame/Image/Text/Component）的公共字段。
    /// 不包含任何 Unity API 或 Figma API 类型——Schema 是唯一数据标准，必须两侧通用。
    /// JSON 多态由 <see cref="Serializer.UINodeConverter"/> 按 <see cref="Kind"/> 判别。
    /// </summary>
    public abstract class UINode
    {
        /// <summary>节点类型判别字段，序列化时由各子类固定写出。
        /// 用 StringEnumConverter 写成字符串（"Frame"/"Image"/"Text"/"Component"），
        /// 与 Figma TS 侧 UINodeKind 字符串联合类型对齐；读由 UINodeConverter 兼容字符串与数字。
        /// </summary>
        [JsonProperty("kind")]
        [JsonConverter(typeof(StringEnumConverter))]
        public abstract UINodeKind Kind { get; }

        /// <summary>节点名（对应 Unity GameObject 名 / Figma 节点名），回导入时按名匹配。</summary>
        [JsonProperty("name")] public string Name;

        /// <summary>本地位置 X（Unity transform.localPosition.x）。</summary>
        [JsonProperty("x")] public float X;

        /// <summary>本地位置 Y。</summary>
        [JsonProperty("y")] public float Y;

        /// <summary>宽度（NGUI UIWidget.mWidth，整数像素语义）。</summary>
        [JsonProperty("width")] public int Width;

        /// <summary>高度（NGUI UIWidget.mHeight）。</summary>
        [JsonProperty("height")] public int Height;

        /// <summary>轴心（NGUI UIWidget.mPivot 映射到稳定枚举）。</summary>
        [JsonProperty("pivot")] public SchemaPivot Pivot;

        /// <summary>深度/绘制顺序（NGUI UIWidget.mDepth）。</summary>
        [JsonProperty("depth")] public int Depth;

        /// <summary>Z 轴旋转（度）。NGUI UI 通常仅用 Z 旋转。</summary>
        [JsonProperty("rotationZ")] public float RotationZ;

        /// <summary>X 缩放（transform.localScale.x，通常 1）。</summary>
        [JsonProperty("scaleX")] public float ScaleX = 1f;

        /// <summary>Y 缩放。</summary>
        [JsonProperty("scaleY")] public float ScaleY = 1f;

        /// <summary>顶色/主色（NGUI UIWidget.mColor）。</summary>
        [JsonProperty("color")] public SchemaColor Color = new SchemaColor(1f, 1f, 1f, 1f);

        /// <summary>是否可见（Unity activeSelf / Figma visible）。</summary>
        [JsonProperty("visible")] public bool Visible = true;

        /// <summary>角色标记。空=普通子节点；<see cref="UINodeRole.RootBackground"/>/<see cref="UINodeRole.RootLabel"/>
        /// 表示该 widget 原本挂在 Component 根 GO 上（非独立子节点），回导入时写回根 GO 而非新建子节点，保结构无损。
        /// PrimitiveChild.Role 在 Compose 阶段会被丢弃，故角色必须随 UINode 本身序列化才能跨端保留。</summary>
        [JsonProperty("role", NullValueHandling = NullValueHandling.Ignore)]
        public string Role;

        /// <summary>子节点。Component 节点的 children 为其原始子树（Frame+Image+Text）。</summary>
        [JsonProperty("children", NullValueHandling = NullValueHandling.Ignore)]
        public List<UINode> Children;

        /// <summary>仅 Component 根节点填充；其它节点可空。</summary>
        [JsonProperty("metadata", NullValueHandling = NullValueHandling.Ignore)]
        public Metadata Metadata;
    }

    // ─────────────── 共享枚举（稳定线格式，与 NGUI/Figma 双向映射） ───────────────

    /// <summary>轴心枚举，与 NGUI UIWidget.Pivot 一一对应。</summary>
    public enum SchemaPivot
    {
        TopLeft = 0, Top = 1, TopRight = 2,
        Left = 3, Center = 4, Right = 5,
        BottomLeft = 6, Bottom = 7, BottomRight = 8
    }

    /// <summary>图像填充类型，与 NGUI UIBasicSprite.Type 一一对应；Sliced=九宫格。</summary>
    public enum SchemaSpriteType
    {
        Simple = 0, Sliced = 1, Tiled = 2, Filled = 3, Advanced = 4
    }

    /// <summary>图像翻转，与 NGUI UIBasicSprite.Flip 对应。</summary>
    public enum SchemaFlip
    {
        Nothing = 0, Horizontally = 1, Vertically = 2, Both = 3
    }

    /// <summary>文本对齐，与 NGUIText.Alignment 对应。Automatic 无损保留（NGUI 下按 pivot 决定实际对齐，
    /// Figma 渲染侧据此解析），不再归并到 Left，避免 pivot=Center 的 Automatic 标签在 Figma 变成左对齐。</summary>
    public enum SchemaAlignment
    {
        Left = 0, Center = 1, Right = 2, Justified = 3, Automatic = 4
    }

    /// <summary>字体样式，与 UnityEngine.FontStyle 对应。</summary>
    public enum SchemaFontStyle
    {
        Normal = 0, Bold = 1, Italic = 2, BoldAndItalic = 3
    }

    /// <summary>描边/阴影效果，与 UILabel.Effect 对应（MVP 仅保留常用子集）。</summary>
    public enum SchemaEffectStyle
    {
        None = 0, Shadow = 1, Outline = 2, Outline8 = 3
    }

    /// <summary>文本溢出处理，与 UILabel.Overflow 对应。</summary>
    public enum SchemaOverflow
    {
        ShrinkContent = 0, ClampContent = 1, ResizeFreely = 2, ResizeHeight = 3
    }

    /// <summary>Frame 布局类型（MVP 保留，Button 不强依赖）。</summary>
    public enum SchemaLayout
    {
        None = 0, Horizontal = 1, Vertical = 2, Grid = 3
    }

    /// <summary>UINode.Role 取值常量。避免魔法字符串散落各处。
    /// root-* 角色表示该 widget 原挂在 Component 根 GO 上（如 m_Button_Mid01 的背景 UISprite 在根节点，
    /// 而非独立子节点），回导入时须写回根 GO。</summary>
    public static class UINodeRole
    {
        public const string RootBackground = "root-background";
        public const string RootLabel = "root-label";
    }
}
