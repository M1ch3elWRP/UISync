using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using MLBB.UISync.Schema;
using MLBB.UISync.Serializer;

namespace MLBB.UISync.Exporter
{
    /// <summary>
    /// 一键导出选中 NGUI 组件预制件为 Schema JSON，落盘到工程目录。
    /// 菜单：
    /// - NGUI/Tools/UI Sync/Export Selected to JSON —— 每个选中对象各出一个 JSON 文件。
    /// - NGUI/Tools/UI Sync/Export Selected to Aggregated JSON (Multi) —— 多选**同一目录下的 prefab 资产**，
    ///   打进一个聚合 JSON 文件（`{folderName, components:[envelope,...]}`，见 JsonSerializer.ToJsonAggregate），
    ///   供 Figma 插件一次性粘贴导入：按 folderName 分组挂到一个以文件夹名命名的 Frame 下，组内自动横向排列
    ///   （`code.ts` 的 import 消息已支持该聚合格式）。**选中对象不在同一目录（或含非 prefab 资产）时直接
    ///   报错跳过，不导出任何文件**——聚合的语义就是「同一组件系列」，跨目录混选没有对应的 Figma 分组含义。
    ///
    /// 目标对象来源（按选中物自动判断）：
    /// - prefab asset：用 PrefabUtility.LoadPrefabContents 加载二进制预制件，结束 UnloadPrefabContents。
    /// - 场景实例：直接使用（不做 Prefab 假设）。
    ///
    /// 输出：Assets/Editor/UISync/Exports/&lt;对象名&gt;.json 或 Aggregate_*.json。目录不存在则创建。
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

        /// <summary>菜单可用性：选中 GameObject 时才可点。</summary>
        [MenuItem("NGUI/Tools/UI Sync/Export Selected to JSON", true)]
        private static bool ValidateExportSelected()
        {
            return Selection.activeGameObject != null;
        }

        [MenuItem("NGUI/Tools/UI Sync/Export Selected to Aggregated JSON (Multi)")]
        public static void ExportSelectedAggregated()
        {
            GameObject[] selected = Selection.gameObjects;
            if (selected == null || selected.Length == 0)
            {
                Debug.LogError("[UISync] 未选中 GameObject，无法聚合导出。");
                return;
            }

            // 聚合导出只允许同一目录下的 prefab 资产：folderName 会写入聚合 JSON，Figma 侧据此把这批
            // prefab 分组挂到一个以文件夹名命名的 Frame 下。场景实例、或跨目录混选没有对应的分组含义，
            // 直接报错跳过，不落任何文件——避免生成一个语义不明确的聚合产物。
            string folderName;
            if (!TryResolveSharedFolderName(selected, out folderName)) return;

            // Selection.gameObjects 顺序不保证等于 Project 面板存放/名字顺序（取决于点选方式的内部选择集合顺序，
            // Unity 未文档化保证），聚合导出的多个 prefab 在 Figma 侧靠数组顺序横向排列，顺序错乱会很显眼。
            // 按名字自然排序消除这个不确定性，让导出顺序稳定可预期（贴近 Project 面板默认显示顺序）。
            System.Array.Sort(selected, (a, b) => NaturalCompare(a.name, b.name));

            var roots = new List<ComponentNode>();
            var names = new List<string>();
            int fail = 0;
            for (int i = 0; i < selected.Length; i++)
            {
                ComponentNode comp;
                if (TryBuildComponentNode(selected[i], out comp))
                {
                    roots.Add(comp);
                    names.Add(selected[i].name);
                }
                else
                {
                    fail++;
                }
            }

            if (roots.Count == 0)
            {
                Debug.LogError("[UISync] 聚合导出中止：全部选中对象导出失败，无产物。");
                return;
            }

            string json = JsonSerializer.ToJsonAggregate(folderName, roots);
            if (!Directory.Exists(ExportDir)) Directory.CreateDirectory(ExportDir);
            string fileName = "Aggregate_" + SanitizeFileName(folderName) + "_" + roots.Count + "_"
                               + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".json";
            string outPath = ExportDir + "/" + fileName;
            File.WriteAllText(outPath, json);
            AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);

            Debug.Log("[UISync] 聚合导出完成 -> " + outPath
                      + " | folder=" + folderName
                      + " | success=" + roots.Count + " fail=" + fail + " total=" + selected.Length
                      + " | names=" + string.Join(", ", names.ToArray()));
        }

        /// <summary>菜单可用性：选中至少一个 GameObject 时才可点（同目录校验放到点击后报错，菜单本身不做校验）。</summary>
        [MenuItem("NGUI/Tools/UI Sync/Export Selected to Aggregated JSON (Multi)", true)]
        private static bool ValidateExportSelectedAggregated()
        {
            return Selection.gameObjects != null && Selection.gameObjects.Length > 0;
        }

        /// <summary>
        /// 校验选中对象是否全部为同一目录下的 prefab 资产，成功时输出该目录名。
        /// 任一对象不是 prefab 资产、或所在目录不一致，均报错并返回 false（调用方据此中止导出，不落文件）。
        /// </summary>
        private static bool TryResolveSharedFolderName(GameObject[] selected, out string folderName)
        {
            folderName = null;
            string sharedFolder = null;
            for (int i = 0; i < selected.Length; i++)
            {
                string assetPath = AssetDatabase.GetAssetPath(selected[i]);
                if (string.IsNullOrEmpty(assetPath) || !assetPath.EndsWith(".prefab"))
                {
                    Debug.LogError("[UISync] 聚合导出仅支持 prefab 资产，检测到非 prefab 对象 ["
                                   + selected[i].name + "]，已跳过本次导出。请只选中同一目录下的 prefab 资产，"
                                   + "或改用 Export Selected to JSON。");
                    return false;
                }

                string folder = Path.GetDirectoryName(assetPath);
                if (sharedFolder == null)
                {
                    sharedFolder = folder;
                }
                else if (folder != sharedFolder)
                {
                    Debug.LogError("[UISync] 选中的 prefab 不在同一目录下（" + sharedFolder + " vs " + folder
                                   + "），已跳过本次聚合导出。聚合导出要求同级目录，代表同一组件系列。");
                    return false;
                }
            }
            folderName = Path.GetFileName(sharedFolder);
            return true;
        }

        /// <summary>导出单个对象为文件（Export Selected to JSON 菜单用）。</summary>
        private static bool ExportOne(GameObject sel)
        {
            ComponentNode comp;
            if (!TryBuildComponentNode(sel, out comp)) return false;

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

        /// <summary>
        /// 把选中对象读成 Schema ComponentNode（不落盘）。单文件导出和聚合导出共用此逻辑，
        /// 避免 prefab asset 加载/卸载、异常处理各写一遍。
        /// </summary>
        private static bool TryBuildComponentNode(GameObject sel, out ComponentNode comp)
        {
            comp = null;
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

            try
            {
                comp = UnityExporter.Export(src, unityPrefabPath);
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogError("[UISync] 导出失败 [" + sel.name + "]: " + e);
                return false;
            }
            finally
            {
                // LoadPrefabContents 的实例在 Export 完成后即可释放（comp 已是 Schema 纯数据，不引用 GO）。
                if (isPrefabAsset) PrefabUtility.UnloadPrefabContents(src);
            }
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

        /// <summary>
        /// 自然排序比较：数字片段按数值比较（"Mid2" 排在 "Mid10" 前面），其余按序数字符比较。
        /// 贴近 Project 面板默认显示顺序，供聚合导出前稳定排序，消除 Selection.gameObjects 的顺序不确定性。
        /// </summary>
        private static int NaturalCompare(string a, string b)
        {
            if (a == null) a = "";
            if (b == null) b = "";
            int ia = 0, ib = 0;
            while (ia < a.Length && ib < b.Length)
            {
                char ca = a[ia], cb = b[ib];
                if (char.IsDigit(ca) && char.IsDigit(cb))
                {
                    int sa = ia, sb = ib;
                    while (ia < a.Length && char.IsDigit(a[ia])) ia++;
                    while (ib < b.Length && char.IsDigit(b[ib])) ib++;
                    string na = a.Substring(sa, ia - sa).TrimStart('0');
                    string nb = b.Substring(sb, ib - sb).TrimStart('0');
                    if (na.Length == 0) na = "0";
                    if (nb.Length == 0) nb = "0";
                    int cmp = na.Length != nb.Length
                        ? na.Length.CompareTo(nb.Length)
                        : string.CompareOrdinal(na, nb);
                    if (cmp != 0) return cmp;
                }
                else
                {
                    int cmp = ca.CompareTo(cb);
                    if (cmp != 0) return cmp;
                    ia++; ib++;
                }
            }
            return (a.Length - ia).CompareTo(b.Length - ib);
        }
    }
}
