using Newtonsoft.Json;

namespace MLBB.UISync.Schema
{
    /// <summary>
    /// 容器/分组节点。对应 Unity 空 GameObject 容器或 Figma Frame。
    /// Button MVP 中 Component 根本身即承担容器角色，Frame 主要用于未来嵌套布局。
    /// </summary>
    public sealed class FrameNode : UINode
    {
        [JsonProperty("kind")]
        public override UINodeKind Kind { get { return UINodeKind.Frame; } }

        /// <summary>布局方向（自动/水平/垂直/网格）。</summary>
        [JsonProperty("layout")] public SchemaLayout Layout = SchemaLayout.None;

        /// <summary>内边距。</summary>
        [JsonProperty("padding")] public SchemaEdges Padding;

        /// <summary>水平间距。</summary>
        [JsonProperty("spacingX")] public float SpacingX;

        /// <summary>垂直间距。</summary>
        [JsonProperty("spacingY")] public float SpacingY;
    }
}
