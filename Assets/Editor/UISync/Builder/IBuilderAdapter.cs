using MLBB.UISync.Schema;
using Schema = MLBB.UISync.Schema;

namespace MLBB.UISync.Builder
{
    /// <summary>
    /// 目标平台枚举。<see cref="AdapterFactory"/> 字典主键。
    /// 新增源（如 uGUI）只需扩展此枚举 + 注册新 IBuilderAdapter，不改 Builder/Schema。
    /// </summary>
    public enum TargetPlatform
    {
        UnityNGUI = 0,
        Figma = 1
    }

    /// <summary>
    /// 源侧原始创建接口。Builder 不感知目标是 Unity 还是 Figma——每个原始节点
    /// 都委托本接口创建并返回一个不透明句柄（Unity 为 GameObject，Figma 为 BaseNode/id）。
    /// 句柄在 Builder 间仅作为 parent 传递，从不解包。
    /// NGUIAdapter 是 Unity 侧唯一实现（唯一知道 NGUI 类型的类）。
    /// </summary>
    public interface IBuilderAdapter
    {
        /// <summary>创建容器（Frame 或 Component 根），挂到 parentHandle 下，返回新句柄。</summary>
        object CreateContainer(UINode node, object parentHandle, BuildCtx ctx);

        /// <summary>创建图像节点（NGUI UISprite / Figma Rectangle）。</summary>
        object CreateImage(ImageNode node, object parentHandle, BuildCtx ctx);

        /// <summary>创建文本节点（NGUI UILabel / Figma Text）。</summary>
        object CreateText(TextNode node, object parentHandle, BuildCtx ctx);

        /// <summary>
        /// 把带 root-* 角色的 widget（<see cref="UINodeRole.RootBackground"/>/<see cref="UINodeRole.RootLabel"/>）
        /// 写回 Component 根句柄本身，而非新建子节点——用于背景切图/文本原本挂在根 GO 的组件（如 m_Button_Mid01）。
        /// NGUI 侧 get-or-AddComponent 到根 GO 后写字段；Figma 侧可按需落到根节点或占位。
        /// </summary>
        void ApplyRootWidget(UINode node, object rootHandle, BuildCtx ctx);

        /// <summary>把 Metadata 写到组件根句柄上（Unity 挂 UISyncMetadata；Figma setPluginData）。</summary>
        void ApplyMetadata(object rootHandle, Schema.Metadata metadata);

        /// <summary>
        /// 在子节点构建完成后，按 ComponentNode.ComponentType 重建源侧组件
        ///（如 NGUI UIButton+BoxCollider）。委托给源侧 ComponentApplierRegistry，
        /// 使 NGUIAdapter/Builder 不感知具体组件类型。仅对 ComponentNode 调用。
        /// </summary>
        void ApplyComponent(object rootHandle, Schema.ComponentNode compNode);

        /// <summary>本次构建的根句柄（导入回写时由 Importer 取用）。</summary>
        object GetRootHandle();
    }
}
