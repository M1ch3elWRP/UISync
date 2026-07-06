using System.IO;
using UnityEditor;
using UnityEngine;
using MLBB.UISync.Exporter;
using MLBB.UISync.Importer;
using MLBB.UISync.Metadata;
using MLBB.UISync.Serializer;

namespace MLBB.UISync.Window
{
    /// <summary>
    /// UI 同步主窗口（菜单 NGUI/Tools/UI Sync）。
    /// 左：导出选中 NGUI button 预制件 → Schema JSON（可复制/存盘）。
    /// 右：粘贴 Schema JSON → 重建为 NGUI 预制件。
    /// 底：Strip Metadata 清理 UISyncMetadata 组件。
    /// </summary>
    public sealed class UISyncWindow : EditorWindow
    {
        private string _json = "";
        private string _lastExportPath = "";
        private Vector2 _leftScroll, _rightScroll;

        [MenuItem("NGUI/Tools/UI Sync/Open Window", priority = 1)]
        public static void Open()
        {
            var w = GetWindow<UISyncWindow>(false, "UI Sync", true);
            w.minSize = new Vector2(720, 420);
        }

        private void OnGUI()
        {
            GUILayout.Label("Unity(NGUI) ↔ UI Schema ↔ Figma 同步（Button MVP）", EditorStyles.boldLabel);

            GUILayout.BeginHorizontal();
            DrawExportPane();
            DrawImportPane();
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            if (GUILayout.Button("Strip Metadata (选中对象)", GUILayout.Width(220)))
            {
                GameObject sel = Selection.activeGameObject;
                if (sel != null) MetadataStore.Strip(sel);
                else Debug.LogWarning("未选中 GameObject");
            }
        }

        private void DrawExportPane()
        {
            GUILayout.BeginVertical("box", GUILayout.Width(350));
            GUILayout.Label("Export (Unity → Schema JSON)", EditorStyles.boldLabel);
            GameObject sel = Selection.activeGameObject;
            string selPath = sel != null ? AssetDatabase.GetAssetPath(sel) : "";
            GUILayout.Label(sel != null
                ? ("选中: " + (string.IsNullOrEmpty(selPath) ? sel.name + " (场景实例)" : selPath))
                : "未选中 GameObject");

            if (GUILayout.Button("Export Selected"))
            {
                if (sel == null) { Debug.LogError("未选中 GameObject"); }
                else
                {
                    string path = string.IsNullOrEmpty(selPath) ? "" : selPath;
                    GameObject src = string.IsNullOrEmpty(path)
                        ? sel
                        : PrefabUtility.LoadPrefabContents(path);
                    try
                    {
                        var comp = UnityExporter.Export(src, string.IsNullOrEmpty(path) ? null : path);
                        _json = JsonSerializer.ToJson(comp);
                        _lastExportPath = path;
                    }
                    catch (System.Exception e) { Debug.LogError("导出失败: " + e); }
                    finally
                    {
                        if (!string.IsNullOrEmpty(path)) PrefabUtility.UnloadPrefabContents(src);
                    }
                }
            }

            if (GUILayout.Button("Copy JSON")) GUIUtility.systemCopyBuffer = _json ?? "";
            if (GUILayout.Button("Save .json..."))
            {
                string p = EditorUtility.SaveFilePanel("Save Schema JSON", "Assets", "button", "json");
                if (!string.IsNullOrEmpty(p)) File.WriteAllText(p, _json ?? "");
            }

            _leftScroll = GUILayout.BeginScrollView(_leftScroll);
            _json = GUILayout.TextArea(_json, GUILayout.ExpandHeight(true));
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }

        private void DrawImportPane()
        {
            GUILayout.BeginVertical("box", GUILayout.ExpandWidth(true));
            GUILayout.Label("Import (Schema JSON → Unity)", EditorStyles.boldLabel);
            if (GUILayout.Button("Paste from Clipboard"))
                _json = GUIUtility.systemCopyBuffer;

            if (GUILayout.Button("Import to New Prefab..."))
            {
                string p = EditorUtility.SaveFilePanel("Save Prefab", "Assets", "Button_imported", "prefab");
                if (!string.IsNullOrEmpty(p))
                {
                    string rel = "Assets" + p.Replace(Application.dataPath, "").Replace('\\', '/');
                    ImportJsonToPrefab(_json, rel);
                }
            }

            _rightScroll = GUILayout.BeginScrollView(_rightScroll);
            _json = GUILayout.TextArea(_json, GUILayout.ExpandHeight(true));
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }

        private static void ImportJsonToPrefab(string json, string prefabPath)
        {
            if (string.IsNullOrEmpty(json)) { Debug.LogError("JSON 为空"); return; }
            var comp = JsonSerializer.FromJson(json);
            var holder = new GameObject("[UISyncImport]");
            try
            {
                GameObject root = UnityImporter.Import(comp, holder);
                root.transform.SetParent(null, false);
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Debug.Log("[UISync] 已导入预制件: " + prefabPath);
            }
            catch (System.Exception e)
            {
                Debug.LogError("导入失败: " + e);
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }
    }
}
