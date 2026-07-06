---
name: ui-sync
description: |
  扩展或修改 Unity(NGUI) ↔ UI Schema ↔ Figma 双向同步工具（位于 Assets/Editor/UISync/ 与 Tools/FigmaUISync/）时使用。
  覆盖场景：新增同步组件（Input/Dialog/Card/ScrollView 等高层控件）、新增 Schema 节点类型、
  新增源端 Adapter（uGUI/UIToolkit）、修改 Schema wire format、排查 round-trip 字段丢失、
  调整 NGUI 字段映射、扩展 Figma 插件。用户提到「UISync」「UI 同步」「Schema↔Figma」
  「给同步工具加控件」「按钮双向同步」「Unity Figma 同步」时启用——即使未点名 ui-sync。
  这是 instruction-type 技能：按本文与 references/ 指令执行，不调用外部脚本。
---

# UI Sync 工具扩展指南

Unity(NGUI) ↔ UI Schema ↔ Figma 双向同步工具。Schema 是唯一数据标准，所有流向经 Schema(JSON)。
本阶段 MVP = Button，但骨架完整——**扩展时不改核心流程，只加 Builder/Adapter/Mapper/Applier**。

> Button 识别以实际项目 button 预制体为准：根节点 `BoxCollider` + 名字前缀 `m_Button`/`Button`，**不依赖 UIButton**（识别信号与 UIButton 是否存在无关）。`NGUIButtonApplier` 同步 `BoxCollider.size`（含 z 维度 `d`）+ `UIButton`（`hoverColor`/`pressedColor`/`disabledColor`/`duration`/`hoverSprite`/`pressedSprite`/`disabledSprite`/`pixelSnap`/`dragHighlight`）+ `UIButtonScale`（`scaleHover`/`scalePressed`/`scaleDuration`），组件缺失则按需 `AddComponent`。`tweenTarget`（UIButton 为 GameObject、UIButtonScale 为 Transform）**不纳入 Props**——两者在 Awake/Start 对 null tweenTarget 均自解析为自身，仅支持 tweenTarget 指向按钮自身根节点的场景。详见 references/field-mapping.md。

> **根挂载 widget（root-* 角色）**：部分 button（如 `m_Button_Mid01`）的背景 `UISprite`/文本 `UILabel` **直接挂在组件根 GO 上**（与 BoxCollider/UIButton 同级），而非子节点。`NGUISourceReader` 除遍历直接子外，还读根 GO 自身的 `UISprite`/`UILabel`，标 `UINode.Role`（`UINodeRole.RootBackground`="root-background" / `RootLabel`="root-label"）随子树导出。回程 `ComponentBuilder` 见 root-* 角色调 `adapter.ApplyRootWidget` 把 widget 写回根 GO 本身（get-or-AddComponent，不新建子节点），保结构无损。**没有此机制则根挂载背景不导出（无切图）**——这是 `m_Button_Mid01 无切图` 的根因与修复。详见 references/field-mapping.md 坑点10。

工具位置：
- Unity C#：`Assets/Editor/UISync/`（namespace `MLBB.UISync`，无 asmdef）
- Figma TS：`Tools/FigmaUISync/`（在 `Assets/` 外，避免 Unity 导入 .ts）
- 入口：菜单 `NGUI/Tools/UI Sync`；MCP `HandleUISyncExportPrefab`/`HandleUISyncImportToPrefab`（注册于 `Assets/Editor/mcp/Tools/CommandRegistry.cs`）
- 自检：菜单 `NGUI/Tools/UI Sync/Run Button Round-Trip Test`

## 不可破坏的架构铁律

1. **Schema 唯一数据标准**。禁止 Unity↔Figma 直连；所有导入/导出经 Schema(JSON)。
2. **JSON 只在 Serializer 解析**。C# `Serializer/JsonSerializer` + TS `serializer/jsonSerializer.ts`，别处不准 `JsonConvert`/`JSON.parse` Schema。
3. **Builder 只识 Frame/Image/Text**。Builder 对应 `UINode`，不 `using` NGUI/Figma API。
4. **Adapter 是唯一知道源类型的层**。`NGUIAdapter` 是 Builder/Schema 侧唯一 `using` NGUI 的类；`FigmaAdapter` 唯一用 Figma API。
5. **组件语义分两层**：`IComponentApplier`（源侧：NGUI 组件↔Props 互译）+ `IComponentMapper`（源无关：ComponentSource→ComponentNode 组装）。
6. **工厂分发，无 switch/if-else**：`BuilderFactory`(UINodeKind) / `AdapterFactory`(TargetPlatform) / `ComponentApplierRegistry`(componentType) / `ComponentMapperRegistry`(componentType)。
7. **Metadata 跨端保留**：`UISyncMetadata`(MonoBehaviour) 挂组件根，按 GUID 幂等匹配，任何环节不得丢弃。注意 `UISyncMetadata` 在 Editor 文件夹下，无法 AddComponent 到场景/预制件实例 GO——GUID 在 `ComponentNode.Metadata` 层保留即可（场景实例挂载降级跳过，详见 references/field-mapping.md 坑点7）。

违反任一铁律 = 任务失败。先读 `references/architecture.md` 理解为什么。

## 文件地图

| 目录 | 职责 |
|------|------|
| `Schema/` | UINode/FrameNode/ImageNode/TextNode/ComponentNode/Metadata（零 Unity/Figma 依赖）；`UINode.Role` + `UINodeRole`（root-background/root-label 常量） |
| `Builder/` | IBuilder + 各 Builder + BuilderFactory + IBuilderAdapter（含 `ApplyRootWidget`）+ BuildCtx；`ComponentBuilder` 按 Role 分发：root-* 走 `ApplyRootWidget`，其余走 `BuilderFactory.Get(Kind).Build` |
| `Adapter/` | NGUIAdapter（`ApplyRootWidget` get-or-AddComponent 写回根 GO）/NGUISourceReader（读直接子 + 根自身 widget 并标 Role）/NGUIButtonApplier/NGUIFieldIO + IComponentApplier + AdapterFactory + StubFigmaAdapter（`ApplyRootWidget` 记为子 StubNode） |
| `Adapter/NGUI/` | 唯一 NGUI 感知层（子命名空间 `MLBB.UISync.Adapter.NGUI`，需 `using MLBB.UISync.Adapter;`） |
| `Importer/` | UnityImporter/FigmaImporter + IComponentSourceReader + ComponentSource |
| `Exporter/` | UnityExporter/FigmaExporter + **ExportSpriteSheet**（**优先复制图集源文件夹里的原始切图** `{spriteName}.png`，找不到才从打包 atlas 抠图兜底；产物 base64 内联进 JSON） |
| `Mapper/` | IComponentMapper + ButtonMapper + **ContainerMapper**（兜底，源无关）+ ComponentMapperRegistry |
| `Serializer/` | JsonSerializer + UINodeConverter（kind 判别多态） |
| `Metadata/` | UISyncMetadata + MetadataStore |
| `Window/` / `Mcp/` / `Tests/` | 入口与自检；`Window/UISyncReExportMenu` 提供菜单 `Tools/UISync/Re-Export Selected Prefab` 及 MCP 触发入口 `ReExportAt(prefabPath)` |
| `Tools/FigmaUISync/` | schema.ts/jsonSerializer.ts/builder/adapter/importer/exporter/code.ts/ui.* |

注册点（`[InitializeOnLoad]`）：`UISyncRegistration`（注册 Mapper：`ButtonMapper` + 兜底 `ContainerMapper`）、`NGUIRegistration`（注册 Adapter + Applier）。

> **Container 兜底**：根节点未被任何 `IComponentApplier.Detect` 命中时（无 `BoxCollider` 的复合/容器型预制件，如 `m_Button_DropdownList01`/`TabListV`），`UnityExporter`/`NGUISourceReader` 把 `ComponentType` 落到 `ContainerMapper.Type`（`"Container"`），搬运根字段 + Metadata + 子树，避免「未注册组件 Mapper」硬失败。回程导入时 `NGUIAdapter.ApplyComponent` 查不到 `"Container"` applier 会安全跳过（仅 warning），round-trip 不需要 Container applier。`NGUISourceReader` 已按**思路一递归整棵子树**（见下方「递归子树读取」），Container 亦得完整子树，不再稀疏 `children=0`。

> **递归子树读取（思路一）**：`NGUISourceReader.ReadNode(GameObject)` 递归读整棵子树——挂 `UISprite`→ImageNode / 挂 `UILabel`→TextNode / 无 widget→FrameNode，每个 GO 的直接子 GO 递归填入 `UINode.Children`，与 Unity 层级 1:1。**任意 Kind 均可带子节点**，无需新增 UINodeKind、`SCHEMA_VERSION` 保持 1（纯新增未改语义）。关键分流——**挂 UISprite 又有子节点的中间层 GO**：`FigmaAdapter.createImage` 检测 `node.children` 非空时改建 **Frame-with-IMAGE-fill**（`clipsContent=false`）而非 Rectangle（Rectangle 不能 `appendChild`），回程 `FigmaImporter.readNode` 把「带 `uisync_image` pluginData 的 FRAME」也识别为 ImageNode 并递归。**Text 双端不对称**：C# `TextBuilder` 递归（Unity UILabel GO 可挂子 GO）；TS `TextBuilder` 不递归——Figma Text 是叶子，故 **text-with-children 在 Figma 侧不渲染**（已知边界，Schema 层仍无损保留）。详见 references/field-mapping.md 坑点11、architecture.md、figma-plugin.md。

## 扩展场景（按需读对应 reference）

- **新增同步组件**（Input/Dialog/Card/...）→ 读 `references/extension-guide.md` 的「新组件」清单。核心：加 `IComponentMapper` + `IComponentApplier`，两个注册点各加一行，**不改 Builder/Schema/Serializer**。
- **新增 Schema 节点类型**（如 ScrollView）→ `references/extension-guide.md` 的「新节点类型」。加 `UINodeKind` 枚举 + Schema 子类 + `IBuilder` + Adapter 原始方法 + `UINodeConverter.ReadJson` 分支 + TS `schema.ts`/`Builder.ts` 同步。
- **新增源端**（uGUI/UIToolkit）→ `references/extension-guide.md` 的「新源」。加 `IBuilderAdapter` + `IComponentSourceReader` + `AdapterFactory` 注册。
- **改 wire format**（加字段/改语义）→ `references/architecture.md` 的「Schema 版本」节，`schemaVersion` bump，C# 与 TS 同步。
- **NGUI 字段映射/排错** → `references/field-mapping.md`（含 UISprite/UILabel/UIButton 字段名、枚举映射、9-slice 边框在 atlas 的坑、二进制预制件走 PrefabUtility）。
- **Figma 插件** → `references/figma-plugin.md`（结构、构建 `npm run build`、sandbox 限制、pluginData 无损策略）。

## 完成标准（DONE）

- Unity 编辑器编译**无 Error**（NGUI 类型若在工程内有命名空间，`Adapter/NGUI/*` 需补 `using`）。
- 菜单 `Run Button Round-Trip Test`：用例1（Schema-only）PASS；若涉及预制件，用例2 PASS。
- 新增组件后，Schema↔JSON↔Figma 三段至少 schema 层无损（视觉占位可接受，见 `references/figma-plugin.md`）。
- 未破坏任一铁律；未读/改 `Assets/Scripts/MobaPlugin/`（禁区）。

## 决策优先级

1. 本 SKILL.md + references/
2. 工具现有实现（`Assets/Editor/UISync/`、`Tools/FigmaUISync/`）与 README `Assets/Editor/UISync/README.md`
3. `.claude/rules/`（C# 公共规范、NGUI 约束）
4. 以上无结论 → 向用户提问（NEEDS_CONTEXT）

## 反模式

- 在 Importer/Exporter/MCP 里直接 `JsonConvert`/`JSON.parse` Schema。
- 在 Builder 里 `using` NGUI 或 Figma API。
- 用 switch/if-else 按 componentType 分发（必须走 Registry）。
- 新增组件时改 Schema/Builder/Serializer 核心文件。
- 把 9-slice 边框写回 atlas 资源（污染共享资源，MVP 只读）。
- 在 `Assets/` 下放 `.ts`（会被 Unity 尝试导入）。
