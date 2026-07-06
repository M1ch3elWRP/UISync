# UI Sync 架构详解

> 加载时机：需要理解各层职责、数据流、铁律背后原因、或修改 Schema wire format 时阅读。

## 总体架构

```
                          UI Schema (唯一数据标准)
                                /        \
                               /          \
                       Unity Adapter    Figma Adapter
                            |                |
                            ▼                ▼
                     Unity(NGUI)        Figma Nodes
```

所有流向经 Schema(JSON)。两侧通过同一 wire format 契约（`{ schemaVersion, root }`，`kind` 判别多态）交换。

## 数据流

### Unity → Schema → JSON → Figma
```
.prefab(BoxCollider[+UIEventListener], 子 UISprite/UILabel, 及根 GO 自身可能挂 UISprite/UILabel)
 └ UnityExporter
    ├ MetadataStore.ReadSchema  → Schema.Metadata（含 guid）
    ├ NGUISourceReader.Read     → ComponentSource（根字段 + Props + 子树 + 根自身 widget）
    │   ├ 递归读整棵子树（思路一）：ReadNode(GameObject) 按挂载分类
    │   │   UISprite→ImageNode / UILabel→TextNode / 皆无→FrameNode 容器，
    │   │   再递归其 children 填 UINode.Children（任意 Kind 均可带子节点，无需新 Kind/版本）
    │   │   ——中间层挂 UISprite 且有子节点的 GO 也完整保留其子树（不再只读一层直接子）
    │   ├ 读根 GO 自身 UISprite/UILabel（若有）→ ImageNode/TextNode 并标 UINode.Role=root-background/root-label
    │   │   （否则根挂载背景漏读→无切图，见 field-mapping 坑点10）
    │   ├ IComponentApplier.Read（NGUIButtonApplier 读 BoxCollider.size(w/h/d) + UIButton(hover/pressed/disabled 色与 sprite/duration/pixelSnap/dragHighlight) + UIButtonScale(hover/pressed 缩放/duration)→Props；tweenTarget 不读，见 field-mapping 坑点3）
    │   └ ReadImage：atlas+spriteName 齐时调 ExportSpriteSheet.ExportSprite 导出 PNG，
    │        优先复制图集源文件夹里的原始切图 {spriteName}.png（TryCopySourceSprite），找不到才从打包 atlas 抠图兜底；
    │        读 bytes → Convert.ToBase64String → ImageNode.SpritePngData（内联进 JSON）
    └ ButtonMapper.Compose      → ComponentNode（根未被 Detect 命中时 ComponentType=Container，走 ContainerMapper.Compose 兜底）
 └ JsonSerializer.ToJson       → schema.json（含 spritePngData base64）
 └ 粘贴到 Figma 插件 UI
 └ code.ts: jsonSerializer.fromJson → FigmaExporter.exportToFigma
    └ BuilderFactory.get('Component').build(node, FigmaAdapter, ctx)
       ├ createContainer → FrameNode（组件根；width/height=0 时用 boxColliderSize 兜底）
       ├ createImage     → 无子节点→RectangleNode（轻量）；有子节点→FrameNode（思路一：Rectangle 不能 appendChild，
       │                   Frame 支持 IMAGE fill + 子节点，clipsContent=false 保 NGUI 不裁剪语义）；
       │                   两分支 fill 一致：base64Decode→figma.createImage→CROP IMAGE fill（无数据退回纯色）
       │                   ImageBuilder 捕获句柄作父继续 buildChildren；层级与 Unity 1:1
       ├ createText      → TextNode（Figma text 是叶子，不能 appendChild；textAlignHorizontal=LEFT/CENTER/RIGHT；
       │                   effectStyle→DROP_SHADOW）——text-with-children 在 Figma 不渲染（已知边界，见下文 Builder 不识源）
       └ applyComponent/applyMetadata → setPluginData
```

### Figma → Schema → JSON → Unity
```
选中 Frame(含 uisync_meta pluginData)
 └ FigmaImporter.importFromFigma → ComponentNode（读 pluginData 恢复 atlas/font/depth/props）
    └ 递归 readChildrenOf→readNode(SceneNode)（思路一，与 C# NGUISourceReader 对偶）：
       RECTANGLE 或「FRAME 带 uisync_image pluginData」→ ImageNode（后者即导出侧 image-with-children 的 Frame，
         其子树递归填 img.children）；TEXT→TextNode（叶子，不递归）；其余 FRAME→FrameNode 容器（递归 children）
       ——节点尺寸直接用 r.x/r.y/r.width/r.height，无损
 └ jsonSerializer.toJson → schema.json
 └ 复制到 Unity
 └ JsonSerializer.FromJson → ComponentNode
 └ UnityImporter.Import
    └ AdapterFactory.Create(UnityNGUI) → NGUIAdapter
    └ BuilderFactory.Get(Component).Build → ComponentBuilder.Build
       ├ CreateContainer → GameObject（组件根）
       ├ 子节点按 UINode.Role 分发：
       │   ├ role=root-background/root-label → adapter.ApplyRootWidget(child, root, ctx)
       │   │   （NGUIAdapter get-or-AddComponent UISprite/UILabel 到根 GO 本身，不新建子节点，保根挂载结构无损）
       │   └ 其余 → BuilderFactory.Get(Kind).Build → CreateImage/CreateText → 子 UISprite/UILabel
       └ ApplyComponent → NGUIButtonApplier.Apply（BoxCollider 重建；UIButton/UIButtonScale 缺失则 AddComponent 并写回 Props 字段，tweenTarget 留空自解析为自身）；componentType=Container 时查无 applier，安全跳过 + warning
       └ ApplyMetadata  → MetadataStore.Write（UISyncMetadata，场景实例可能因 Editor 限制跳过，见坑点7）
```

## 分层职责（铁律背后原因）

### Schema 独立于源
`Schema/` 不引用 UnityEngine/Figma。这是「两侧通用」的前置：C# 和 TS 共享同一 POCO 契约。
- 颜色/向量用自有 `SchemaColor`/`SchemaVec2`/`SchemaEdges`，**不**用 `UnityEngine.Color`。
- 枚举独立定义（`SchemaPivot`/`SchemaSpriteType`/...），与 NGUI 枚举一一对应但解耦。

### Builder 不识源
`Builder/` 只依赖 `Schema/`。它把 `UINode` 变成「源句柄」——每创建一个原始节点都委托 `IBuilderAdapter`。
句柄是不透明 `object`（Unity 为 GameObject，Figma 为 BaseNode），Builder 从不解包，只当 parent 传递。
这样 Builder 一次写好，双端复用；新增源不碰 Builder。
**任意 Kind 均可带子节点（思路一）**：`ImageBuilder`/`FrameBuilder` 创建句柄后都调 `BuildChildren`(`buildChildren`) 以句柄为父递归子树，故「挂 UISprite 又有子节点」的中间层能 1:1 还原（Unity 侧句柄即该 GO，Figma 侧 Adapter 用 Frame-with-IMAGE-fill 承载）。**双端差异仅在 Text**：C# `TextBuilder` 递归（Unity UILabel GO 可挂真实子 GO，导入对称）；TS `TextBuilder` 不递归——Figma Text 是叶子无法 `appendChild`，故 text-with-children 在 Figma 侧不渲染（已知边界，Schema 层仍无损保留 children）。
`ComponentBuilder.Build` 按 `UINode.Role` 分发子节点：`root-background/root-label`（`UINodeRole.RootBackground/RootLabel`）走 `IBuilderAdapter.ApplyRootWidget`（写回组件根 GO 本身），其余走 `BuilderFactory.Get(Kind).Build`。`ApplyRootWidget` 与 `CreateImage/CreateText` 一样是 Builder 委托给 Adapter 的源无关入口——Builder 只按 Role 判定，从不解包句柄（见坑点10 / field-mapping 坑点10）。

### Adapter 是唯一源感知层
`NGUIAdapter : IBuilderAdapter` 是 Builder/Schema 侧**唯一** `using` NGUI 的类。
`FigmaAdapter`（TS）唯一用 Figma API。新增源只新增 Adapter，不动 Builder/Schema。

### 组件语义两层分离
- **`IComponentApplier`（源侧，`Adapter/`）**：NGUI 组件 ↔ `ComponentNode.Props` 互译。`Detect`/`Read`/`Apply`。是「Button 语义」在源侧的唯一承载。以实际项目 button 预制体为准：`NGUIButtonApplier.Detect` 用「名字前缀 `m_Button`/`Button` + 根 `BoxCollider`」双信号识别（与 UIButton 是否存在无关），`Read`/`Apply` 同步 `BoxCollider.size`（含 z 维度）+ `UIButton` 状态色/状态 sprite/duration/pixelSnap/dragHighlight + `UIButtonScale` 状态缩放/duration；`tweenTarget` 不纳入同步（自解析为自身，见 field-mapping 坑点3）。
- **`IComponentMapper`（源无关，`Mapper/`）**：`ComponentSource`→`ComponentNode` 结构组装 + `Decompose`。只搬运字段，不碰源类型。

为何分两层？Applier 处理「NGUI 怎么表达 Button」，Mapper 处理「Button 在 Schema 里长什么样」。对 Button 两者都简单；对 Dialog/Card，Mapper 才显出结构组装的复杂度，而源侧 Applier 仍只管「NGUI↔Props」。

**Container 兜底 Mapper**：`ContainerMapper`（`Type="Container"`）是源无关的兜底。当根节点未被任何 `IComponentApplier.Detect` 命中（如无 `BoxCollider` 的复合/容器型预制件），`ComponentApplierRegistry.Detect` 返回 null，`UnityExporter`/`NGUISourceReader` 把 `ComponentType` 落到 `ContainerMapper.Type`（旧实现落 `"Unknown"` → `ComponentMapperRegistry.Get` 返回 null → `UnityExporter` 抛「未注册的组件 Mapper」硬失败）。`ContainerMapper.Compose` 只搬运根字段 + Props + Metadata + 直接子原始节点（不写任何组件 Props），`Decompose` 直接吐 `node.Children`。目的：让任意预制件都能导出，不因「未识别组件」硬失败。
- **回程安全**：导入侧 `NGUIAdapter.ApplyComponent` 查不到 `"Container"` applier 时安全跳过（仅 warning，见下文数据流），`ComponentBuilder.Build` 从不查 Mapper，故 Container 兜底只影响导出方向，round-trip 无需 Container applier。
- **边界（非缺陷）**：`NGUISourceReader` 只读一层直接子 `UISprite`/`UILabel`（role background/label），深层复合内容不被捕获——容器导出可能子节点稀疏（`children=0`）。这是稀疏子树的设计边界；需完整搬运深层子树时应为该组件类型实现专用 `IComponentApplier` + `IComponentMapper`，而非扩展兜底。

### JSON 单点解析
`Serializer/JsonSerializer`（C#）与 `serializer/jsonSerializer.ts`（TS）是**唯一**解析 Schema JSON 的地方。
多态由 `UINodeConverter`（C#）/ `instantiateNode`（TS）按 `kind` 判别——不用 Newtonsoft `$type`，自描述、TS 友好。
Importer/Exporter/MCP 只调 `ToJson`/`FromJson`，禁止自行序列化。

### 工厂分发
四个 Registry 各管一类多态分发，避免 switch/if-else 蔓延：
- `BuilderFactory`：UINodeKind → IBuilder
- `AdapterFactory`：TargetPlatform → IBuilderAdapter 工厂
- `ComponentApplierRegistry`：componentType → IComponentApplier（含 Detect 自动识别）
- `ComponentMapperRegistry`：componentType → IComponentMapper（`Get` 未命中返回 null；导出侧靠 `ContainerMapper` 兜底避免抛错）

注册集中在两个 `[InitializeOnLoad]` 静态类：`UISyncRegistration`（Mapper：`ButtonMapper` + 兜底 `ContainerMapper`）、`NGUIRegistration`（Adapter + Applier）。

### Metadata 跨端保留
`UISyncMetadata : MonoBehaviour`（`Metadata/`）挂组件根 GO，字段：`componentId`/`variant`/`unityPrefab`/`guid`。
- 随预制件二进制序列化、改名/移动不丢、按 `guid` 幂等匹配。
- 子节点不挂（保持预制件干净），子角色按结构（Background/Label）解析。
- 写预制件资产用 `PrefabUtility.LoadPrefabContents`→改→`SaveAsPrefabAsset`，避免散落 AddComponent 损坏资产。
- Figma 侧存 `Frame.setPluginData("uisync_meta", ...)`，回程读回。

## Schema 版本与 wire format

- 顶层：`{ "schemaVersion": 1, "root": ComponentNode }`。`JsonSerializer.FromJson` 校验主版本，不匹配报错。
- 改 wire format（加/改字段语义）时：bump `JsonSerializer.SchemaVersion` 与 TS `SCHEMA_VERSION`，**两侧同步**。
- 加字段（仅新增、不改语义、不删）可不必 bump 主版本；改语义/删字段必须 bump 并提供迁移。
- `UINodeConverter.ReadJson` 的 `kind` 判别是 C# 侧多态入口；TS 侧 `instantiateNode` 对应。

## 关键设计取舍

- **直接属性访问而非 SerializedObject**：读/写 NGUI 公共属性（`UISprite.spriteName` 等），操作的是已加载到内存的 GO 实例。预制件走 `LoadPrefabContents`/`SaveAsPrefabAsset`，不文本解析二进制预制件。镜像 `Assets/Editor/mcp/Tools/GetPrefabComponentsTool` 的安全写法但更简洁。
- **UISyncMetadata 在 Editor 程序集**：位于 `Assets/Editor/UISync/` 下，发布到 player 会被剔除。**注意 Unity 不允许把 Editor 程序集的 MonoBehaviour `AddComponent` 到场景/预制件实例 GO**（`Undo.AddComponent` 返回 null），`MetadataStore.Write` 已容错降级：场景实例跳过挂载 + warning，GUID 在 `ComponentNode.Metadata` 层跨端保留（铁律7本质）。若将来需要让 metadata 真正持久挂载到 GO，需把 `UISyncMetadata.cs` 移出 Editor 文件夹到非 Editor 程序集。
- **Figma 视觉对齐**：**所有 Image 节点尺寸=NGUI display 尺寸（`mWidth/mHeight`），Simple 与 Sliced 完全一致，与 Unity 各节点完全一致**——用户硬性要求「图的大小肯定是一样的」，不因九宫格改节点尺寸；Image 用真实切图（`spritePngData` base64 → `figma.createImage` → IMAGE fill，PNG 字节不重采样；**Simple 与 Sliced 统一** display 尺寸 + `scaleMode=CROP` + 单位 imageTransform 非等比拉伸铺满（对齐 NGUI Simple，避免 FILL 等比裁剪切边）；**九宫格 Sliced 与 Simple 的唯一差别**：①节点名加 `[9slice L T R B]` 标记；②`slice9`（border + displayW/H，displayW/H 即节点 display 尺寸）存 pluginData 供回程与手动插件参考——节点尺寸/fill/坐标与 Simple 相同，无原始尺寸/同心偏移；边框缩放由用户在 Figma 侧手动跑「9-Slice Scaling (New)」插件按 border 像素填值完成，插件不改变节点 display 尺寸，详见 `figma-plugin.md`；曾尝试「九宫格用源切图原始像素尺寸+FILL / `pngSize` 读 PNG IHDR / `slice9.displayW/H` 恢复」的方案违反「两按钮尺寸必须一致」被用户否决、已删除；回 Unity 时 `FigmaImporter` 直接用节点 `r.x/r.y/r.width/r.height`，无损）；Font=Inter；Text 按 `SchemaAlignment` 映射 `textAlignHorizontal`（`Automatic=4` 按 pivot 解析，对齐 `UILabel.alignmentByPivot`）、`effectStyle` 映射 DROP_SHADOW；pivot=Center 等通过 `nguiToFigmaPos` 把 NGUI y-up pivot 坐标翻成 Figma y-down 左上角坐标，子节点视觉居中。atlas/fontRef/depth/pivot/scale/props 仍存 `setPluginData`，回 Unity 无损——**schema 层无损，视觉尽量贴近 NGUI**。

## 与外部约定

- MCP 响应信封复用 `UnityMcpBridge.Editor.Helpers.Response`（`Assets/Editor/mcp/Helpers/Response.cs`）。
- MCP 命令注册于 `Assets/Editor/mcp/Tools/CommandRegistry.cs`（追加两行，最小侵入）。
- NGUI 源码在 `Assets/Plugins/NGUI/Scripts/`（非 MobaPlugin，可用）。NGUI 类型默认全局命名空间；若工程内有命名空间，`Adapter/NGUI/*` 需补 `using`。
- 参考但不直接调用：`Assets/Editor/UIMaker/NGUI/ButtonConverter.cs`、`TextImptr.cs`、`ImageImptr.cs`、`Assets/Editor/mcp/Tools/GetPrefabComponentsTool.cs`。
