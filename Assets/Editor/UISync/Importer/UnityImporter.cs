using UnityEngine;
using MLBB.UISync.Adapter;
using MLBB.UISync.Builder;
using MLBB.UISync.Schema;

namespace MLBB.UISync.Importer
{
    /// <summary>
    /// Schema → Unity(NGUI)：ComponentNode → GameObject 子树。
    /// 流程：AdapterFactory.Create(UnityNGUI) → BuilderFactory.Get(Component).Build → 返回根句柄。
    /// 组件级 UIButton 重建由 ComponentBuilder 在子节点构建后委托 Adapter→Applier 完成。
    /// </summary>
    public static class UnityImporter
    {
        /// <summary>在 <paramref name="destParent"/> 下构建 ComponentNode 子树，返回组件根 GameObject。</summary>
        public static GameObject Import(ComponentNode node, GameObject destParent)
        {
            if (node == null) throw new System.ArgumentNullException("node");
            IBuilderAdapter adapter = AdapterFactory.Create(TargetPlatform.UnityNGUI);
            BuildCtx ctx = BuildCtx.CreateRoot(destParent);
            BuilderFactory.Get(UINodeKind.Component).Build(node, adapter, ctx);
            return adapter.GetRootHandle() as GameObject;
        }
    }
}
