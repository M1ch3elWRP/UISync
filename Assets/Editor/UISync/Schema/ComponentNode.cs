using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MLBB.UISync.Schema
{
    /// <summary>
    /// 高层组件节点（如 Button）。<see cref="ComponentType"/> 决定由哪个
    /// <see cref="Mapper.IComponentMapper"/> 负责分解/组装；Builder 不感知具体组件类型，
    /// 只递归构建 <see cref="UINode.Children"/>（Frame/Image/Text 原始子树）。
    /// <see cref="Props"/> 存组件专属参数（Button：tweenTarget/状态 sprite/状态 color/boxColliderSize）。
    /// </summary>
    public sealed class ComponentNode : UINode
    {
        [JsonProperty("kind")]
        public override UINodeKind Kind { get { return UINodeKind.Component; } }

        /// <summary>组件类型，如 "Button"。MapperRegistry 字典主键。</summary>
        [JsonProperty("componentType")] public string ComponentType;

        /// <summary>变体名，如 "Primary"。</summary>
        [JsonProperty("variant", NullValueHandling = NullValueHandling.Ignore)]
        public string Variant;

        /// <summary>
        /// 组件专属参数。值用 JToken 以承载任意结构（颜色对象、字符串、数值）。
        /// Button 键：tweenTarget/normalSprite/hoverSprite/pressedSprite/disabledSprite/
        /// hoverColor/pressedColor/disabledColor/duration/boxColliderSize。
        /// </summary>
        [JsonProperty("props", NullValueHandling = NullValueHandling.Ignore)]
        public Dictionary<string, JToken> Props;
    }
}
