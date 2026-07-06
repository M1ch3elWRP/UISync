using System.Collections.Generic;
using MLBB.UISync.Importer;
using MLBB.UISync.Schema;

namespace MLBB.UISync.Mapper
{
    /// <summary>
    /// 高层组件 Mapper 接口（源无关）。把 <see cref="ComponentSource"/>（源侧读出的原料包）
    /// 组装为 <see cref="ComponentNode"/>，并提供反向分解（供 Builder 递归构建子树）。
    /// 新增组件（Input/Dialog/Card）新增 IComponentMapper 实现并注册，不改 Builder/Adapter。
    /// </summary>
    public interface IComponentMapper
    {
        string ComponentType { get; }

        /// <summary>源原料包 → Schema ComponentNode。</summary>
        ComponentNode Compose(ComponentSource source);

        /// <summary>ComponentNode → 原始子节点（供 Builder 递归构建）。默认返回 c.Children。</summary>
        IEnumerable<UINode> Decompose(ComponentNode node);
    }

    /// <summary>按 ComponentType 字典分发 Mapper。</summary>
    public static class ComponentMapperRegistry
    {
        private static readonly Dictionary<string, IComponentMapper> _map =
            new Dictionary<string, IComponentMapper>();

        public static void Register(IComponentMapper mapper)
        {
            _map[mapper.ComponentType] = mapper;
        }

        public static IComponentMapper Get(string componentType)
        {
            IComponentMapper m;
            if (componentType == null || !_map.TryGetValue(componentType, out m))
                return null;
            return m;
        }
    }
}
