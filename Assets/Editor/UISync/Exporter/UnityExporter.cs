using UnityEngine;
using UnityEditor;
using MLBB.UISync.Adapter;
using MLBB.UISync.Adapter.NGUI;
using MLBB.UISync.Builder;
using MLBB.UISync.Importer;
using MLBB.UISync.Mapper;
using MLBB.UISync.Metadata;
using MLBB.UISync.Schema;
using Schema = MLBB.UISync.Schema;

namespace MLBB.UISync.Exporter
{
    /// <summary>
    /// Unity(NGUI) → Schema：GameObject root → ComponentNode。
    /// 流程：MetadataStore.Read → NGUISourceReader.Read → ComponentMapperRegistry.Compose。
    /// 不直接接触 Figma；产物 ComponentNode 交 JsonSerializer 出 JSON。
    /// </summary>
    public static class UnityExporter
    {
        /// <param name="root">已加载到内存的 NGUI 组件根 GameObject（预制件需先 LoadPrefabContents）。</param>
        /// <param name="unityPrefab">来源预制件 asset 路径（写 metadata 用，可空）。</param>
        public static ComponentNode Export(GameObject root, string unityPrefab = null)
        {
            if (root == null) throw new System.ArgumentNullException("root");

            // 1) 先识别组件类型，构造/读取 metadata
            IComponentApplier applier = ComponentApplierRegistry.Detect(root);
            string componentType = applier != null ? applier.ComponentType : ContainerMapper.Type;

            UISyncMetadata existing = MetadataStore.Read(root);
            string variant = existing != null ? existing.variant : null;
            Schema.Metadata meta = MetadataStore.ReadSchema(root, componentType, variant, unityPrefab);

            // 2) 源读取（含 applier.Read 填 Props）
            var reader = new NGUISourceReader();
            ComponentSource src = reader.Read(root, meta);

            // 3) Mapper 组装为 Schema ComponentNode
            IComponentMapper mapper = ComponentMapperRegistry.Get(src.ComponentType);
            if (mapper == null)
                throw new System.InvalidOperationException("未注册的组件 Mapper: " + src.ComponentType);
            return mapper.Compose(src);
        }
    }
}
