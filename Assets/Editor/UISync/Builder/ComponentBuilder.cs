using MLBB.UISync.Schema;

namespace MLBB.UISync.Builder
{
    /// <summary>
    /// 组件构建器：创建组件根容器 → 写 Metadata → 递归构建原始子树（Frame/Image/Text）。
    /// 不感知「Button」具体语义——组件分解/组装是 <see cref="Mapper.IComponentMapper"/> 的职责。
    /// </summary>
    public sealed class ComponentBuilder : IBuilder
    {
        public bool CanBuild(UINodeKind kind) { return kind == UINodeKind.Component; }

        public void Build(UINode node, IBuilderAdapter adapter, BuildCtx ctx)
        {
            var comp = (ComponentNode)node;
            // 组件根本身是一个容器（Unity GameObject / Figma Frame）
            object root = adapter.CreateContainer(comp, ctx.Parent, ctx);
            BuildCtx childCtx = ctx.WithParent(root).WithComponent(comp);
            // 先构建原始子树；root-* 角色的 widget 写回根 GO 本身（保结构无损），其余作为独立子节点构建。
            // 子 Builder 可经 ctx.Component 读 Props。
            if (comp.Children != null)
            {
                for (int i = 0; i < comp.Children.Count; i++)
                {
                    UINode child = comp.Children[i];
                    if (IsRootWidget(child.Role))
                        adapter.ApplyRootWidget(child, root, childCtx);
                    else
                        BuilderFactory.Get(child.Kind).Build(child, adapter, childCtx);
                }
            }
            // 子节点就位后重建源侧组件（UIButton+BoxCollider...），委托给 Adapter→ApplierRegistry
            adapter.ApplyComponent(root, comp);
            if (comp.Metadata != null)
                adapter.ApplyMetadata(root, comp.Metadata);
        }

        private static bool IsRootWidget(string role)
        {
            return role == UINodeRole.RootBackground || role == UINodeRole.RootLabel;
        }
    }
}
