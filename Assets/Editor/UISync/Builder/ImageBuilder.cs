using MLBB.UISync.Schema;

namespace MLBB.UISync.Builder
{
    /// <summary>
    /// 图像构建器：委托 adapter 创建 UISprite/Rectangle。
    /// 思路一：挂 UISprite 的 GO 若还有子节点，句柄作为父继续递归构建子树
    /// （Figma 侧由 FigmaAdapter 建带 IMAGE fill 的 Frame 承载子节点）。
    /// </summary>
    public sealed class ImageBuilder : IBuilder
    {
        public bool CanBuild(UINodeKind kind) { return kind == UINodeKind.Image; }

        public void Build(UINode node, IBuilderAdapter adapter, BuildCtx ctx)
        {
            object handle = adapter.CreateImage((ImageNode)node, ctx.Parent, ctx);
            FrameBuilder.BuildChildren(node, adapter, ctx.WithParent(handle));
        }
    }
}
