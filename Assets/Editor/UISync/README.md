# UI Sync — Unity(NGUI) ↔ UI Schema ↔ Figma 双向同步（Button MVP）

验证「UI Schema 作为唯一数据标准」的双向同步架构。本阶段只完成 **Button** MVP，
但交付**完整工程骨架**——后续新增控件只增加 Mapper / Applier / Builder，不改核心流程。

```
                          UI Schema (唯一数据标准)
                                /        \
                               /          \
                       Unity Adapter    Figma Adapter
                            |                |
                            ▼                ▼
                     Unity(NGUI)        Figma Nodes
```

所有导入/导出都经过 UI Schema。禁止 Unity↔Figma 直连。

---

## 数据流

### Unity → Schema → JSON → Figma

```
.prefab(UIButton+BoxCollider, UISprite, UILabel)
  └─ UnityExporter  (NGUISourceReader 用 SerializedObject/属性读 → ComponentSource)
       └─ ButtonMapper.Compose → ComponentNode
            └─ JsonSerializer.ToJson → schema.json
                 └─ 粘贴到 Figma 插件 UI
                      └─ code.ts: jsonSerializer.fromJson
                           └─ FigmaExporter → Frame + Rectangle + Text (+ setPluginData)
```

### Figma → Schema → JSON → Unity

```
选中 Frame(含 uisync_meta)
  └─ FigmaImporter.importFromFigma → ComponentNode (读 pluginData 恢复 atlas/font/depth/props)
       └─ jsonSerializer.toJson → schema.json
            └─ 复制到 Unity
                 └─ JsonSerializer.FromJson
                      └─ UnityImporter.Import → NGUIAdapter 建 GameObject+UISprite+UILabel+UIButton+BoxCollider+UISyncMetadata
```

**JSON 只在 `JsonSerializer`（C#）与 `jsonSerializer.ts`（Figma）两处解析**——它们共享同一 wire format（`{ schemaVersion, root }`，`kind` 判别多态）。

---

## 工程结构

### Unity C# 侧 — `Assets/Editor/UISync/`（namespace `MLBB.UISync`，无 asmdef）

| 目录 | 职责 | 关键类 |
|------|------|--------|
| `Schema/` | 独立数据协议（无 Unity/Figma 类型） | `UINode`, `FrameNode`, `ImageNode`, `TextNode`, `ComponentNode`, `Metadata` |
| `Builder/` | 对应 Schema 构建（不识 NGUI/Figma） | `IBuilder`, `Frame/Image/Text/ComponentBuilder`, `BuilderFactory`, `IBuilderAdapter`, `BuildCtx` |
| `Adapter/` | Source↔Schema 原始映射 | `NGUIAdapter`(唯一 NGUI 感知), `NGUISourceReader`, `IComponentApplier`, `NGUIButtonApplier`, `AdapterFactory`, `StubFigmaAdapter` |
| `Importer/` | Source→Schema | `UnityImporter`, `FigmaImporter`, `IComponentSourceReader`, `ComponentSource` |
| `Exporter/` | Schema→Source | `UnityExporter`, `FigmaExporter` |
| `Mapper/` | 高层组件↔原始子树（源无关） | `IComponentMapper`, `ButtonMapper`, `ComponentMapperRegistry` |
| `Serializer/` | Schema↔JSON 唯一入口 | `JsonSerializer`, `UINodeConverter` |
| `Metadata/` | 跨端 Metadata 载体 | `UISyncMetadata`(MonoBehaviour), `MetadataStore` |
| `Window/` | EditorWindow 入口 | `UISyncWindow`（菜单 `NGUI/Tools/UI Sync`） |
| `Mcp/` | MCP 命令入口 | `ExportPrefabTool`, `ImportToPrefabTool` |
| `Tests/` | 闭环自检 | `RoundTripButtonTest`（菜单 `NGUI/Tools/UI Sync/Run Button Round-Trip Test`） |

注册点：`UISyncRegistration`（注册 Mapper）、`NGUIRegistration`（注册 Adapter + Applier），均 `[InitializeOnLoad]`。

### Figma TS 侧 — `Tools/FigmaUISync/`（仓库根，在 `Assets/` 外，避免 Unity 导入 `.ts`）

| 文件 | 职责 |
|------|------|
| `schema.ts` | C# Schema 的 TS 镜像（两侧唯一契约） |
| `serializer/jsonSerializer.ts` | Figma 侧 Schema↔JSON 唯一入口 |
| `builder/Builder.ts` | IBuilder + Frame/Image/Text/ComponentBuilder + BuilderFactory |
| `adapter/FigmaAdapter.ts` | IBuilderAdapter 的 Figma 实现（唯一知道 Figma API 的类） |
| `importer/FigmaImporter.ts` | Figma 选中 → Schema |
| `exporter/FigmaExporter.ts` | Schema → Figma 节点 |
| `code.ts` / `ui.ts` / `ui.html` | 插件主线程 + UI（粘贴/复制 JSON） |
| `manifest.json` | Figma 插件清单 |

构建：`cd Tools/FigmaUISync && npm install && npm run build`（esbuild 打包 `dist/code.js` + `dist/ui.js`）。

---

## 分层职责铁律

- **Builder 只识 Frame/Image/Text**。Builder 对应 UINode，不对应 Unity/Figma 组件，不 `using` NGUI。
- **Adapter 是唯一知道源类型的层**。`NGUIAdapter` 是 Builder/Schema 侧唯一 `using` NGUI 的类；`FigmaAdapter` 唯一用 Figma API。
- **组件语义在 Applier + Mapper 两处**：
  - `IComponentApplier`（源侧）：NGUI 组件（UIButton+BoxCollider）↔ `ComponentNode.Props` 互译。
  - `IComponentMapper`（源无关）：`ComponentSource` → `ComponentNode` 结构组装 + `Decompose`。
- **JSON 只在 Serializer 解析**。Importer/Exporter/MCP 只调 `JsonSerializer.ToJson/FromJson`。
- **工厂分发，无 switch/if-else**：`BuilderFactory`(按 UINodeKind)、`AdapterFactory`(按 TargetPlatform)、`ComponentApplierRegistry`(按 componentType)、`ComponentMapperRegistry`(按 componentType)。

---

## Button MVP 字段映射

| NGUI | Schema |
|------|--------|
| root transform(pos/scale/eulerZ) | ComponentNode X/Y/Scale/RotationZ |
| UIButton BoxCollider.size | Props["boxColliderSize"] |
| UIButton tweenTarget/状态sprite/状态color/duration | Props[...] |
| Background UISprite(atlas/spriteName/type/flip/fillCenter) | ImageNode AtlasRef(GUID)/SpriteName/SpriteType/Flip/FillCenter |
| Background UIWidget(width/height/pivot/depth/color) | ImageNode 基字段 |
| Label UILabel(text/font/size/style/alignment/effect*/overflow/maxLine/gradient) | TextNode |
| Label UIWidget(width/height/pivot/depth/color) | TextNode 基字段 |
| UISyncMetadata(guid/variant/unityPrefab) | Metadata |

Metadata 挂在组件根 GameObject 上（`UISyncMetadata` MonoBehaviour），随预制件序列化、按 GUID 幂等匹配。

---

## 入口

- **EditorWindow**：菜单 `NGUI/Tools/UI Sync`——选中 NGUI button 预制件 → Export 得 JSON（可复制/存盘）；粘贴 JSON → Import to New Prefab。
- **MCP 命令**（注册于 `Assets/Editor/mcp/Tools/CommandRegistry.cs`）：
  - `HandleUISyncExportPrefab { prefabPath | prefabName }` → `{ json, guid, componentId, nodeCount }`
  - `HandleUISyncImportToPrefab { json, prefabPath }` → `{ prefabPath, componentId, guid }`
- **自检**：菜单 `NGUI/Tools/UI Sync/Run Button Round-Trip Test`（用例1 Schema-only 始终可跑；用例2 需 button 预制件）。

---

## 验证

### A. Unity 闭环（MenuItem 自检）
1. 选中 NGUI button 预制件（或自动用 `Assets/UI/Components/Components/BtnTab/m_Button_Tab.prefab`）。
2. Export → ToJson → FromJson → Import 到临时 GO。
3. 断言：root 有 UIButton+BoxCollider；Background 的 UISprite(atlas GUID/spriteName/type/width/height/depth/color) 一致；Label 的 UILabel(text/fontSize/...) 一致；UISyncMetadata.guid 一致；二次导出 JSON 稳定。

### B. Figma 闭环（手动）
1. Unity Export → 复制 JSON。
2. Figma 插件 → 粘贴 → Import → 断言：1 Frame（uisync_meta 含 guid）+ 1 Rectangle（pluginData 含 atlas/spriteName）+ 1 Text。
3. 选 Frame → Export → 复制 JSON → Unity FromJson → ComponentNode 与 A 一致（Metadata.Guid 保留）。

### C. MCP 冒烟
`HandleUISyncExportPrefab` → `HandleUISyncImportToPrefab` 往返，用 `get_prefab_components` MCP 工具复核字段。

---

## 扩展方式（不改核心）

| 需求 | 做法 | 不改 |
|------|------|------|
| 新控件（Input/Dialog/Card/...） | 新增 `IComponentMapper` + `IComponentApplier`，在注册点各加一行 | Builder/Adapter/Schema/Serializer |
| 新节点类型（如 ScrollView） | 新增 `UINodeKind` + Schema 子类 + `IBuilder` + Adapter 原始方法 + 注册 | Importer/Exporter 流程 |
| 新源（uGUI/UIToolkit） | 新增 `IBuilderAdapter` + `IComponentSourceReader` + `AdapterFactory` 注册 | Builder/Schema/Serializer/Mapper |
| 新 wire 字段 | Schema 加字段（`[JsonProperty]`）+ `schemaVersion` bump + TS `schema.ts` 同步 | 流程 |

---

## 已知风险 / MVP 限制

1. **九宫格边框只读**：NGUI 的 border 存于 atlas 资源 `UISpriteData`（非 widget）。导出读入 Schema 保留，**导入不写回 atlas**（避免污染被多 prefab 共享的资源）。后续可加显式确认后写入。
2. **Figma 文件 I/O**：插件主线程沙箱无法读磁盘。MVP 用 UI 粘贴/复制 JSON。后续可加 `localhost` HTTP 桥（manifest 开 `networkAccess`）。
3. **Figma 视觉占位**：Image 用纯色 Rectangle（atlas 不可引用），Font 用 Inter 占位。`atlasRef/spriteName/border/fontRef` 及 NGUI 专属字段(depth/pivot/scale)存 `setPluginData`，回 Unity 无损——**schema 层无损，视觉非 MVP 目标**。
4. **二进制预制件**：全程用 `PrefabUtility.LoadPrefabContents/SaveAsPrefabAsset` + 属性访问，不文本解析。
5. **`UISyncMetadata` 在 Editor 程序集**：编辑器内可用；发布到 player 会被剔除（本工具为编辑器同步用途，可接受）。
6. **NGUI 类型命名空间**：本工程假设 NGUI 类型在全局命名空间（NGUI 3.8.2 默认）。若工程内 NGUI 有命名空间，`NGUIAdapter`/`NGUIFieldIO`/`NGUIButtonApplier`/`NGUISourceReader` 的 `using` 需补齐。

---

## 参考复用（不修改）

- `Assets/Editor/mcp/Tools/GetPrefabComponentsTool.cs`（SerializedObject 字段读取范式）
- `Assets/Editor/mcp/Tools/CommandRegistry.cs` + `Helpers/Response.cs`（MCP 注册与响应信封）
- `Assets/Editor/UIMaker/NGUI/ButtonConverter.cs` / `TextImptr.cs` / `ImageImptr.cs`（NGUI 字段写入参考）
