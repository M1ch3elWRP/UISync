using System.Collections.Generic;
using UnityEngine;
using Newtonsoft.Json.Linq;
using MLBB.UISync.Schema;
using Schema = MLBB.UISync.Schema;

namespace MLBB.UISync.Importer
{
    /// <summary>读方向的一个原始子节点（带角色，如 background/label）。</summary>
    public sealed class PrimitiveChild
    {
        public string Role;     // "background" | "label" | ...
        public UINode Node;     // ImageNode / TextNode / FrameNode
    }

    /// <summary>
    /// 源侧读出的组件原料包：根基础字段 + 组件专属 Props + 角色化子节点 + Metadata。
    /// 由 <see cref="IComponentSourceReader"/> 产出，交给 <see cref="Mapper.IComponentMapper.Compose"/>
    /// 组装为 <see cref="ComponentNode"/>。Mapper 只做结构组装，不碰源类型。
    /// </summary>
    public sealed class ComponentSource
    {
        public string ComponentType;
        public Schema.Metadata Metadata;

        // 根基础字段（与 UINode 基类对齐）
        public string RootName;
        public float X, Y, RotationZ, ScaleX = 1f, ScaleY = 1f;
        public int Width, Height, Depth;
        public SchemaPivot Pivot;
        public SchemaColor Color = new SchemaColor(1f, 1f, 1f, 1f);
        public bool Visible = true;

        /// <summary>组件专属参数（由源侧 IComponentApplier.Read 填充）。</summary>
        public Dictionary<string, JToken> Props = new Dictionary<string, JToken>();

        /// <summary>角色化原始子节点。</summary>
        public List<PrimitiveChild> Children = new List<PrimitiveChild>();
    }

    /// <summary>
    /// 源→Schema 读接口。NGUISourceReader 为 NGUI 侧实现，遍历 GameObject、读字段、
    /// 识别组件类型并产出 ComponentSource。新增源（uGUI）新增实现，不改 Mapper/Builder。
    /// </summary>
    public interface IComponentSourceReader
    {
        /// <summary>从 root GameObject 读出组件原料包。meta 由调用方（Exporter）提供。</summary>
        ComponentSource Read(GameObject root, Schema.Metadata meta);
    }
}
