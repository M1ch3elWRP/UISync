using System.IO;
using UnityEditor;
using UnityEngine;
using MLBB.UISync.Schema;
using MLBB.UISync.Serializer;

namespace MLBB.UISync.Exporter
{
    /// <summary>
    /// 一键导出选中 NGUI 组件预制件为 Schema JSON，落盘到工程目录。
    /// 菜单：NGUI/Tools/UI Sync/Export Selected to JSON。
    ///
    /// 目标对象来源（按选中物自动判断）：
    /// - prefab asset：用 PrefabUtility.LoadPrefabContents 加载二进制预制件，结束 UnloadPrefabContents。
    /// - 场景实例：直接使用（不做 Prefab 假设）。
    ///
    /// 输出：Assets/Editor/UISync/Exports/&lt;对象名&gt;.json。目录不存在则创建。
    /// 产物供 Figma 插件粘贴导入（UISync 全流程：Unity→Schema JSON→Figma）。
    /// </summary>
    public static class PrefabJsonExporter
    {
        /// <summary>导出根目录（与工具放一起）。Editor 文件夹下不进 player 包体。</summary>
        private const string ExportDir = "Assets/Editor/UISync/Exports";

        [MenuItem("NGUI/Tools/UI Sync/Export Selected to JSON")]
        public static void ExportSelected()
        {
            // 用 Selection.gameObjects 而非 activeGameObject：多选时 activeGameObject 只返回
            // 一个最高优先级的对象，会导致批量选中时只有第一个被导出。
            GameObject[] selected = Selection.gameObjects;
            if (selected == null || selected.Length == 0)
            {
                Debug.LogError("[UISync] 未选中 GameObject，无法导出。");
                return;
            }

            int ok = 0, fail = 0;
            for (int i = 0; i < selected.Length; i++)
            {
                if (ExportOne(selected[i])) ok++;
                else fail++;
            }
            Debug.Log("[UISync] 批量导出完成: success=" + ok + " fail=" + fail + " total=" + selected.Length);
        }

        private static bool ExportOne(GameObject sel)
        {
            if (sel == null) return false;

            // 判断是 prefab asset 还是场景实例。prefab asset 走 LoadPrefabContents 不污染场景。
            string assetPath = AssetDatabase.GetAssetPath(sel);
            bool isPrefabAsset = !string.IsNullOrEmpty(assetPath) && assetPath.EndsWith(".prefab");

            GameObject src;
            string unityPrefabPath;
            if (isPrefabAsset)
            {
                src = PrefabUtility.LoadPrefabContents(assetPath);
                unityPrefabPath = assetPath;
            }
            else
            {
                src = sel;
                unityPrefabPath = null;
            }

            ComponentNode comp;
            try
            {
                comp = UnityExporter.Export(src, unityPrefabPath);
            }
            catch (System.Exception e)
            {
                Debug.LogError("[UISync] 导出失败 [" + sel.name + "]: " + e);
                if (isPrefabAsset) PrefabUtility.UnloadPrefabContents(src);
                return false;
            }
            finally
            {
                // LoadPrefabContents 的实例在 Export 完成后即可释放（comp 已是 Schema 纯数据，不引用 GO）。
                if (isPrefabAsset) PrefabUtility.UnloadPrefabContents(src);
            }

            string json = JsonSerializer.ToJson(comp);
            if (string.IsNullOrEmpty(json))
            {
                Debug.LogError("[UISync] ToJson 返回空，导出中止 [" + sel.name + "]。");
                return false;
            }

            // 落盘到工程目录：Assets/Editor/UISync/Exports/<对象名>.json
            if (!Directory.Exists(ExportDir)) Directory.CreateDirectory(ExportDir);
            string outPath = ExportDir + "/" + SanitizeFileName(sel.name) + ".json";
            File.WriteAllText(outPath, json);
            AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);

            Debug.Log("[UISync] 已导出 -> " + outPath
                      + " | componentType=" + (comp.ComponentType ?? "(null)")
                      + " | children=" + (comp.Children == null ? 0 : comp.Children.Count)
                      + " | guid=" + (comp.Metadata == null ? "(none)" : comp.Metadata.Guid));
            return true;
        }

        /// <summary>菜单可用性：选中 GameObject 时才可点。</summary>
        [MenuItem("NGUI/Tools/UI Sync/Export Selected to JSON", true)]
        private static bool ValidateExportSelected()
        {
            return Selection.activeGameObject != null;
        }

        /// <summary>把对象名中的非法文件名字符替换为下划线，避免写盘失败。</summary>
        private static string SanitizeFileName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "export";
            char[] invalid = Path.GetInvalidFileNameChars();
            string s = name;
            for (int i = 0; i < invalid.Length; i++)
                s = s.Replace(invalid[i], '_');
            return s;
        }
    }
}
