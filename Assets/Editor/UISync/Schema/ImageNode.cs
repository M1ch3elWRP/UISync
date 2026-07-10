using Newtonsoft.Json;

namespace MLBB.UISync.Schema
{
    /// <summary>
    /// 图像节点。对应 NGUI UISprite。
    /// 注意：九宫格边框 <see cref="Border"/> 在 NGUI 中存于 atlas 资源的 UISpriteData
    /// 而非 widget；MVP 仅在导出时读取保留，导入不写回 atlas（避免污染共享资源）。
    /// </summary>
    public sealed class ImageNode : UINode
    {
        [JsonProperty("kind")]
        public override UINodeKind Kind { get { return UINodeKind.Image; } }

        /// <summary>atlas 资源 GUID（Unity 侧）。Figma 段透传，不解析图集。</summary>
        [JsonProperty("atlasRef", NullValueHandling = NullValueHandling.Ignore)]
        public string AtlasRef;

        /// <summary>atlas 内 sprite 名（UISprite.mSpriteName）。</summary>
        [JsonProperty("spriteName", NullValueHandling = NullValueHandling.Ignore)]
        public string SpriteName;

        /// <summary>
        /// sprite 抠图 PNG 的相对 Assets 路径（Assets/Editor/UISync/Exports/Sprites/&lt;atlasGuid&gt;/&lt;spriteName&gt;.png）。
        /// 由 ExportSpriteSheet 在导出时生成，Figma 段读 bytes 上传为 image fill。
        /// 可空：atlas 不可读或 sprite 不存在时跳过，Figma 退回纯色占位。
        /// </summary>
        [JsonProperty("spritePngPath", NullValueHandling = NullValueHandling.Ignore)]
        public string SpritePngPath;

        /// <summary>
        /// sprite 抠图 PNG 的 base64 数据。Figma 插件沙箱无法读本地磁盘，所以把 bytes 内联进 JSON，
        /// TS 侧 atob → Uint8Array → figma.createImage。可空：仅在路径存在且可读时填充。
        /// 与 spritePngPath 互补：路径用于人肉排查，base64 用于实际渲染。
        /// </summary>
        [JsonProperty("spritePngData", NullValueHandling = NullValueHandling.Ignore)]
        public string SpritePngData;

        /// <summary>sprite 类型（Simple/Sliced/...）。</summary>
        [JsonProperty("spriteType")] public SchemaSpriteType SpriteType = SchemaSpriteType.Simple;

        /// <summary>翻转。</summary>
        [JsonProperty("flip")] public SchemaFlip Flip = SchemaFlip.Nothing;

        /// <summary>九宫格是否填充中心（UISprite.mFillCenter）。</summary>
        [JsonProperty("fillCenter")] public bool FillCenter = true;

        /// <summary>
        /// 九宫格边框（来自 atlas UISpriteData）。MVP 只读：导出读入、导入不写回。
        /// </summary>
        [JsonProperty("border", NullValueHandling = NullValueHandling.Ignore)]
        public SchemaEdges? Border;

        /// <summary>
        /// 镜像类型（项目自定义 UIMirrorSprite.TypeMirror 枚举名，如 "SlicedRightSymmetrical"）。
        /// null/未填=普通 UISprite，非镜像。取值集合见 UIMirrorSprite.MirrorType：
        /// Simple/Quarter/RightSymmetrical/LeftSymmetrical/DownSymmetrical/UpSymmetrical/
        /// SlicedQuarter/SlicedRightSymmetrical/SlicedLeftSymmetrical/SlicedDownSymmetrical/SlicedUpSymmetrical。
        /// 是否九宫格由这个字段是否带 "Sliced" 前缀决定，与 <see cref="SpriteType"/>（UISprite.type）
        /// 是相互独立的两个维度——UIMirrorSprite 的 type 字段常年是 Simple，九宫格与否只看这里。
        /// </summary>
        [JsonProperty("mirrorType", NullValueHandling = NullValueHandling.Ignore)]
        public string MirrorType;

        /// <summary>镜像采样偏移（UIMirrorSprite.ClipOff）。仅镜像模式下有意义，默认 0。</summary>
        [JsonProperty("mirrorClipOff")]
        public int MirrorClipOff;
    }
}
