# UI Sync 扩展指南

> 加载时机：新增同步组件 / 新增节点类型 / 新增源端时阅读。每节带清单与示例。

## 通用原则

- 扩展 = **加文件 + 注册点加一行**。核心文件（Schema/Builder/Serializer/Importer/Exporter 流程）不动。
- C# 与 TS 两侧契约同步：Schema 字段、枚举、`kind` 判别、`schemaVersion`。
- 每加一个组件/节点，补一条 round-trip 自检分支（见文末）。

---

## 一、新增同步组件（Input/Dialog/Card/Toggle/Slider...）

组件 = 高层控件，由 Frame/Image/Text 原始子树 + 组件专属 Props 组成。Builder 不感知它。

### 清单（以 Toggle 为例）

1. **定 Schema Props 契约**（写进 ComponentNode.Props，`Dictionary<string,JToken>`）：
   - Toggle 需要什么？例：`isOn`(bool)、`toggleGroup`(string|null)、`stateSprite`(switch 的 sprite 名)。
   - 在 `references/field-mapping.md` 追加该组件的 NGUI↔Props 映射表。

2. **加 `IComponentApplier`（源侧，NGUI）**——`Assets/Editor/UISync/Adapter/NGUI/NGUIToggleApplier.cs`：
   - `ComponentType` => "Toggle"
   - `Detect(GameObject)` => 优先 `root.GetComponent<UIToggle>() != null`；若项目同类控件根上无目标组件（参考 Button 的做法：名字前缀 + 必备根组件双信号），按实际预制体特征定识别规则
   - `Read(root, props)` => 读 UIToggle 字段进 props
   - `Apply(root, compNode)` => 从 props 重建 UIToggle（子节点已建后调用，便于定位 target）
   - 参考 `NGUIButtonApplier.cs` 的结构：Button 现同步 `BoxCollider.size`（含 z）+ `UIButton` 状态色/状态 sprite/`duration`/`pixelSnap`/`dragHighlight` + `UIButtonScale` 状态缩放/`duration`，但 `tweenTarget` 不纳入 Props（自解析为自身，见 field-mapping.md 坑点3）。新组件按实际 NGUI 字段定 Props，避免虚构字段（铁律1：以源码/预制件实际为准）

3. **注册 Applier**——`Assets/Editor/UISync/Adapter/NGUI/NGUIRegistration.cs` 静态构造加一行：
   ```csharp
   ComponentApplierRegistry.Register(new NGUIToggleApplier());
   ```

4. **加 `IComponentMapper`（源无关）**——`Assets/Editor/UISync/Mapper/ToggleMapper.cs`：
   - `ComponentType` => "Toggle"
   - `Compose(ComponentSource)` => 组装 ComponentNode（搬根字段 + Props + 子节点）
   - `Decompose(ComponentNode)` => 返回 children
   - 参考 `ButtonMapper.cs`（Button 的 Compose 几乎是纯搬运）

5. **注册 Mapper**——`Assets/Editor/UISync/UISyncRegistration.cs` 静态构造加一行：
   ```csharp
   ComponentMapperRegistry.Register(new ToggleMapper());
   ```

6. **NGUISourceReader 自动识别**——`NGUISourceReader.Read` 已用 `ComponentApplierRegistry.Detect(root)`，新 Applier 注册后自动生效，无需改 Reader。但 Reader 的子节点读取逻辑（UISprite→background、UILabel→label）若 Toggle 有特殊子角色（如 checkmark sprite），需在 `NGUISourceReader.Read` 补 role 识别——**这是唯一可能要动的非核心文件**，仅加 role 分支，不改流程。

7. **Figma 侧**：Applier 的 Props 在 Figma 无对应概念，`FigmaAdapter.applyComponent` 已把 componentType+Props 透传到 `setPluginData('uisync_component')`，回程 `FigmaImporter` 读回——**自动无损，无需改 Figma 代码**（除非要在 Figma 可视化 toggle 状态，那是后续增强）。

8. **自检**——`Tests/RoundTripButtonTest.cs` 仿照加一个 `BuildSampleToggle()` + 用例，或用真实 Toggle 预制件跑 Prefab 闭环。

### 不改
- Schema/、Builder/、Serializer/、Importer/Exporter 流程、Adapter/NGUI/NGUIAdapter.cs、Figma 插件核心。

---

## 二、新增 Schema 节点类型（ScrollView/ListView...）

节点类型 = 新的 `UINodeKind`，与 Frame/Image/Text/Component 平级。这是较大改动，但仍走工厂。

### 清单（以 ScrollView 为例）

1. **Schema**——`Assets/Editor/UISync/Schema/ScrollViewNode.cs`：
   ```csharp
   public sealed class ScrollViewNode : UINode {
       [JsonProperty("kind")] public override UINodeKind Kind => UINodeKind.ScrollView;
       [JsonProperty("contentDirection")] public int ContentDirection; // 0 V / 1 H
       // ...
   }
   ```
   - `Schema/UINode.cs` 的 `UINodeKind` 枚举加 `ScrollView = 4`。

2. **Serializer**——`Assets/Editor/UISync/Serializer/UINodeConverter.ReadJson` 的 switch 加 `case UINodeKind.ScrollView: node = new ScrollViewNode(); break;`。

3. **Builder**——`Assets/Editor/UISync/Builder/ScrollViewBuilder.cs` + `BuilderFactory._builders` 加注册。

4. **Adapter 原始方法**——`IBuilderAdapter` 加 `object CreateScrollView(ScrollViewNode, parentHandle, ctx)`；`NGUIAdapter` 实现（创建 UIScrollView 等）；`StubFigmaAdapter` 桩实现；TS `IBuilderAdapter`/`FigmaAdapter` 同步。

5. **TS 镜像**——`Tools/FigmaUISync/schema.ts` 加类型 + `UINodeKind`；`serializer/jsonSerializer.ts` 的 `instantiateNode` 加 case；`builder/Builder.ts` 加 Builder + Factory 注册。

6. **schemaVersion**：若新 kind 是纯新增，不必 bump 主版本（旧 JSON 不会含此 kind）；但要在两侧 `kind` 枚举同步。

### 不改
- Importer/Exporter 流程、Mapper（ScrollView 若当原始节点而非高层组件，不经 Mapper）。

---

## 三、新增源端 Adapter（uGUI/UIToolkit）

源端 = 新的渲染后端。Schema/Builder/Mapper 全部复用，只加 Adapter + Reader。

### 清单（以 uGUI 为例）

1. **加 `IBuilderAdapter`**——`Assets/Editor/UISync/Adapter/UGUI/UGUIAdapter.cs`：
   - 实现 `CreateContainer/CreateImage/CreateText/ApplyMetadata/ApplyComponent`。
   - Image→`Image` 组件 + sprite by GUID；Text→`Text`/`TMP_Text`；Container→空 GO/RectTransform。
   - 字段映射自写（uGUI 的 anchor/sizeDelta 与 NGUI 的 width/height 语义不同，需在本 Adapter 内翻译）。

2. **加 `IComponentSourceReader`**——`Assets/Editor/UISync/Adapter/UGUI/UGUISourceReader.cs`，产出 `ComponentSource`。

3. **加组件 Applier**——`UGUIButtonApplier` 等（uGUI Button = `Button` + `Image` + `Text`，与 NGUI 不同）。注册到 `ComponentApplierRegistry`。

4. **注册 Adapter**——`AdapterFactory.Register(TargetPlatform.UnityUGUI, () => new UGUIAdapter())`；`TargetPlatform` 枚举加 `UnityUGUI`。放一个 `[InitializeOnLoad]` 的 `UGUIRegistration.cs`。

5. **Importer/Exporter**——`UnityExporter`/`UnityImporter` 当前硬调 `NGUISourceReader`/`AdapterFactory.Create(UnityNGUI)`。新增源时把这两个方法参数化（加 `TargetPlatform`/`IComponentSourceReader` 入参），**或**加 `UGUIExporter`/`UGUIImporter` 薄包装。优先参数化以避免类爆炸。

6. **Figma 侧无需改**（FigmaAdapter 与源无关，已能消费任意 Schema）。

### 不改
- Schema/、Builder/、Mapper/、Serializer/、Figma 插件。

---

## 四、自检分支模板

每加一个组件/节点，在 `Tests/RoundTripButtonTest.cs` 加对应用例，或新建 `RoundTripXxxTest.cs`。最小模板：

```csharp
public static bool Test_XxxSchemaRoundTrip() {
    var original = BuildSampleXxx();           // 手建 ComponentNode
    string json = JsonSerializer.ToJson(original);
    var back = JsonSerializer.FromJson(json);
    string json2 = JsonSerializer.ToJson(back);
    return Normalize(json) == Normalize(json2)   // 无损
        && back.ComponentType == "Xxx"
        && /* 字段断言 */;
}
```

Prefab 闭环：选中真实预制件 → `UnityExporter.Export` → `ToJson` → `FromJson` → `UnityImporter.Import` → 用 `SerializedObject`/属性断言关键字段 + `ComponentNode.Metadata.Guid` 一致（在 Schema 层校验；场景实例上的 `UISyncMetadata` 因 Editor 限制可能挂不上，见 field-mapping 坑点7） + 二次 JSON 稳定。

---

## 决策提示

- **组件 vs 节点类型**：若该控件由 Frame/Image/Text 组合 + 专属配置 → 高层组件（走 Mapper+Applier）。若它是新的原始可绘制单元（如 ScrollView 容器）→ 节点类型（走 Builder+Adapter 原始方法）。两者也可组合（ScrollView 是节点，内含 Button 子组件）。
- **Figma 视觉**：MVP 不追求 Figma 视觉还原，只求 schema 层无损。新增组件时把组件专属数据存 `setPluginData`，回 Unity 无损即可。要可视化再单独增强 `FigmaAdapter`。
- **遇到字段对不上**：先查 `references/field-mapping.md` 的 NGUI 字段名与枚举映射；九宫格边框在 atlas 资源（非 widget）是常见坑。
