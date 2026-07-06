using Newtonsoft.Json;

namespace MLBB.UISync.Schema
{
    /// <summary>
    /// 文本节点。对应 NGUI UILabel。
    /// 字体以 GUID 引用（<see cref="FontRef"/>），优先 TTF（mTrueTypeFont），次选 NGUI UIFont（mFont）。
    /// Figma 段以 GUID 透传存储，视觉用占位字体——回 Unity 无损。
    /// </summary>
    public sealed class TextNode : UINode
    {
        [JsonProperty("kind")]
        public override UINodeKind Kind { get { return UINodeKind.Text; } }

        /// <summary>显示文本（UILabel.mText）。</summary>
        [JsonProperty("text")] public string Text = "";

        /// <summary>字体 GUID（TTF 优先，否则 UIFont GUID）。</summary>
        [JsonProperty("fontRef", NullValueHandling = NullValueHandling.Ignore)]
        public string FontRef;

        /// <summary>字号（UILabel.mFontSize）。</summary>
        [JsonProperty("fontSize")] public int FontSize = 16;

        /// <summary>字体样式。</summary>
        [JsonProperty("fontStyle")] public SchemaFontStyle FontStyle = SchemaFontStyle.Normal;

        /// <summary>对齐（NGUIText.Alignment 映射）。</summary>
        [JsonProperty("alignment")] public SchemaAlignment Alignment = SchemaAlignment.Left;

        /// <summary>描边/阴影效果类型。</summary>
        [JsonProperty("effectStyle")] public SchemaEffectStyle EffectStyle = SchemaEffectStyle.None;

        /// <summary>效果颜色。</summary>
        [JsonProperty("effectColor")] public SchemaColor EffectColor = new SchemaColor(0f, 0f, 0f, 1f);

        /// <summary>效果偏移（UILabel.mEffectDistance）。</summary>
        [JsonProperty("effectDistance")] public SchemaVec2 EffectDistance;

        /// <summary>溢出处理（UILabel.mOverflow）。</summary>
        [JsonProperty("overflow")] public SchemaOverflow Overflow = SchemaOverflow.ShrinkContent;

        /// <summary>最大行数（0=不限）。</summary>
        [JsonProperty("maxLineCount")] public int MaxLineCount;

        /// <summary>是否启用渐变（UILabel.mApplyGradient）。</summary>
        [JsonProperty("applyGradient")] public bool ApplyGradient;

        /// <summary>渐变顶色。</summary>
        [JsonProperty("gradientTop")] public SchemaColor GradientTop = new SchemaColor(1f, 1f, 1f, 1f);

        /// <summary>渐变底色。</summary>
        [JsonProperty("gradientBottom")] public SchemaColor GradientBottom = new SchemaColor(0f, 0f, 0f, 1f);
    }
}
