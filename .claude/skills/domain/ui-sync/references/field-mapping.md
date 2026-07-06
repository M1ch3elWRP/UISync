# NGUI 字段映射参考

> 加载时机：排错字段丢失、新增组件需读 NGUI 字段、核对枚举映射时阅读。
> 字段名来自 NGUI 3.8.2（`Assets/Plugins/NGUI/Scripts/`，全局命名空间）。

## UIWidget（UISprite/UILabel 的基类）

| NGUI | Schema (UINode 基类) | 备注 |
|------|---------------------|------|
| `mWidth`/`width` | `Width` | int，尺寸非 scale |
| `mHeight`/`height` | `Height` | |
| `mPivot`/`pivot` (`UIWidget.Pivot`) | `Pivot` (`SchemaPivot`) | 枚举顺序一一对应，可直接强转 `(int)` |
| `mDepth`/`depth` | `Depth` | 绘制顺序 |
| `mColor`/`color` (`Color`) | `Color` (`SchemaColor`) | 见颜色转换 |
| `gameObject.activeSelf` | `Visible` | |
| `transform.localPosition` | `X`/`Y` | Z 通常 0 |
| `transform.localScale` | `ScaleX`/`ScaleY` | 通常 (1,1) |
| `transform.localEulerAngles.z` | `RotationZ` | NGUI UI 一般只用 Z 旋转 |

## UISprite（Image）

| NGUI | Schema (ImageNode) | 备注 |
|------|--------------------|------|
| `mAtlas`/`atlas` (`UIAtlas`) | `AtlasRef` (GUID) | `AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(atlas))` |
| `mSpriteName`/`spriteName` | `SpriteName` | atlas 内 sprite 名 |
| atlas+spriteName 切图 PNG | `SpritePngPath` + `SpritePngData` | `ExportSpriteSheet.ExportSprite`：**优先复制图集源文件夹里的原始独立切图**（与 UIAtlas prefab 同目录、命名 `{spriteName}.png`），找不到才从打包 atlas 抠图兜底；`SpritePngPath` 是相对 Assets 路径（人肉排查，指向 `Assets/Editor/UISync/Exports/Sprites/{atlasGuid}/{spriteName}.png`），`SpritePngData` 是 base64 bytes（Figma 沙箱不能读磁盘所以内联）|
| `mType`/`type` (`UIBasicSprite.Type`) | `SpriteType` (`SchemaSpriteType`) | Sliced=九宫格 |
| `mFlip`/`flip` (`UIBasicSprite.Flip`) | `Flip` (`SchemaFlip`) | |
| `mFillCenter`/`fillCenter` | `FillCenter` | |
| atlas `UISpriteData.border` (`Vector4`: l,b,r,t) | `Border` (`SchemaEdges`: l,t,r,b) | **边框在 atlas 资源，非 widget！** |

## UILabel（Text）

| NGUI | Schema (TextNode) | 备注 |
|------|--------------------|------|
| `mTrueTypeFont`/`trueTypeFont` (`Font`) | `FontRef` (GUID) | 优先 TTF |
| `mFont`/`bitmapFont` (`UIFont`) | `FontRef` (GUID) | 次选 bitmap font |
| `mText`/`text` | `Text` | |
| `mFontSize`/`fontSize` | `FontSize` | |
| `mFontStyle`/`fontStyle` (`FontStyle`) | `FontStyle` (`SchemaFontStyle`) | |
| `mAlignment`/`alignment` (`NGUIText.Alignment`) | `Alignment` (`SchemaAlignment`) | Automatic 无损保留(=4)，Figma 侧按 pivot 解析 |
| `mEffectStyle`/`effectStyle` (`UILabel.Effect`) | `EffectStyle` (`SchemaEffectStyle`) | OutlineAct/OutlineNew→Outline |
| `mEffectColor`/`effectColor` | `EffectColor` | |
| `mEffectDistance`/`effectDistance` (`Vector2`) | `EffectDistance` (`SchemaVec2`) | |
| `mOverflow`/`overflowMethod` (`UILabel.Overflow`) | `Overflow` (`SchemaOverflow`) | |
| `mMaxLineCount`/`maxLineCount` | `MaxLineCount` | 0=不限 |
| `mApplyGradient`/`applyGradient` | `ApplyGradient` | |
| `mGradientTop`/`gradientTop` | `GradientTop` | |
| `mGradientBottom`/`gradientBottom` | `GradientBottom` | |

## Button（组件根，存 ComponentNode.Props）

> **以实际项目 button 预制体为准**：项目通用 button 根节点常同时挂 `BoxCollider` + `UIButton` + `UIButtonScale`（如 `m_Button_Mid01`）。三者字段（状态色/状态 sprite/缩放）均为**预制件作者态数据**——导出走 `PrefabUtility.LoadPrefabContents` 读资产默认值，不是被运行时 tween 污染的实例值——必须完整同步，否则回导入的按钮会丢失点击视觉反馈（悬停/按下变色、缩放动效）。Button 语义在源侧承载 `BoxCollider.size` + `UIButton` 全部状态字段 + `UIButtonScale` 全部状态字段；background `UISprite` / label `UILabel` 由 `NGUISourceReader` 读为 ImageNode/TextNode 随子树同步——**无论它挂在子节点还是组件根 GO 自身**（后者标 root-* 角色写回根，见坑点10）。

### 识别规则（NGUIButtonApplier.Detect）

| 信号 | 判定 |
|------|------|
| 根节点有 `BoxCollider` | 必须 |
| 名字前缀 `m_Button` 或 `Button` | 必须（前缀匹配，排除 `ButtonGroup` 类容器） |

双信号交叉，避免单凭 BoxCollider（太通用）或单凭名字（容器误判）。根上有无 `UIButton`/`UIButtonScale` 不影响识别；`Read`/`Apply` 按组件是否存在分别处理（`Apply` 侧缺失则 `AddComponent` 补齐，因为 button 预制件的交互功能必须依赖这两个组件才能生效）。

### Props 键

| NGUI | Props 键 | 类型 | 备注 |
|------|----------|------|------|
| `BoxCollider.size` (`Vector3`) | `boxColliderSize` | `{w,h,d}` (JObject) | `d`=z 维度（原来只有 w/h，现已补全） |
| `UIButton.hover` (`Color`) | `hoverColor` | SchemaColor `{r,g,b,a}` | |
| `UIButton.pressed` (`Color`) | `pressedColor` | SchemaColor | |
| `UIButton.disabledColor` (`Color`) | `disabledColor` | SchemaColor | |
| `UIButton.duration` | `duration` | float | UIButton 自身的过渡时长 |
| `UIButton.hoverSprite` | `hoverSprite` | string | sprite 名 |
| `UIButton.pressedSprite` | `pressedSprite` | string | sprite 名 |
| `UIButton.disabledSprite` | `disabledSprite` | string | sprite 名 |
| `UIButton.pixelSnap` | `pixelSnap` | bool | |
| `UIButton.dragHighlight` | `dragHighlight` | bool | |
| `UIButtonScale.hover` (`Vector3`) | `scaleHover` | `{x,y,z}` (JObject) | |
| `UIButtonScale.pressed` (`Vector3`) | `scalePressed` | `{x,y,z}` (JObject) | |
| `UIButtonScale.duration` | `scaleDuration` | float | 故意用不同名，避免与 `UIButton.duration` 的 Props 键冲突 |

> **`tweenTarget` 不纳入 Props**（`UIButton.tweenTarget` 是 `GameObject`，`UIButtonScale.tweenTarget` 是 `Transform`）：NGUI 源码里两者的 `Awake`/`Start` 对 null tweenTarget 均自解析为自身（`gameObject`/`transform`），留空即可在导入后自动补全，无需额外记录引用关系。这是经过验证的设计取舍，**仅支持 tweenTarget 指向按钮自身根节点的场景**；若未来需要支持 tweenTarget 指向其他节点，需要额外的节点引用序列化方案（如相对路径），当前不做。

## 枚举映射（NGUIFieldIO 已实现，直接强转或 switch）

| NGUI 枚举 | Schema 枚举 | 映射方式 |
|-----------|-------------|----------|
| `UIWidget.Pivot` | `SchemaPivot` | 顺序同，`(int)` 强转 |
| `UIBasicSprite.Type` {Simple,Sliced,Tiled,Filled,Advanced} | `SchemaSpriteType` | 顺序同 |
| `UIBasicSprite.Flip` {Nothing,Horizontally,Vertically,Both} | `SchemaFlip` | 顺序同 |
| `UnityEngine.FontStyle` | `SchemaFontStyle` | 顺序同 |
| `UILabel.Overflow` {ShrinkContent,ClampContent,ResizeFreely,ResizeHeight} | `SchemaOverflow` | 顺序同 |
| `NGUIText.Alignment` {Automatic,Left,Center,Right,Justified} | `SchemaAlignment` {Left=0,Center=1,Right=2,Justified=3,Automatic=4} | switch：Automatic 无损保留(=4)；Figma 渲染侧 alignByPivot 解析（左列 pivot→LEFT/右列→RIGHT/中列→CENTER） |
| `UILabel.Effect` {None,Shadow,Outline,Outline8,OutlineAct,OutlineNew} | `SchemaEffectStyle` | switch：OutlineAct/New→Outline |

颜色转换：`Color(r,g,b,a)` ↔ `SchemaColor(r,g,b,a)`，均 0..1。

## 坑点

1. **9-slice 边框在 atlas 资源**：NGUI 的 border 存于 atlas 的 `UISpriteData`（按 spriteName 索引），**不在 widget 上**。写回会修改被多个 prefab 共享的 atlas 资源——**MVP 只读**：导出读入 `ImageNode.Border`，导入不写回。后续若要写回，需显式确认 + `AssetDatabase.SaveAssets`。注意 `UISpriteData` 的 border 是四个独立 int 字段 `borderLeft`/`borderRight`/`borderTop`/`borderBottom`（**非** `border` Vector4），映射到 `SchemaEdges(l,t,r,b)`。
2. **二进制预制件**：`.prefab` 是二进制序列化，**禁止文本解析**。读写用 `PrefabUtility.LoadPrefabContents(path)`→改实例→`PrefabUtility.SaveAsPrefabAsset`，结束 `UnloadPrefabContents`。
3. **UIButton/UIButtonScale 完整同步，tweenTarget 除外**：`NGUIButtonApplier` 同步 `BoxCollider.size`（含 z）+ `UIButton` 状态色/状态 sprite/`duration`/`pixelSnap`/`dragHighlight` + `UIButtonScale` 状态缩放/`duration`；两组件缺失时 `Apply` 会 `AddComponent` 补齐（button 预制件的交互反馈依赖它们）。**唯一排除的字段是 `tweenTarget`**（`UIButton` 为 `GameObject`、`UIButtonScale` 为 `Transform`）：NGUI 源码里两者在 `Awake`/`Start` 对 null tweenTarget 均自解析为自身，留空即可在导入后自动补全，故不纳入 Props——当前设计只支持 tweenTarget 指向按钮自身根节点的场景。历史上本工程一度认为 button 根无 UIButton（仅 `BoxCollider`+`UIEventListener`）而不同步 UIButton 字段，该假设已被证伪（`m_Button_Mid01` 等实际预制件根节点确实挂了 UIButton/UIButtonScale，回导入若不同步会丢失点击视觉反馈），现按本条为准。
4. **资源 GUID 解析**：导入时 `AssetDatabase.GUIDToAssetPath(ref)`→`LoadAssetAtPath<T>`。atlas 用 `UIAtlas`，TTF 用 `Font`，bitmap 用 `UIFont`。
5. **NGUI 命名空间**：默认全局命名空间。若工程内 NGUI 有命名空间，`Assets/Editor/UISync/Adapter/NGUI/*` 需补 `using`。
6. **项目自定义 wrapper 仍不纳入同步**：实际 button 预制件可能还挂项目自定义 MonoBehaviour（如 `UIEventListener` 带 `bPlayBtnMusic`/`bBtnClick`/`bEnableBtnCD` 等项目特有字段）——这些非 NGUI 标准字段，MVP 不纳入同步。注意 `UIButtonScale` **已纳入同步**（见坑点3），不再属于本条排除范围；只有 `UIEventListener` 之类的项目自定义 wrapper 才继续排除。需要时在新 Applier 的 Props 里扩展。
7. **UISyncMetadata 是 Editor MonoBehaviour**：`UISyncMetadata` 位于 `Assets/Editor/UISync/` 下，Unity 不允许把 Editor 程序集的 MonoBehaviour `AddComponent` 到场景/预制件实例 GO（`Undo.AddComponent` 返回 null）。`MetadataStore.Write` 已容错降级（场景实例跳过写入 + warning）。GUID 在 `ComponentNode.Metadata` 层跨端保留（铁律7本质），场景临时实例销毁后无副作用。若需让 metadata 真正持久挂载，须把 `UISyncMetadata.cs` 移出 Editor 文件夹到非 Editor 程序集。
8. **切图导出优先复制源切图，抠图仅兜底**：本工程把打包前的原始独立切图 `{spriteName}.png` 保留在与 UIAtlas prefab **同目录**下。`ExportSpriteSheet.ExportSprite` 先走 `TryCopySourceSprite`（定位同目录源切图 → 幂等复制到 `Assets/Editor/UISync/Exports/Sprites/{atlasGuid}/{spriteName}.png` → `ImportAsset`），**只有源切图不存在时才从打包 atlas 抠图**。原因：从打包图集纹理 `GetPixels`/`ReadPixels`+`EncodeToPNG` 回读会产生黑底（预乘 alpha / 压缩格式回读）、相邻精灵溢出（打包 padding），还会丢失 NGUI 打包时 trim 掉的透明边——尺寸与逻辑显示尺寸不符。源切图是作者原始像素，无损无瑕疵、尺寸即显示尺寸，双向同步下最稳妥。
   - **抠图兜底路径的坐标翻转**：NGUI atlas 用 OpenGL 风格 y 朝上、原点左下；PNG 用屏幕风格 y 朝下、原点左上。抠图时必须翻 y：`pngY = texHeight - spriteY - spriteHeight`。不可读纹理（`isReadable=false`）走 `RenderTexture`+`ReadPixels` 兜底。
   - **幂等**：源复制与抠图两条路径均比对 mtime——目标 PNG 已存在且不旧于源（源切图文件 / atlas 资产文件）则跳过。
9. **Container 兜底**：根节点未被任何 `IComponentApplier.Detect` 命中时（如 `m_Button_` 前缀但根无 `BoxCollider` 的复合/容器型预制件——`m_Button_DropdownList01`/`AwardList`/`TabListV` 等），导出不再抛「未注册的组件 Mapper: Unknown」，而是落到 `ContainerMapper`（`ComponentType="Container"`），搬运根字段 + Props + Metadata + 子树。`NGUISourceReader` 已按思路一**递归整棵子树**（见坑点11），Container 亦得完整子树，不再是稀疏 `children=0`。回程导入 `NGUIAdapter.ApplyComponent` 查不到 `"Container"` applier 会安全跳过（仅 warning），无需注册 Container applier。
10. **根挂载 widget 不导出会丢切图（root-* 角色机制）**：部分预制件（如 `m_Button_Mid01`）背景 `UISprite`/文本 `UILabel` **直接挂组件根 GO**（与 BoxCollider/UIButton/UIButtonScale 同级），不是子节点。旧版 `NGUISourceReader` 只读直接子 widget，根挂载背景不产出 ImageNode → **导出无切图**（此坑的实际症状）。修复（保结构无损方案）：
    - **读**：`NGUISourceReader.Read` 在直接子循环后额外读 `root.GetComponent<UISprite>()`/`<UILabel>()`，命中则建 ImageNode/TextNode 并标 `UINode.Role`（`UINodeRole.RootBackground`="root-background" / `RootLabel`="root-label"），作为 PrimitiveChild 加入。ImageNode 仍触发 `ExportSpriteSheet` 导出 PNG（同坑点8）。
    - **写回**：`ComponentBuilder.Build` 遍历子节点时，`role==root-background/root-label` 的调 `adapter.ApplyRootWidget(child, root, ctx)`（`IsRootWidget` 判定），其余走 `BuilderFactory.Get(Kind).Build`。`NGUIAdapter.ApplyRootWidget` 对根 GO **get-or-AddComponent** `UISprite`/`UILabel` 后复用 `WriteSpriteFields`/`WriteLabelFields`+`NGUIFieldIO.WriteNodeBase` 写字段——**不新建子 GO**，保持根挂载结构与原预制件一致。`StubFigmaAdapter.ApplyRootWidget` 桩实现记为子 StubNode。
    - **wire 契约**：`role` 是纯新增可空字段（`UINode.Role` C# 侧 `NullValueHandling.Ignore`；TS `schema.ts` `UINodeBase.role?: string`），`SCHEMA_VERSION=1` 未 bump（纯新增未改语义）。
    - **Figma 侧也按 role 分发（双层结构，见 figma-plugin.md「role 字段 Figma 侧按角色分发」）**：TS `ComponentBuilder.build` **不复用 `buildChildren`**（无 role 感知），逐子判断——`role==='root-background'` → `FigmaAdapter.applyRootWidget` 把切图落成**组件根 Frame 自身的 IMAGE fill**（复用 `buildImagePaint` CROP 内联，**不新建独立子节点**）+ 写 `uisync_root_background` pluginData；`role==='root-label'` → 建独立 Text 子节点 + 打 `uisync_role='root-label'`；其余走 `BuilderFactory`。回程 `FigmaImporter` 读根 `uisync_root_background` 重建 `role:'root-background'` ImageNode、TEXT 读 `uisync_role` 恢复 `role:'root-label'`。**曾把 root-background 建成独立子图节点即为「三层结构」bug（`m_Button_Mid01` 症状）**——修复后是双层:根 Frame 承载背景 + 唯一子节点是 root-label 文本。
11. **递归子树读取（思路一）**：`NGUISourceReader.ReadNode(GameObject)` 递归读整棵子树——挂 UISprite→ImageNode / 挂 UILabel→TextNode / 无 widget→FrameNode，每个 GO 的直接子 GO 递归填入 `node.Children`，层级与 Unity 1:1。**任意 Kind 均可带子节点**，无需新增 UINodeKind、`SCHEMA_VERSION` 保持 1（纯新增未改语义）。关键差异——**挂 UISprite 又有子节点的中间层 GO**：Figma 侧 `FigmaAdapter.createImage` 检测 `node.children` 非空时改建 **Frame-with-IMAGE-fill**（`clipsContent=false`）而非 Rectangle（Rectangle 不能 `appendChild`，Frame 支持 IMAGE fill + 子节点）；回程 `FigmaImporter.readNode` 把「带 `uisync_image` pluginData 的 FRAME」也识别为 ImageNode 并递归子树。**Text 双端不对称**：C# `TextBuilder` 递归（Unity UILabel GO 可挂真实子 GO）；TS `TextBuilder` 不递归——Figma Text 是叶子无法 `appendChild`，故 **text-with-children 在 Figma 侧不渲染**（已知边界，Schema 层仍无损保留 children）。
