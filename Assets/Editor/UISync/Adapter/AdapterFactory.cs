using System;
using System.Collections.Generic;
using MLBB.UISync.Builder;
using MLBB.UISync.Schema;

namespace MLBB.UISync.Adapter
{
    /// <summary>
    /// Adapter 工厂：按 <see cref="TargetPlatform"/> 字典分发。
    /// 新增源（uGUI 等）只需扩展枚举 + 注册新 <see cref="IBuilderAdapter"/>，
    /// 不改 Builder/Schema/Serializer——满足「Adapter 可扩展」要求。
    /// </summary>
    public static class AdapterFactory
    {
        private static readonly Dictionary<TargetPlatform, Func<IBuilderAdapter>> _creators =
            new Dictionary<TargetPlatform, Func<IBuilderAdapter>>();

        static AdapterFactory()
        {
            // NGUIAdapter 在 NGUI 侧实现文件中注册（避免此处硬依赖 NGUI 类型，保持本文件纯净）。
            // StubFigmaAdapter 注册以便 Builder 在无 Figma 插件时仍可单测。
            Register(TargetPlatform.Figma, () => new StubFigmaAdapter());
        }

        public static IBuilderAdapter Create(TargetPlatform platform)
        {
            Func<IBuilderAdapter> f;
            if (!_creators.TryGetValue(platform, out f))
                throw new KeyNotFoundException("未注册的 TargetPlatform Adapter: " + platform);
            return f();
        }

        public static void Register(TargetPlatform platform, Func<IBuilderAdapter> creator)
        {
            _creators[platform] = creator;
        }
    }
}
