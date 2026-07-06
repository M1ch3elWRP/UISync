using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityMcpBridge.Editor.Helpers;
using MLBB.UISync.Exporter;
using MLBB.UISync.Serializer;
using Schema = MLBB.UISync.Schema;

namespace MLBB.UISync.Mcp
{
    /// <summary>
    /// MCP 工具：导出 NGUI button 预制件为 Schema JSON。
    /// 参数：prefabPath | prefabName（二选一）。返回 { json, guid, componentId }。
    /// 镜像 mcp 工具 HandleCommand + Response 信封约定。
    /// </summary>
    public static class ExportPrefabTool
    {
        public static object HandleCommand(JObject parameters)
        {
            if (parameters == null)
                return Response.Error("参数为空");

            string prefabPath = parameters["prefabPath"] != null
                ? (string)parameters["prefabPath"] : null;
            string prefabName = parameters["prefabName"] != null
                ? (string)parameters["prefabName"] : null;

            if (string.IsNullOrEmpty(prefabPath) && !string.IsNullOrEmpty(prefabName))
            {
                string[] guids = AssetDatabase.FindAssets(prefabName + " t:Prefab");
                if (guids == null || guids.Length == 0)
                    return Response.Error("未找到预制件: " + prefabName);
                prefabPath = AssetDatabase.GUIDToAssetPath(guids[0]);
            }
            if (string.IsNullOrEmpty(prefabPath))
                return Response.Error("缺少 prefabPath / prefabName 参数");

            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
                return Response.Error("路径不是有效预制件: " + prefabPath);

            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var comp = UnityExporter.Export(contents, prefabPath);
                string json = JsonSerializer.ToJson(comp);
                return Response.Success("导出成功", new JObject
                {
                    { "json", json },
                    { "guid", comp.Metadata != null ? comp.Metadata.Guid : "" },
                    { "componentId", comp.ComponentType ?? "" },
                    { "nodeCount", CountNodes(comp) }
                });
            }
            catch (System.Exception e)
            {
                return Response.Error("导出异常: " + e.Message);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static int CountNodes(Schema.ComponentNode root)
        {
            int n = 1;
            if (root.Children != null)
                for (int i = 0; i < root.Children.Count; i++)
                    n += CountUINode(root.Children[i]);
            return n;
        }

        private static int CountUINode(Schema.UINode node)
        {
            int n = 1;
            if (node.Children != null)
                for (int i = 0; i < node.Children.Count; i++)
                    n += CountUINode(node.Children[i]);
            return n;
        }
    }
}
