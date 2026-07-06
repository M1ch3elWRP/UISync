using System.Collections.Generic;
using MLBB.UISync.Schema;

namespace MLBB.UISync.Builder
{
    /// <summary>
    /// 集中按 <see cref="UINodeKind"/> 分发 Builder。新增节点类型只需在此字典注册，
    /// 不修改 Importer/Exporter/Adapter——满足「Builder 可扩展」要求。
    /// </summary>
    public static class BuilderFactory
    {
        private static readonly Dictionary<UINodeKind, IBuilder> _builders =
            new Dictionary<UINodeKind, IBuilder>
        {
            { UINodeKind.Frame, new FrameBuilder() },
            { UINodeKind.Image, new ImageBuilder() },
            { UINodeKind.Text, new TextBuilder() },
            { UINodeKind.Component, new ComponentBuilder() },
        };

        public static IBuilder Get(UINodeKind kind)
        {
            IBuilder b;
            if (!_builders.TryGetValue(kind, out b))
                throw new KeyNotFoundException("未注册的 UINodeKind Builder: " + kind);
            return b;
        }

        /// <summary>扩展点：运行时注册新 Builder（如插件式节点）。</summary>
        public static void Register(UINodeKind kind, IBuilder builder)
        {
            _builders[kind] = builder;
        }
    }
}
