using UnityEngine;

namespace MLBB.UISync.Metadata
{
    /// <summary>
    /// 组件级同步元数据，挂在 Component 根 GameObject 上。
    /// 随预制件二进制序列化、改名/移动不丢失，按 <see cref="guid"/> 在回导入时幂等匹配。
    /// 子节点不挂此组件（保持预制件干净），子角色按结构（Background/Label）解析。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UISyncMetadata : MonoBehaviour
    {
        /// <summary>组件类型，如 "Button"。</summary>
        public string componentId;

        /// <summary>变体名（可空）。</summary>
        public string variant;

        /// <summary>来源预制件 asset 路径。</summary>
        public string unityPrefab;

        /// <summary>每实例 GUID（System.Guid），回导入幂等匹配主键。</summary>
        public string guid;
    }
}
