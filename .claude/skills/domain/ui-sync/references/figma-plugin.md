# Figma 插件参考

> 加载时机：改 Figma 插件、排查 Figma 段字段丢失、增强 Figma 可视化时阅读。
> 插件位置：`Tools/FigmaUISync/`（在 `Assets/` 外，避免 Unity 导入 `.ts`）。

## 结构

```
Tools/FigmaUISync/
├── manifest.json          插件清单（main=dist/code.js, ui=dist/ui.html 内联产物）
├── package.json           esbuild 构建脚本（含 build-ui.js 内联步骤）
├── tsconfig.json
├── code.ts                主线程：接 UI 消息 → 调 jsonSerializer + Exporter/Importer
├── ui.html                UI 模板（含 <!-- UI_SCRIPT --> 占位符，不放外链脚本）
├── ui.ts                  UI 逻辑：textarea + 粘贴/复制/Import/Export（TS 源）
├── build-ui.js            把 dist/ui.js 内联进 ui.html → dist/ui.html（自包含）
├── schema.ts              C# Schema 的 TS 镜像（两侧唯一契约）
├── serializer/jsonSerializer.ts   Figma 侧 Schema↔JSON 唯一入口
├── builder/Builder.ts     IBuilder + 各 Builder + BuilderFactory
├── adapter/FigmaAdapter.ts  IBuilderAdapter 的 Figma 实现（唯一用 Figma API 的类）
├── importer/FigmaImporter.ts  选中 Frame → Schema JSON
└── exporter/FigmaExporter.ts  Schema JSON → Figma 节点
```

## 构建

```bash
cd Tools/FigmaUISync
npm install        # 装 esbuild + @types/figma + typescript
npm run build      # 产出 dist/code.js + dist/ui.js + dist/ui.html（内联自包含）
```

构建三步：`esbuild code.ts→dist/code.js` + `esbuild ui.ts→dist/ui.js` + `node build-ui.js`（把 dist/ui.js 内联进 ui.html → dist/ui.html）。`manifest.ui` 指向 `dist/ui.html`（内联产物，非模板 `ui.html`）。

Figma 开发模式 → Plugins → Development → Add plugin → 选 `manifest.json`。运行后弹出 UI（textarea + 按钮）。**注意**：改过 `manifest.ui` 路径或首次 Add 后，需在 Figma 桌面端移除再重新 Add plugin（或 reload），否则加载的仍是旧 UI。

## 双向闭环（MVP：粘贴/复制 JSON）

### Import（Schema JSON → Figma）
1. Unity 侧导出 schema JSON（含 `spritePngData` base64 切图），复制到剪贴板。
2. Figma 插件 UI 粘贴 JSON → 点 Import。
3. `code.ts` 收消息 → `fromJson` → `exportToFigma`：
   - `figma.loadFontAsync({family:'Inter',style:'Regular'})`（创建 Text 前必须加载字体）
   - `BuilderFactory.get('Component').build(comp, FigmaAdapter, ctx)`
   - 产出：Frame（组件根；width/height=0 时用 `boxColliderSize` 兜底）+ Image（无子节点→Rectangle，有子节点→Frame-with-IMAGE-fill；真实切图 IMAGE fill，无 `spritePngData` 时退回纯色）+ Text（按 `alignment` 映射 `textAlignHorizontal`，`effectStyle` 映射 DROP_SHADOW）

### Export（Figma → Schema JSON）
1. 选中含 `uisync_meta` pluginData 的 Frame → 点 Export。
2. `importFromFigma(frame)` **递归**子树（`readChildrenOf`→`readNode`），按节点类型 + pluginData 恢复：RECTANGLE 或「FRAME 带 `uisync_image`」→ ImageNode（后者即 image-with-children 的 Frame，子树递归填 `children`）、TEXT→TextNode、其余 FRAME→FrameNode 容器。
3. `toJson(comp)` → 填入 textarea → 复制回 Unity。

## Figma sandbox 限制（重要）

主线程是 QuickJS 沙箱，**不能读磁盘文件、不能 fetch local file://**。可用 I/O：
- `figma.clientStorage`（按用户按插件持久 KV）
- `figma.base64Decode(base64)` → `Uint8Array`（用于把内联 base64 切图喂给 `figma.createImage`）
- 插件 UI iframe（textarea/剪贴板/拖放）
- `figma.ui.postMessage` / `ui.onmessage`（主↔UI IPC）
- 网络：仅 UI iframe 内 fetch，需 manifest.networkAccess.allowedDomains

**MVP 无网络**，PNG 切图通过 `spritePngData` base64 内联进 JSON 传给 Figma；atlas 不可读时退回纯色占位。后续一键同步可加 localhost HTTP 桥。

## pluginData 无损策略

Figma 不引用 NGUI atlas/字体；视觉用真实切图 + Inter；**所有非视觉数据存 setPluginData**，回 Unity 无损：

| pluginData key | 内容 | 载体节点 |
|----------------|------|----------|
| `uisync_meta` | Metadata（guid/componentId/variant/unityPrefab） | 组件根 Frame |
| `uisync_component` | componentType + Props（透传，不解析个别键；Button 现含 `boxColliderSize`/`hoverColor`/`pressedColor`/`disabledColor`/`duration`/`hoverSprite`/`pressedSprite`/`disabledSprite`/`pixelSnap`/`dragHighlight`/`scaleHover`/`scalePressed`/`scaleDuration`，详见 field-mapping.md「Button」） | 组件根 Frame |
| `uisync_image` | atlasRef/spriteName/spriteType/flip/fillCenter/border + slice9(border+displayW/H) + base(pivot/depth/scale/rotationZ) | Rectangle（无子节点）或 Frame（有子节点，思路一） |
| `uisync_text` | fontRef/fontStyle/alignment/effect*/overflow/maxLine/gradient + base | Text |
| `uisync_root_background` | role + name/x/y/width/height/visible/color + atlasRef/spriteName/spriteType/flip/fillCenter/border + slice9 + base | **组件根 Frame**（背景切图落成根自身 IMAGE fill，双层结构，无独立子节点） |
| `uisync_role` | `'root-label'` 标记 | 组件根下独立 Text 子节点 |

`base` 子对象存 NGUI 专属字段（depth/pivot/scale/rotationZ），因 Figma 无等价概念——必须存 pluginData 才能 schema 层无损。

## 视觉对齐策略

- **切图**：`spritePngData` base64 → `figma.base64Decode` → `figma.createImage` → IMAGE fill。**载体节点按思路一分流**：无子节点用 Rectangle（轻量）；有子节点用 Frame（`clipsContent=false`，因 Rectangle 不能 `appendChild`，Frame 支持 IMAGE fill + 子节点）——两分支的 fill/尺寸/pluginData 逻辑完全一致，仅节点类型不同。**Simple 与 Sliced 节点尺寸、fill 完全一致**：
  - **节点尺寸一律 NGUI display 尺寸**（`mWidth/mHeight`，即 schema width/height），`resize(w,h)`，Simple 与 Sliced **不区分**——**用户硬性要求「图的大小肯定是一样的」**，不因九宫格改变节点尺寸。原始 PNG 字节作为 IMAGE fill 内联，不重采样。
  - **fill 一律 `scaleMode:'CROP'` + 单位 `imageTransform:[[1,0,0],[0,1,0]]`**——非等比拉伸铺满节点、显示全部像素，与 NGUI Simple 一致。**不用 `FILL`**：`FILL`/`FIT` 等比缩放，节点宽高比≠源切图时会裁边或留边。
- **九宫格（Sliced，`spriteType===1` 且有 border）**：`FigmaAdapter` **不在插件内切片**（Figma 一插件无法编程调用另一插件），与 Simple 的**唯一差别**是：①节点名加 `[9slice L{l} T{t} R{r} B{b}]` 标记；②`slice9`（border + displayW/H，displayW/H 即节点 display 尺寸）写 pluginData 供回程与手动插件参考。节点尺寸/fill 与 Simple 相同。边框缩放由用户在 Figma 侧手动完成：**选中该切图 → 运行「9-Slice Scaling (New)」插件（Cube Studio）→ 按名字标记填 L/T/R/B（px）→ Confirm**，插件按 border 像素重新九宫格，**不改变节点 display 尺寸**。
  - 曾尝试两条已废弃路径：①9 块 Rectangle + `constraints`(MIN/MAX/STRETCH) + CROP 在插件内模拟 9-slice；②把 Sliced 节点设成源切图**原始尺寸**(`pngSize` 读 PNG IHDR)+FILL，喂 1:1 无损源图给插件——②违反「两按钮尺寸必须一致」硬性要求(原始 86×44 vs display 120×44 尺寸不同，被用户否决)，故删除 `pngSize`、统一 display 尺寸+CROP。use_figma MCP 远程沙箱不渲染 image fill，无法用于视觉验证，见记忆 `figma-use-figma-imagefill-limit`。
- **文本对齐**：`SchemaAlignment` 0/1/2/3 → `textAlignHorizontal` LEFT/CENTER/RIGHT/JUSTIFIED；`Automatic=4` → 按 pivot 解析（`alignByPivot`：左列 pivot 0/3/6→LEFT、右列 2/5/8→RIGHT、中列 1/4/7→CENTER，对齐 `UILabel.alignmentByPivot`）。NGUIText.Alignment.Automatic 在 C# 侧无损保留为 `SchemaAlignment.Automatic`，不归并到 Left；否则 pivot=Center 的 Automatic 标签在 Figma 会误变左对齐。`textAlignVertical='CENTER'`；`effectStyle` Shadow=1 个 DROP_SHADOW，Outline/Outline8=4 方向 DROP_SHADOW 近似。
- **坐标**：`nguiToFigmaPos(node, parentW, parentH)` 按 `pivot` 算 widget 中心相对 transform 的偏移，翻 y（NGUI y-up → Figma y-down），再换算到父左上角坐标系。假设父 pivot=Center（NGUI 容器常见）。**九宫格节点与 Simple 一样用 display 尺寸，无原始尺寸/同心偏移**，回 Unity 时 `FigmaImporter` 直接用节点 `r.x/r.y/r.width/r.height`。
- **根尺寸兜底**：组件根 `width/height=0`（Button GO 无 UIWidget）时，`createContainer` 从 `ctx.component.props.boxColliderSize` 取尺寸——只读 `w`/`h`，不读 `d`（z 维度在 Figma 侧无意义，随 Props 整体透传即可，无需 TS 消费）。

## 扩展 Figma 侧

- **新组件**：C# 加 Applier 后，Figma 段**无需改**——`FigmaAdapter.applyComponent` 已把任意 componentType+Props 透传到 `uisync_component`，`FigmaImporter` 读回。若要在 Figma 可视化组件状态，再增强 `FigmaAdapter`/`FigmaImporter`。
- **新节点类型**：TS `schema.ts` 加类型 + `UINodeKind`；`jsonSerializer.instantiateNode` 加 case；`Builder.ts` 加 Builder + Factory 注册；`FigmaAdapter` 加原始创建方法；`FigmaImporter` 加读取分支。
- **新 wire 字段**：`schema.ts` 加字段 + `FigmaAdapter` 写入 pluginData + `FigmaImporter` 读取。同步 C# 侧。
- **`role` 字段 Figma 侧按角色分发（双层结构）**：`UINodeBase.role?: string`（root-background/root-label）。`Builder.ts` `ComponentBuilder.build` 遍历子节点时**不复用 `buildChildren`**（它无 role 感知），而是逐子判断：
  - `role==='root-background'` → 调 `adapter.applyRootWidget`，把切图落成**组件根 Frame 自身的 IMAGE fill**（复用 `buildImagePaint` 的 CROP 内联），**不新建独立子节点**——这是「双层结构」（根 Frame 承载背景 + 唯一子节点是 root-label 文本）的关键。非视觉字段写 `uisync_root_background` pluginData 供回程无损重建。若曾建成独立子图节点即为「三层结构」bug（`m_Button_Mid01` 症状）。
  - `role==='root-label'` → 仍建独立 Text 子节点（Figma Frame 不能是 Text），打 `uisync_role='root-label'` pluginData。
  - 其余子节点 → 走 `BuilderFactory.get(kind).build` 正常建独立子节点。
  回程 `FigmaImporter.importFromFigma` 读根 `uisync_root_background` 重建 `role:'root-background'` 的 ImageNode 加入 children；TEXT 分支读 `uisync_role` 恢复 `role:'root-label'`。role 最终影响 C# 导入方向的写回目标（Adapter 把 widget 写回组件根 GO 而非新建子节点，见 field-mapping 坑点10），`SCHEMA_VERSION=1` 未 bump（纯新增未改语义）。

## 坐标/单位

- Figma 坐标 y 向下，NGUI localPosition.y 向上——`FigmaAdapter.nguiToFigmaPos` 按 pivot 翻 y 并把 NGUI「pivot 锚点相对父中心」换算成 Figma「左上角相对父左上角」。`FigmaImporter` 回程时从 pluginData `base` 字段读回原 NGUI 值（不反推 Figma 坐标），schema 层无损。
- 尺寸：Figma 用 width/height（数字），与 NGUI mWidth/mHeight 一致。
- 颜色：Figma RGB 0..1，与 SchemaColor 一致；alpha 走 SolidPaint 的 opacity。

## 常见排错

- **UI 按钮点击无反应**：`ui.html` 用了 `<script src="dist/ui.js">` 外链脚本。Figma 通过 `__html__` 把 UI 注入自包含 iframe，**无文件系统 base URL**，相对路径外链脚本加载不到 → 事件监听器不绑定 → 所有按钮点了没反应。修复：`build-ui.js` 构建期把 dist/ui.js 内联进 dist/ui.html，`manifest.ui` 指 dist/ui.html。改后需在 Figma 移除再重新 Add plugin。
- **Text 创建报错**：`figma.loadFontAsync` 未先调用。`exportToFigma` 入口已加载 Inter Regular；若用其他字体需在入口补加载。
- **回 Unity 丢字段**：检查对应 pluginData key 是否在 `FigmaAdapter` 写入、`FigmaImporter` 读取——两侧必须对称。
- **Import 后层级乱**：`FigmaAdapter.createContainer` 把组件根挂到 parent（null=currentPage）；子节点 appendChild 到父。`importFromFigma` 递归 `readChildrenOf`→`readNode`，顺序与 Unity 子节点顺序一致。**思路一注意**：挂 UISprite 又有子节点的中间层 Unity GO，Figma 侧是 Frame-with-IMAGE-fill 承载子树；若这类节点子树丢失，检查 `ImageBuilder.build` 是否在 `createImage` 后以句柄为父调 `buildChildren`（Rectangle 分支无子节点会空转，Frame 分支才递归）。
