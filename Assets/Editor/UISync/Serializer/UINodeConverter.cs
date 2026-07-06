using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using MLBB.UISync.Schema;

namespace MLBB.UISync.Serializer
{
    /// <summary>
    /// <see cref="UINode"/> 多态转换器：读取 JSON 中的 <c>kind</c> 字段，分发到具体子类
    /// （FrameNode/ImageNode/TextNode/ComponentNode）。这是「JSON 只在 Serializer 一处解析」
    /// 约束的具体实现——所有 UINode 子树的反序列化都经此。不使用 Newtonsoft 的 <c>$type</c>，
    /// 以 <c>kind</c> 自描述，便于 Figma TS 侧对齐。
    /// </summary>
    internal sealed class UINodeConverter : JsonConverter
    {
        public override bool CanWrite { get { return false; } } // 写走默认路径（各子类 [JsonProperty]）

        public override bool CanConvert(Type objectType)
        {
            return typeof(UINode).IsAssignableFrom(objectType);
        }

        public override object ReadJson(JsonReader reader, Type objectType, object existingValue,
            Newtonsoft.Json.JsonSerializer serializer)
        {
            JObject jo = JObject.Load(reader);
            string kindStr = (string)jo["kind"];
            UINodeKind kind;
            if (!Enum.IsDefined(typeof(UINodeKind), kindStr))
            {
                // 兼容数字 kind
                int n;
                if (int.TryParse(kindStr, out n) && Enum.IsDefined(typeof(UINodeKind), n))
                    kind = (UINodeKind)n;
                else
                    throw new JsonException("未知的 UINode kind: " + (kindStr ?? "(null)"));
            }
            else
            {
                kind = (UINodeKind)Enum.Parse(typeof(UINodeKind), kindStr);
            }

            UINode node;
            switch (kind)
            {
                case UINodeKind.Frame: node = new FrameNode(); break;
                case UINodeKind.Image: node = new ImageNode(); break;
                case UINodeKind.Text: node = new TextNode(); break;
                case UINodeKind.Component: node = new ComponentNode(); break;
                default:
                    throw new JsonException("未处理的 UINodeKind: " + kind);
            }
            // 用 populate 把 jo 的字段填入已实例化的子类（递归经同一 serializer → 同一 converter）
            serializer.Populate(jo.CreateReader(), node);
            return node;
        }

        public override void WriteJson(JsonWriter writer, object value, Newtonsoft.Json.JsonSerializer serializer)
        {
            // CanWrite=false 时 Newtonsoft 走默认序列化，此方法不会被调用。
            throw new NotImplementedException();
        }
    }
}
