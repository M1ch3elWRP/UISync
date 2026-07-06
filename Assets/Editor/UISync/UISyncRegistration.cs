using UnityEditor;
using MLBB.UISync.Mapper;

namespace MLBB.UISync
{
    /// <summary>
    /// 编辑器加载时注册 Mapper。新增组件只需在此追加一行
    /// ComponentMapperRegistry.Register(...)，不改 Builder/Adapter/Schema。
    /// </summary>
    [InitializeOnLoad]
    internal static class UISyncRegistration
    {
        static UISyncRegistration()
        {
            ComponentMapperRegistry.Register(new ButtonMapper());
            // 兜底：根节点未被任何 Applier.Detect 命中（无 BoxCollider 的复合/容器型预制件）
            // 时落到 Container Mapper，只搬运字段+直接子节点，避免「未注册组件」硬失败。
            ComponentMapperRegistry.Register(new ContainerMapper());
        }
    }
}
