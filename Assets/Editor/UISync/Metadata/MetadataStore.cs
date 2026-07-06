using System;
using UnityEditor;
using UnityEngine;
using Schema = MLBB.UISync.Schema;

namespace MLBB.UISync.Metadata
{
    /// <summary>
    /// 在 GameObject 组件根上读写 <see cref="UISyncMetadata"/>。
    /// 写预制件资产时使用 <see cref="PrefabUtility.LoadPrefabContents"/> + <see cref="PrefabUtility.SaveAsPrefabAsset"/>，
    /// 避免散落 AddComponent 损坏资产（镜像 mcp 工具的安全写法）。
    /// 导出时若缺失则 Ensure 新 GUID，保证回导入可幂等匹配。
    /// </summary>
    public static class MetadataStore
    {
        /// <summary>读取根上的 metadata；缺失返回 null。</summary>
        public static UISyncMetadata Read(GameObject root)
        {
            if (root == null) return null;
            return root.GetComponent<UISyncMetadata>();
        }

        /// <summary>读取为 Schema Metadata；缺失则用 componentId 生成新 guid。</summary>
        public static Schema.Metadata ReadSchema(GameObject root, string componentId, string variant, string unityPrefab)
        {
            UISyncMetadata m = Read(root);
            if (m == null)
            {
                return new Schema.Metadata
                {
                    ComponentId = componentId,
                    Variant = variant,
                    UnityPrefab = unityPrefab,
                    Guid = System.Guid.NewGuid().ToString("N"),
                };
            }
            return new Schema.Metadata
            {
                ComponentId = string.IsNullOrEmpty(m.componentId) ? componentId : m.componentId,
                Variant = string.IsNullOrEmpty(m.variant) ? variant : m.variant,
                UnityPrefab = string.IsNullOrEmpty(m.unityPrefab) ? unityPrefab : m.unityPrefab,
                Guid = m.guid,
            };
        }

        /// <summary>把 Schema Metadata 写到根 GameObject（运行时/场景实例）。</summary>
        public static void Write(GameObject root, Schema.Metadata meta)
        {
            if (root == null || meta == null) return;
            UISyncMetadata m = root.GetComponent<UISyncMetadata>();
            if (m == null)
            {
                // UISyncMetadata 位于 Editor 文件夹下，Unity 不允许把 Editor 程序集的 MonoBehaviour
                // AddComponent 到场景/预制件实例 GO（Undo.AddComponent 返回 null）。此处为编辑器同步工具，
                // 场景临时实例无需持久化 metadata（GUID 已随 ComponentNode.Metadata 跨端保留，见铁律7）。
                // 预制件资产写入走 WriteToPrefabAsset（用 PrefabUtility.LoadPrefabContents，可正常挂载）。
                m = Undo.AddComponent<UISyncMetadata>(root);
                if (m == null)
                {
                    Debug.LogWarning("[UISync] UISyncMetadata 为 Editor 脚本，无法挂到场景实例 " + root.name + "，跳过 metadata 写入。");
                    return;
                }
            }
            m.componentId = meta.ComponentId;
            m.variant = meta.Variant;
            m.unityPrefab = meta.UnityPrefab;
            m.guid = meta.Guid;
            EditorUtility.SetDirty(m);
        }

        /// <summary>移除根上的 metadata 组件（菜单 "Strip Metadata" 用）。</summary>
        public static void Strip(GameObject root)
        {
            if (root == null) return;
            UISyncMetadata m = root.GetComponent<UISyncMetadata>();
            if (m != null) Undo.DestroyObjectImmediate(m);
        }

        // ───────── 预制件资产安全写入 ─────────

        /// <summary>把 metadata 写到预制件资产（不污染场景）。返回更新后的 Schema Metadata。</summary>
        public static Schema.Metadata WriteToPrefabAsset(string prefabPath, Schema.Metadata meta)
        {
            if (string.IsNullOrEmpty(prefabPath)) throw new ArgumentException("prefabPath 为空", "prefabPath");
            if (meta == null) throw new ArgumentNullException("meta");

            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                Write(contents, meta);
                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
            return meta;
        }
    }
}
