using MLBB.UISync.Schema;

namespace MLBB.UISync.Builder
{
    /// <summary>Frame 容器构建器：创建容器后递归构建子节点。</summary>
    public sealed class FrameBuilder : IBuilder
    {
        public bool CanBuild(UINodeKind kind) { return kind == UINodeKind.Frame; }

        public void Build(UINode node, IBuilderAdapter adapter, BuildCtx ctx)
        {
            object handle = adapter.CreateContainer(node, ctx.Parent, ctx);
            BuildChildren(node, adapter, ctx.WithParent(handle));
        }

        internal static void BuildChildren(UINode node, IBuilderAdapter adapter, BuildCtx childCtx)
        {
            if (node.Children == null || node.Children.Count == 0)
                return;
            for (int i = 0; i < node.Children.Count; i++)
            {
                UINode child = node.Children[i];
                BuilderFactory.Get(child.Kind).Build(child, adapter, childCtx);
            }
        }
    }
}
