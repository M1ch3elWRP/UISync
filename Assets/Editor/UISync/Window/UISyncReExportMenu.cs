using System.IO;
using UnityEditor;
using UnityEngine;
using MLBB.UISync.Exporter;
using MLBB.UISync.Serializer;

namespace MLBB.UISync.Window
{
    /// <summary>
    /// 临时调试菜单：重新导出当前 Project 窗口选中的 prefab 为 Schema JSON + sprite PNG。
    /// 写到 Assets/Editor/UISync/Exports/&lt;prefabName&gt;.json。
    /// 替代 UISyncWindow 里手动点 Export Selected + Save .json 的流程，便于 MCP 触发。
    /// </summary>
    public static class UISyncReExportMenu
    {
        private const string OUTPUT_DIR = "Assets/Editor/UISync/Exports";
        private const string MENU_PATH = "Tools/UISync/Re-Export Selected Prefab";

        [MenuItem(MENU_PATH, priority = 100)]
        public static void ReExportSelected()
        {
            GameObject[] selected = Selection.GetFiltered<GameObject>(SelectionMode.Assets);
            if (selected == null || selected.Length == 0)
            {
                EditorUtility.DisplayDialog("UISync", "请先在 Project 窗口选中 prefab", "OK");
                return;
            }

            // 先把所有选中项的 asset 路径解析成字符串再导出：ReExportAt 内部会调
            // AssetDatabase.ImportAsset(ForceSynchronousImport)，同步重导入(尤其重导入已存在的
            // 旧 .json)会让 selected[] 里其余 UnityEngine.Object 引用失效，下一轮
            // GetAssetPath 返回空串被当成"非 prefab"跳过——这正是"第一个已导出后面就不导出"的成因。
            // 提前固化路径后，循环只依赖字符串，导入副作用不再影响迭代。
            var prefabPaths = new System.Collections.Generic.List<string>(selected.Length);
            for (int i = 0; i < selected.Length; i++)
            {
                prefabPaths.Add(AssetDatabase.GetAssetPath(selected[i]));
            }

            // 逐个覆盖导出；非 prefab 跳过并计数，不因单个非法项中断整批。
            int exported = 0;
            int skipped = 0;
            for (int i = 0; i < prefabPaths.Count; i++)
            {
                string prefabPath = prefabPaths[i];
                if (string.IsNullOrEmpty(prefabPath) || !prefabPath.EndsWith(".prefab"))
                {
                    Debug.LogWarning("[UISync] 跳过非 prefab 选中项: " + prefabPath);
                    skipped++;
                    continue;
                }
                ReExportAt(prefabPath);
                exported++;
            }

            if (exported == 0)
            {
                EditorUtility.DisplayDialog("UISync", "选中项中没有 prefab，未导出任何文件", "OK");
            }
            else
            {
                Debug.Log("[UISync] 批量导出完成: 成功 " + exported + " 个，跳过 " + skipped + " 个");
            }
        }

        /// <summary>
        /// MCP 触发用：直接按 prefab asset 路径重新导出，不依赖 Selection。
        /// </summary>
        public static void ReExportAt(string prefabPath)
        {
            if (string.IsNullOrEmpty(prefabPath) || !prefabPath.EndsWith(".prefab"))
            {
                Debug.LogWarning("[UISync] ReExportAt: 路径不是 prefab: " + prefabPath);
                return;
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
            {
                Debug.LogWarning("[UISync] ReExportAt: prefab 不存在: " + prefabPath);
                return;
            }

            Directory.CreateDirectory(OUTPUT_DIR);
            string prefabName = Path.GetFileNameWithoutExtension(prefabPath);
            string outPath = Path.Combine(OUTPUT_DIR, prefabName + ".json").Replace('\\', '/');

            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var comp = UnityExporter.Export(contents, prefabPath);
                string json = JsonSerializer.ToJson(comp);
                File.WriteAllText(outPath, json);
                AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceSynchronousImport);
                Debug.Log("[UISync] 导出完成: " + outPath);
            }
            catch (System.Exception e)
            {
                Debug.LogError("[UISync] 导出失败: " + e);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        [MenuItem("Tools/UISync/Re-Export m_Button_NameSmall", priority = 101)]
        public static void ReExportButtonNameSmall()
        {
            ReExportAt("Assets/RuledAssets/TempPrefabs/CommonAssets/UI/Prefabs/res_version/m_Button_NameSmall.prefab");
        }

        [MenuItem("Tools/UISync/Re-Export m_Button_Mid01", priority = 102)]
        public static void ReExportButtonMid01()
        {
            ReExportAt("Assets/UI/Components/Components/CommonBtnMid/m_Button_Mid01.prefab");
        }
    }
}
