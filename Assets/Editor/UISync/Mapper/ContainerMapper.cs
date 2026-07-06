using System.Collections.Generic;
using MLBB.UISync.Importer;
using MLBB.UISync.Schema;

namespace MLBB.UISync.Mapper
{
    /// <summary>
    /// 通用容器 Mapper（源无关，兜底）。当根节点未被任何 IComponentApplier.Detect 命中
    /// （例如根无 BoxCollider 的复合/容器型预制件），导出方向落到本 Mapper：
    /// 只把根字段 + 直接子原始节点搬运成 ComponentNode(Container)，不写任何组件 Props。
    /// 目的：让任意预制件都能导出，不因「未识别组件」而硬失败。
    /// 回程导入时 NGUIAdapter.ApplyComponent 查不到 "Container" applier 会安全跳过（仅警告）。
    /// </summary>
    public sealed class ContainerMapper : IComponentMapper
    {
        public const string Type = "Container";
        public string ComponentType { get { return Type; } }

        public ComponentNode Compose(ComponentSource src)
        {
            var comp = new ComponentNode
            {
                ComponentType = Type,
                Variant = src.Metadata != null ? src.Metadata.Variant : null,
                Props = src.Props,
                Metadata = src.Metadata,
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
