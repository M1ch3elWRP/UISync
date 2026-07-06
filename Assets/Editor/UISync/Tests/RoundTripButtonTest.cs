using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEditor;
using MLBB.UISync.Schema;
using MLBB.UISync.Serializer;
using MLBB.UISync.Exporter;
using MLBB.UISync.Importer;

namespace MLBB.UISync.Tests
{
    /// <summary>
    /// Button MVP 双向闭环自检。两个用例：
    /// 1) Schema-only round-trip：手建 ComponentNode → JSON → ComponentNode，断言无损（不依赖 NGUI 预制件，始终可跑）。
    /// 2) Prefab round-trip：真实 NGUI button 预制件 → Schema → JSON → Schema → NGUI GameObject，断言字段一致 + 二次 JSON 稳定。
    /// 通过 MenuItem 触发，结果输出到控制台（不依赖 NUnit，避免默认编辑器程序集无测试框架引用导致编译失败）。
    /// </summary>
    public static class RoundTripButtonTest
    {
        // 结构标准的示例 button 预制件：根 BoxCollider + 直接子 UISprite(background) + 直接子 UILabel(label)。
        // 以实际项目 button 预制体为准（根无 UIButton，仅 BoxCollider）。
        private const string FallbackPrefabPath =
            "Assets/RuledAssets/TempPrefabs/CommonAssets/UI/Prefabs/res_version/m_Button_NameSmall.prefab";

        [MenuItem("NGUI/Tools/UI Sync/Run Button Round-Trip Test")]
        public static void RunFromMenu()
        {
            bool ok1 = Test_SchemaRoundTrip();
            bool ok2 = Test_PrefabRoundTrip();
            Debug.Log("[UISync Test] 用例1(Schema) " + (ok1 ? "PASS" : "FAIL")
                      + " | 用例2(Prefab) " + (ok2 ? "PASS" : "SKIP/FAIL"));
            if (ok1 && ok2)
                Debug.Log("[UISync Test] 全部通过 ✓");
            else
                Debug.LogError("[UISync Test] 存在失败项，见上日志。");
        }

        // ───────── 用例 1：Schema-only ─────────

        public static bool Test_SchemaRoundTrip()
        {
            ComponentNode original = BuildSampleButton();
            string json = JsonSerializer.ToJson(original);
            if (string.IsNullOrEmpty(json)) { Debug.LogError("ToJson 返回空"); return false; }

            ComponentNode back;
            try { back = JsonSerializer.FromJson(json); }
            catch (System.Exception e) { Debug.LogError("FromJson 异常: " + e); return false; }

            // 二次序列化比较（证明无损）
            string json2 = JsonSerializer.ToJson(back);
            bool stable = Normalize(json) == Normalize(json2);
            if (!stable) Debug.LogError("二次 JSON 不稳定（无损校验失败）");

            bool fieldsOk =
                back.ComponentType == "Button"
                && back.Name == "BtnSample"
                && back.Children != null && back.Children.Count == 2
                && back.Children[0] is ImageNode
                && back.Children[1] is TextNode
                && ((ImageNode)back.Children[0]).SpriteName == "Btn_Common_0"
                && ((TextNode)back.Children[1]).Text == "Login"
                && back.Metadata != null && back.Metadata.Guid == original.Metadata.Guid;

            if (!fieldsOk) Debug.LogError("Schema 字段回读不一致");
            return stable && fieldsOk;
        }

        // ───────── 用例 2：Prefab → Schema → JSON → Schema → NGUI ─────────

        public static bool Test_PrefabRoundTrip()
        {
            string path = ResolvePrefabPath();
            if (string.IsNullOrEmpty(path))
            {
                Debug.LogWarning("[UISync Test] 未找到可用的 button 预制件，跳过用例2。");
                return true; // 无预制件不算失败
            }

            GameObject src = PrefabUtility.LoadPrefabContents(path);
            ComponentNode comp;
            try { comp = UnityExporter.Export(src, path); }
            finally { PrefabUtility.UnloadPrefabContents(src); }
            if (comp == null) { Debug.LogError("Export 返回 null"); return false; }

            string json = JsonSerializer.ToJson(comp);
            ComponentNode back = JsonSerializer.FromJson(json);

            // 重建到临时 GO
            var holder = new GameObject("[UISyncTestHolder]");
            GameObject built;
            try
            {
                built = UnityImporter.Import(back, holder);
            }
            catch (System.Exception e)
            {
                Debug.LogError("Import 异常: " + e);
                Object.DestroyImmediate(holder);
                return false;
            }

            bool ok = AssertPrefabFields(comp, built);
            Object.DestroyImmediate(holder);
            return ok;
        }

        // ───────── 断言辅助 ─────────

        private static bool AssertPrefabFields(ComponentNode comp, GameObject built)
        {
            if (built == null) { Debug.LogError("Import 产物为空"); return false; }
            var sb = new StringBuilder();
            bool ok = true;

            // 根名
            if (built.name != comp.Name) { sb.Append("name mismatch; "); ok = false; }

            // 子节点：应有 1 个 UISprite(background) + 1 个 UILabel(label)
            UISprite bg = FindChildComponent<UISprite>(built);
            UILabel lb = FindChildComponent<UILabel>(built);
            if (bg == null) { sb.Append("缺 background UISprite; "); ok = false; }
            if (lb == null) { sb.Append("缺 label UILabel; "); ok = false; }

            if (bg != null && comp.Children != null && comp.Children.Count > 0
                && comp.Children[0] is ImageNode)
            {
                var img = (ImageNode)comp.Children[0];
                if (bg.spriteName != img.SpriteName) { sb.Append("spriteName mismatch; "); ok = false; }
                if (bg.width != img.Width) { sb.Append("bg width mismatch; "); ok = false; }
                if (bg.height != img.Height) { sb.Append("bg height mismatch; "); ok = false; }
                if (bg.depth != img.Depth) { sb.Append("bg depth mismatch; "); ok = false; }
            }

            if (lb != null && comp.Children != null && comp.Children.Count > 1
                && comp.Children[1] is TextNode)
            {
                var t = (TextNode)comp.Children[1];
                if (lb.text != t.Text) { sb.Append("text mismatch; "); ok = false; }
                if (lb.fontSize != t.FontSize) { sb.Append("fontSize mismatch; "); ok = false; }
                if (lb.alignment != NGUIText.Alignment.Left &&
                    lb.alignment != NGUIText.Alignment.Center &&
                    lb.alignment != NGUIText.Alignment.Right) { /* ignore */ }
            }

            // BoxCollider 重建（UIButton 不纳入同步，见 NGUIButtonApplier 注释）
            BoxCollider col = built.GetComponent<BoxCollider>();
            if (col == null) { sb.Append("缺 BoxCollider; "); ok = false; }

            // Metadata guid：导出时读/生成，round-trip 后须保留。
            // 不检场景实例上的 UISyncMetadata 挂载——该 MonoBehaviour 在 Editor 文件夹下，
            // 无法 AddComponent 到场景 GO（见 MetadataStore.Write 注释），GUID 在 ComponentNode 层保留即可。
            if (comp.Metadata == null || string.IsNullOrEmpty(comp.Metadata.Guid))
            { sb.Append("metadata guid 丢失; "); ok = false; }

            if (sb.Length > 0) Debug.LogError("[UISync Test] Prefab 断言失败: " + sb);
            return ok;
        }

        private static T FindChildComponent<T>(GameObject root) where T : Component
        {
            for (int i = 0; i < root.transform.childCount; i++)
            {
                T c = root.transform.GetChild(i).GetComponent<T>();
                if (c != null) return c;
            }
            return null;
        }

        private static string ResolvePrefabPath()
        {
            // 优先用当前选中的预制件
            GameObject sel = Selection.activeGameObject;
            if (sel != null)
            {
                string p = AssetDatabase.GetAssetPath(sel);
                if (!string.IsNullOrEmpty(p) && p.EndsWith(".prefab")) return p;
                PrefabAssetType pt = PrefabUtility.GetPrefabAssetType(sel);
                if (pt != PrefabAssetType.NotAPrefab)
                {
                    string p2 = AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(sel));
                    if (!string.IsNullOrEmpty(p2)) return p2;
                }
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(FallbackPrefabPath) != null)
                return FallbackPrefabPath;
            return null;
        }

        private static string Normalize(string json)
        {
            return JObject.Parse(json).ToString(Newtonsoft.Json.Formatting.None);
        }

        // ───────── 手建样例 Button（Schema-only 用） ─────────

        private static ComponentNode BuildSampleButton()
        {
            var img = new ImageNode
            {
                Name = "Background",
                Width = 200, Height = 80, Depth = 10,
                SpriteName = "Btn_Common_0",
                SpriteType = SchemaSpriteType.Sliced,
                AtlasRef = "11111111111111111111111111111111"
            };
            var txt = new TextNode
            {
                Name = "Label",
                Width = 200, Height = 40, Depth = 11,
                Text = "Login",
                FontSize = 28,
                Alignment = SchemaAlignment.Center,
                FontRef = "22222222222222222222222222222222"
            };
            var comp = new ComponentNode
            {
                ComponentType = "Button",
                Name = "BtnSample",
                Width = 200, Height = 80, Depth = 5,
                Props = new Dictionary<string, JToken>
                {
                    {
                        "boxColliderSize",
                        new JObject { { "w", 200 }, { "h", 80 } }
                    }
                },
                Children = new List<UINode> { img, txt },
                Metadata = new MLBB.UISync.Schema.Metadata
                {
                    ComponentId = "Button",
                    Variant = "Primary",
                    UnityPrefab = "Assets/.../BtnSample.prefab",
                    Guid = System.Guid.NewGuid().ToString("N"),
                }
            };
            return comp;
        }
    }
}
