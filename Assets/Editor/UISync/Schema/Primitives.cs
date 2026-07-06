using System.Collections.Generic;
using Newtonsoft.Json;

namespace MLBB.UISync.Schema
{
    /// <summary>
    /// UI Schema 节点类型枚举。作为 JSON 多态判别字段 <c>kind</c> 的取值，
    /// 也是 <see cref="Builder.IBuilder"/> / <see cref="AdapterFactory"/> 字典分发的主键。
    /// 新增节点类型时只需扩展此枚举并配套新增 Builder，无需改动核心流程。
    /// </summary>
    public enum UINodeKind
    {
        Frame = 0,
        Image = 1,
        Text = 2,
        Component = 3
    }

    /// <summary>
    /// Schema 用的颜色结构（rgba，0..1）。不引用 UnityEngine.Color，保证 Schema
    /// 与 Unity/Figma 双向解耦——这是「Schema 作为唯一数据标准」的前置条件。
    /// </summary>
    public struct SchemaColor
    {
        [JsonProperty("r")] public float R;
        [JsonProperty("g")] public float G;
        [JsonProperty("b")] public float B;
        [JsonProperty("a")] public float A;

        public SchemaColor(float r, float g, float b, float a = 1f)
        {
            R = r; G = g; B = b; A = a;
        }
    }

    /// <summary>Schema 用的二维向量。同上，不依赖 UnityEngine.Vector2。</summary>
    public struct SchemaVec2
    {
        [JsonProperty("x")] public float X;
        [JsonProperty("y")] public float Y;

        public SchemaVec2(float x, float y) { X = x; Y = y; }
    }

    /// <summary>四向边距/边框（left, top, right, bottom）。</summary>
    public struct SchemaEdges
    {
        [JsonProperty("l")] public float L;
        [JsonProperty("t")] public float T;
        [JsonProperty("r")] public float R;
        [JsonProperty("b")] public float B;

        public SchemaEdges(float l, float t, float r, float b)
        {
            L = l; T = t; R = r; B = b;
        }
    }

    /// <summary>
    /// 组件级 Metadata，挂在 ComponentNode 根上，跨 Unity/Figma 双向保留，
    /// 用于回导入时定位与幂等更新。任何环节都不得丢弃。
    /// </summary>
    public class Metadata
    {
        /// <summary>稳定逻辑 ID，如 "Button"（组件类型）或业务命名 "btn_login"。</summary>
        [JsonProperty("componentId")] public string ComponentId;

        /// <summary>变体名，如 "Primary" / "IconOnly"。可空。</summary>
        [JsonProperty("variant", NullValueHandling = NullValueHandling.Ignore)]
        public string Variant;

        /// <summary>Unity 侧来源预制件 asset 路径。Figma 段透传。</summary>
        [JsonProperty("unityPrefab", NullValueHandling = NullValueHandling.Ignore)]
        public string UnityPrefab;

        /// <summary>每实例 GUID（System.Guid），回导入幂等匹配主键。</summary>
        [JsonProperty("guid")] public string Guid;

        /// <summary>诊断用附加信息（如 atlas 资源路径），不影响重建。</summary>
        [JsonProperty("sourceHints", NullValueHandling = NullValueHandling.Ignore)]
        public Dictionary<string, string> SourceHints;

        public Metadata Clone()
        {
            return new Metadata
            {
                ComponentId = ComponentId,
                Variant = Variant,
                UnityPrefab = UnityPrefab,
                Guid = Guid,
                SourceHints = SourceHints == null ? null : new Dictionary<string, string>(SourceHints)
            };
        }
    }
}
