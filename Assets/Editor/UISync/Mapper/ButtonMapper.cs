using System.Collections.Generic;
using MLBB.UISync.Importer;
using MLBB.UISync.Schema;

namespace MLBB.UISync.Mapper
{
    /// <summary>
    /// Button Mapper（源无关）。Button 在 Schema 层分解为：
    /// ComponentNode(Button) + Props + [ImageNode(background), TextNode(label)]。
    /// 组装仅做字段搬运，不碰任何 NGUI/Figma 类型——源侧 UIButton↔Props 互译在
    /// <c>NGUIButtonApplier</c> / Figma 侧完成。这是「Mapper 只做结构」与「Builder 只识原始节点」的边界。
    /// </summary>
    public sealed class ButtonMapper : IComponentMapper
    {
        public const string Type = "Button";
        public string ComponentType { get { return Type; } }

        public ComponentNode Compose(ComponentSource src)
        {
            var comp = new ComponentNode
            {
                ComponentType = Type,
                Variant = src.Metadata != null ? src.Metadata.Variant : null,
                Props = src.Props,
                Metadata = src.Metadata,
                // 根基础字段
                Name = src.RootName,
                X = src.X, Y = src.Y,
                Width = src.Width, Height = src.Height,
                Pivot = src.Pivot,
                Depth = src.Depth,
                RotationZ = src.RotationZ,
                ScaleX = src.ScaleX, ScaleY = src.ScaleY,
                Color = src.Color,
                Visible = src.Visible,
            };

            // 子原始节点（background/label）→ Children
            var children = new List<UINode>();
            if (src.Children != null)
            {
                for (int i = 0; i < src.Children.Count; i++)
                    children.Add(src.Children[i].Node);
            }
            comp.Children = children.Count > 0 ? children : null;
            return comp;
        }

        public IEnumerable<UINode> Decompose(ComponentNode node)
        {
            if (node.Children == null) yield break;
            for (int i = 0; i < node.Children.Count; i++)
                yield return node.Children[i];
        }
    }
}
