using UnityEditor;
using MLBB.UISync.Adapter;
using MLBB.UISync.Builder;

namespace MLBB.UISync.Adapter.NGUI
{
    /// <summary>
    /// 编辑器加载时把 NGUI 侧 Adapter 与组件 Applier 注册到对应工厂。
    /// 集中注册点：新增组件只需在此追加一行 ComponentApplierRegistry.Register(...)，
    /// 不修改 NGUIAdapter/Builder/Schema。
    /// </summary>
    [InitializeOnLoad]
    internal static class NGUIRegistration
    {
        static NGUIRegistration()
        {
            AdapterFactory.Register(TargetPlatform.UnityNGUI, () => new NGUIAdapter());
            ComponentApplierRegistry.Register(new NGUIButtonApplier());
        }
    }
}
