using MLBB.UISync.Schema;

namespace MLBB.UISync.Builder
{
    /// <summary>
    /// 文本构建器：委托 adapter 创建 UILabel/Figma Text。
    /// 思路一：挂 UILabel 的 GO 若还有子节点，句柄作为父继续递归构建子树。
    /// </summary>
    public sealed class TextBuilder : IBuilder
    {
        public bool CanBuild(UINodeKind kind) { return kind == UINodeKind.Text; }

        public void Build(UINode node, IBuilderAdapter adapter, BuildCtx ctx)
        {
            object handle = adapter.CreateText((TextNode)node, ctx.Parent, ctx);
            FrameBuilder.BuildChildren(node, adapter, ctx.WithParent(handle));
        }
    }
}
