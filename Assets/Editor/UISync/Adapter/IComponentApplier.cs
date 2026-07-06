using System.Collections.Generic;
using UnityEngine;
using Newtonsoft.Json.Linq;
using MLBB.UISync.Schema;

namespace MLBB.UISync.Adapter
{
    /// <summary>
    /// 源侧组件专家接口（NGUI 侧）。负责把 NGUI 组件（如 UIButton）与 ComponentNode.Props
    /// 互译。这是唯一承载「组件类型语义」的源侧扩展点：新增组件（Input/Dialog/Card）
    /// 只需新增一个 IComponentApplier 实现并注册，不改 NGUIAdapter/Builder/Schema。
    /// </summary>
    public interface IComponentApplier
    {
        string ComponentType { get; }

        /// <summary>该 root 是否为本组件类型（如是否挂 UIButton）。</summary>
        bool Detect(GameObject root);

        /// <summary>读：把 NGUI 组件配置读入 <paramref name="props"/>（状态色/sprite/duration/boxCollider...）。</summary>
        void Read(GameObject root, Dictionary<string, JToken> props);

        /// <summary>写：从 <paramref name="compNode"/>.Props 重建 NGUI 组件（UIButton+BoxCollider 等）。
        /// 在子节点已构建后调用，便于按子名/结构定位 tweenTarget。</summary>
        void Apply(GameObject root, ComponentNode compNode);
    }

    /// <summary>
    /// 按 ComponentType 字典分发 <see cref="IComponentApplier"/>。
    /// </summary>
    public static class ComponentApplierRegistry
    {
        private static readonly Dictionary<string, IComponentApplier> _map =
            new Dictionary<string, IComponentApplier>();

        public static void Register(IComponentApplier applier)
        {
            _map[applier.ComponentType] = applier;
        }

        public static IComponentApplier Get(string componentType)
        {
            IComponentApplier a;
            if (componentType == null || !_map.TryGetValue(componentType, out a))
                return null;
            return a;
        }

        /// <summary>遍历已注册 applier，返回第一个 Detect 命中的；用于读方向自动识别组件类型。</summary>
        public static IComponentApplier Detect(GameObject root)
        {
            if (root == null) return null;
            foreach (var kv in _map)
                if (kv.Value.Detect(root))
                    return kv.Value;
            return null;
        }
    }
}
