using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityMcpBridge.Editor.Helpers;
using MLBB.UISync.Importer;
using MLBB.UISync.Serializer;
using Schema = MLBB.UISync.Schema;

namespace MLBB.UISync.Mcp
{
    /// <summary>
    /// MCP 工具：从 Schema JSON 重建 NGUI button 预制件。
    /// 参数：json（必填）、prefabPath（必填，目标保存路径，可覆盖或新路径）。
    /// 幂等：通过 metadata.guid 在 Unity 侧重新落回，便于多次同步。
    /// </summary>
    public static class ImportToPrefabTool
    {
        public static object HandleCommand(JObject parameters)
        {
            if (parameters == null)
                return Response.Error("参数为空");

            string json = parameters["json"] != null ? (string)parameters["json"] : null;
            string prefabPath = parameters["prefabPath"] != null ? (string)parameters["prefabPath"] : null;
            if (string.IsNullOrEmpty(json))
                return Response.Error("缺少 json 参数");
            if (string.IsNullOrEmpty(prefabPath))
                return Response.Error("缺少 prefabPath 参数");

            Schema.ComponentNode comp;
            try { comp = JsonSerializer.FromJson(json); }
            catch (System.Exception e) { return Response.Error("JSON 解析失败: " + e.Message); }
            if (comp == null) return Response.Error("反序列化结果为空");

            // 在临时 GO 下构建，再存为预制件
            var holder = new GameObject("[UISyncImport]");
            try
            {
                GameObject root = UnityImporter.Import(comp, holder);
                if (root == null) return Response.Error("Import 产物为空");

                // 把组件根提为顶层再保存为预制件
                root.transform.SetParent(null, false);
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Object.DestroyImmediate(holder);

                return Response.Success("导入成功", new JObject
                {
                    { "prefabPath", prefabPath },
                    { "componentId", comp.ComponentType ?? "" },
                    { "guid", comp.Metadata != null ? comp.Metadata.Guid : "" }
                });
            }
            catch (System.Exception e)
            {
                if (holder != null) Object.DestroyImmediate(holder);
                return Response.Error("导入异常: " + e.Message);
            }
        }
    }
}
