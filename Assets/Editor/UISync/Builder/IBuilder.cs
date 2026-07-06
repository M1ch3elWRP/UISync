using MLBB.UISync.Schema;

namespace MLBB.UISync.Builder
{
    /// <summary>
    /// 节点构建器接口。Builder 对应 UI Schema 的 <see cref="UINodeKind"/>，
    /// 不对应 Unity/Figma Component。由 <see cref="BuilderFactory"/> 按 Kind 字典分发。
    /// </summary>
    public interface IBuilder
    {
        bool CanBuild(UINodeKind kind);

        /// <summary>从 <paramref name="node"/> 创建源侧对象（经 adapter），并递归构建子节点。</summary>
        void Build(UINode node, IBuilderAdapter adapter, BuildCtx ctx);
    }
}
