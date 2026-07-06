using MLBB.UISync.Schema;

namespace MLBB.UISync.Importer
{
    /// <summary>
    /// Figma 导入器（C# 侧占位）。Figma 插件导出的 Schema JSON 经此处反序列化为 ComponentNode，
    /// 再由 UnityImporter 重建 NGUI 对象。真实 Figma 端读取在 TS 插件实现。
    /// </summary>
    public static class FigmaImporter
    {
        /// <summary>从 Figma 插件复制出的 Schema JSON 反序列化为 ComponentNode。</summary>
        public static ComponentNode ImportFromJson(string json)
        {
            return Serializer.JsonSerializer.FromJson(json);
        }
    }
}
