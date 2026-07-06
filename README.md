# UISync

**Unity NGUI ↔ Figma 双向同步工具** —— 让 Unity 里的 NGUI 按钮/控件和 Figma 设计稿互导，schema 层无损、可批量、可脚本化触发。

```
   .prefab (NGUI)  ◄──────────►  Figma Frame
          ▲                           ▲
          │                           │
          └──── UI Schema (JSON) ─────┘
                 唯一数据标准
```

Unity 和 Figma 不直接通信，所有数据都走 Schema JSON：Unity 导出 → JSON → Figma 粘贴导入；Figma 选中导出 → JSON → Unity 导入回预制件。

---

## 它能做什么

- **Unity → Figma**：选中 NGUI 预制件，一键导出 JSON，粘贴到 Figma 插件即可重建为 Frame（含图片/文字/位置/9-slice 信息）。
- **Figma → Unity**：在 Figma 选中 Frame 导出 JSON，粘贴回 Unity 即可重建为 NGUI 预制件（含 UIButton/UISprite/UILabel 全字段）。
- **批量导出**：Project 窗口多选 prefab，一次全部导出。
- **MCP 触发**：暴露 `HandleUISyncExportPrefab` / `HandleUISyncImportToPrefab` 命令，可让 AI 助手或脚本直接调用。

当前 MVP 完整支持 **Button** 组件（含 BoxCollider / UIButton / UIButtonScale / UILabel / UISprite 全字段）。新增控件只需加 Mapper + Applier，不改核心。

---

## 环境要求

| 组件 | 版本 |
|------|------|
| Unity | 2019.4.x（编辑器内运行，不进 player 包） |
| NGUI | 3.8.2（类型在全局命名空间） |
| Figma 桌面端 | 任意支持插件 manifest `"ui": "ui.html"` 的版本 |
| Node.js | 16+（仅用于构建 Figma 插件） |
| 操作系统 | Windows / macOS / Linux（C# 编辑器代码跨平台） |

---

## 安装

### 1. Unity 侧

把仓库里 `Assets/Editor/UISync/` 整个目录复制到你 Unity 工程的 `Assets/Editor/` 下（合并即可）。Unity 会自动编译，菜单栏出现 `NGUI/Tools/UI Sync` 即装好。

需要的依赖（工程内已有则跳过）：
- NGUI（`UIAtlas` / `UISprite` / `UILabel` / `UIButton` / `UIButtonScale` / `BoxCollider`）
- Newtonsoft.Json（`Newtonsoft.Json.Linq`）—— Unity 2019.4 自带 `com.unity.nuget.newtonsoft-json`

### 2. Figma 插件侧

```
cd Tools/FigmaUISync
npm install
npm run build
```

构建后 `dist/code.js` + `dist/ui.html` 生成。在 Figma 桌面端：

1. 菜单 `Plugins → Development → Import plugin from manifest...`
2. 选 `Tools/FigmaUISync/manifest.json`
3. 菜单 `Plugins → Development → UISync` 即可打开插件面板

---

## 快速上手：Unity → Figma（3 步）

1. **Unity 里选中 NGUI button 预制件**（Project 窗口或 Hierarchy 都行）。
2. 菜单 `NGUI/Tools/UI Sync/Export Selected to JSON`。Console 会打印 `已导出 -> Assets/Editor/UISync/Exports/<按钮名>.json`。
3. 用文本编辑器打开那个 JSON 全选复制 → Figma 插件面板粘贴 → 点 **Import**。Figma 画布上出现一个 Frame，含按钮的图片/文字/位置/9-slice 信息。

> **批量**：Project 窗口多选多个 prefab，再点导出菜单，全部一次性导出到 `Exports/`。

---

## 快速上手：Figma → Unity（3 步）

1. Figma 里选中由 UISync 生成的 Frame（带 `uisync_meta` pluginData）。
2. 插件面板点 **Export** → 复制 JSON 到剪贴板。
3. Unity 菜单 `NGUI/Tools/UI Sync/Import from JSON`，粘贴 JSON → 选目标保存路径 → 生成新预制件。

> Schema 层无损：往返一次 `Metadata.Guid` 保持不变，可重复同步不会产生重复件。

---

## 菜单速查

| 菜单路径 | 作用 |
|----------|------|
| `NGUI/Tools/UI Sync/Export Selected to JSON` | 导出选中对象为 schema JSON（支持多选） |
| `NGUI/Tools/UI Sync/Import from JSON` | 从 JSON 导入回 NGUI 预制件 |
| `NGUI/Tools/UI Sync/Run Button Round-Trip Test` | 自检：闭环导出→导入→字段比对 |
| `Tools/UISync/Re-Export Selected Prefab` | 重新导出选中 prefab（含 sprite PNG） |
| `Tools/UISync/Re-Export m_Button_Mid01` | 一键重导示例按钮 |

---

## 目录结构

```
UISync/
├── Assets/Editor/UISync/
│   ├── Schema/          纯数据协议（UINode/FrameNode/ImageNode/TextNode/ComponentNode/Metadata）
│   ├── Serializer/      JSON ↔ Schema 唯一入口
│   ├── Builder/         通用 UI 树构建（不识 NGUI/Figma）
│   ├── Adapter/NGUI/    唯一 NGUI 感知层（NGUIAdapter / NGUISourceReader / NGUIButtonApplier / NGUIFieldIO）
│   ├── Mapper/          组件语义组装（ButtonMapper / ContainerMapper）
│   ├── Exporter/        UnityExporter / FigmaExporter / PrefabJsonExporter / ExportSpriteSheet
│   ├── Importer/        UnityImporter / FigmaImporter
│   ├── Metadata/        UISyncMetadata（跨端 GUID 载体）+ MetadataStore
│   ├── Window/          UISyncWindow（EditorWindow 入口）
│   ├── Mcp/             MCP 命令入口（ExportPrefabTool / ImportToPrefabTool）
│   └── Tests/           RoundTripButtonTest
├── Tools/FigmaUISync/
│   ├── schema.ts        C# Schema 的 TS 镜像（两侧唯一契约）
│   ├── serializer/      Figma 侧 JSON 入口
│   ├── builder/         IBuilder 实现
│   ├── adapter/         FigmaAdapter（唯一用 Figma API 的类）
│   ├── importer/        Figma → Schema
│   ├── exporter/        Schema → Figma 节点
│   ├── code.ts/ui.ts/ui.html/manifest.json
│   └── dist/            （构建产物，不入 git）
└── .claude/skills/domain/ui-sync/  AI 助手使用规范文档（普通用户可忽略）
    ├── SKILL.md
    └── references/      architecture / field-mapping / figma-plugin / extension-guide
```

---

## 常见问题

**Q: 导入后按钮的 `tweenTarget` 显示为 null？**
A: 这是预期行为。NGUI 的 `UIButton` / `UIButtonScale` 在 `Awake` / `Start` 时会自动把 null 的 `tweenTarget` 解析为自身。Editor 编辑态下 `Awake` 不会自动跑，但预制件进游戏后正常自解析，不影响功能。

**Q: 导入后 UILabel 字体变成 Arial？**
A: 当 Schema 里记录的字体 GUID 在目标工程找不到对应资产时，工具会回退到 Unity 内置 Arial，避免 `trueTypeFont=null` 报错。若要还原原字体，把目标工程的字体资产放回原 GUID 路径即可。

**Q: 多选 prefab 导出只触发了第一个？**
A: 旧版本曾有此 bug（用了 `Selection.activeGameObject` 只取一个），已修复为 `Selection.gameObjects` 遍历。升级到最新版即可。

**Q: 导出的 PNG 在哪？**
A: `Assets/Editor/UISync/Exports/Sprites/<atlasGUID>/<spriteName>.png`。Figma 插件导入时会按 JSON 里的 `spritePngPath` 把 PNG 嵌入 Frame 的 image fill。

**Q: 九宫格（9-slice）边框能从 Figma 写回 atlas 吗？**
A: 不能。border 存在于 atlas 资源的 `UISpriteData` 上，被多 prefab 共享，写回会污染共享资源。当前只读不写。

**Q: 支持 uGUI / UIToolkit 吗？**
A: 当前 MVP 只支持 NGUI。架构上预留了扩展点：新增 `IBuilderAdapter` + `IComponentSourceReader` + `AdapterFactory` 注册即可，不改 Builder/Schema/Serializer。

---

## 进阶文档

- [架构与铁律](Assets/Editor/UISync/README.md) — 分层职责、Schema 字段映射、扩展方式
- [字段映射表](.claude/skills/domain/ui-sync/references/field-mapping.md) — NGUI ↔ Schema 逐字段对照
- [Figma 插件机制](.claude/skills/domain/ui-sync/references/figma-plugin.md) — pluginData / setPluginData 用法
- [扩展指南](.claude/skills/domain/ui-sync/references/extension-guide.md) — 新增控件/节点类型/源 的步骤

---

## MCP 命令（给 AI 助手用）

注册于 `Assets/Editor/mcp/Tools/CommandRegistry.cs`：

- `HandleUISyncExportPrefab { prefabPath | prefabName }` → `{ json, guid, componentId, nodeCount }`
- `HandleUISyncImportToPrefab { json, prefabPath }` → `{ prefabPath, componentId, guid }`

AI 助手可直接调这两个命令完成导出/导入，无需走菜单。

---

## 许可

本项目为内部工具开源样本，按 MIT 许可发布。NGUI、Figma、Unity 各自遵循其原始许可。
