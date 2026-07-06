using MLBB.UISync.Schema;

namespace MLBB.UISync.Exporter
{
    /// <summary>
    /// Figma 导出器（C# 侧占位）。真实 Figma 侧的 Schema↔Figma 工作在 TS 插件实现
    /// （Tools/FigmaUISync/），C# 与 Figma 之间仅通过 Schema JSON 文本交换。
    /// 此类保留为未来 C# 侧 localhost HTTP 桥接的扩展位（非 MVP）。
    /// </summary>
    public static class FigmaExporter
    {
        /// <summary>把 ComponentNode 序列化为可粘贴到 Figma 插件的 JSON 字符串。</summary>
        public static string ExportToJson(ComponentNode node)
        {
            return Serializer.JsonSerializer.ToJson(node);
        }
    }
}
