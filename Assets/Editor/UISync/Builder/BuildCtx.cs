using MLBB.UISync.Schema;

namespace MLBB.UISync.Builder
{
    /// <summary>
    /// 构建上下文：携带当前父句柄、组件根句柄、所属 ComponentNode（供子 Builder 取组件级 Props）。
    /// <see cref="WithParent"/> 返回派生上下文，避免可变状态在递归层间串扰。
    /// </summary>
    public sealed class BuildCtx
    {
        /// <summary>当前层父句柄（null 表示顶层）。</summary>
        public readonly object Parent;

        /// <summary>本次构建的组件根句柄。</summary>
        public readonly object Root;

        /// <summary>当前所属组件节点（子 Builder 可读 Props；非组件构建时为 null）。</summary>
        public readonly ComponentNode Component;

        private BuildCtx(object parent, object root, ComponentNode component)
        {
            Parent = parent;
            Root = root;
            Component = component;
        }

        /// <summary>顶层入口：parent 与 root 均为目标根容器句柄（可空表示全新创建）。</summary>
        public static BuildCtx CreateRoot(object rootHandle)
        {
            return new BuildCtx(rootHandle, rootHandle, null);
        }

        public BuildCtx WithParent(object parent)
        {
            return new BuildCtx(parent, Root, Component);
        }

        public BuildCtx WithComponent(ComponentNode component)
        {
            return new BuildCtx(Parent, Root, component);
        }
    }
}
