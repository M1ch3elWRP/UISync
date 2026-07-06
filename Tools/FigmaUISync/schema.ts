// UI Schema 的 TypeScript 镜像。与 C# 侧 MLBB.UISync.Schema + JsonSerializer
// 共享同一 wire format（kind 判别多态）。这是两侧唯一的契约。
// 修改本文件必须同步修改 C# 侧 Schema/*。

export type UINodeKind = 'Frame' | 'Image' | 'Text' | 'Component';
export type SchemaPivot = 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8;
export type SchemaSpriteType = 0 | 1 | 2 | 3 | 4; // Simple/Sliced/Tiled/Filled/Advanced
export type SchemaFlip = 0 | 1 | 2 | 3;
export type SchemaFontStyle = 0 | 1 | 2 | 3;
export type SchemaAlignment = 0 | 1 | 2 | 3 | 4; // Left/Center/Right/Justified/Automatic(按 pivot 解析)
export type SchemaEffectStyle = 0 | 1 | 2 | 3;
export type SchemaOverflow = 0 | 1 | 2 | 3;

export interface SchemaColor { r: number; g: number; b: number; a: number; }
export interface SchemaVec2 { x: number; y: number; }
export interface SchemaEdges { l: number; t: number; r: number; b: number; }

export interface Metadata {
  componentId?: string;
  variant?: string;
  unityPrefab?: string;
  guid: string;
  sourceHints?: { [key: string]: string };
}

// UINode 基类字段（TS 用联合类型 + kind 判别）
export interface UINodeBase {
  kind: UINodeKind;
  name: string;
  x: number;
  y: number;
  width: number;
  height: number;
  pivot: SchemaPivot;
  depth: number;
  rotationZ: number;
  scaleX: number;
  scaleY: number;
  color: SchemaColor;
  visible: boolean;
  // 角色标记。空=普通子节点；'root-background'/'root-label' 表示该 widget 原本挂在
  // Component 根 GO 上（如 m_Button_Mid01 背景切图/文本），回 Unity 时写回根节点而非新建子节点。
  role?: string;
  children?: UINode[];
  metadata?: Metadata;
}

export interface FrameNode extends UINodeBase {
  kind: 'Frame';
  layout: number; // 0 None/1 H/2 V/3 Grid
  padding?: SchemaEdges;
  spacingX?: number;
  spacingY?: number;
}

export interface ImageNode extends UINodeBase {
  kind: 'Image';
  atlasRef?: string;
  spriteName?: string;
  spritePngPath?: string; // 相对 Assets 路径，人肉排查用
  spritePngData?: string; // base64 PNG bytes，Figma 沙箱不能读磁盘所以内联
  spriteType: SchemaSpriteType;
  flip: SchemaFlip;
  fillCenter: boolean;
  border?: SchemaEdges; // 只读，回 Unity 无损
}

export interface TextNode extends UINodeBase {
  kind: 'Text';
  text: string;
  fontRef?: string;
  fontSize: number;
  fontStyle: SchemaFontStyle;
  alignment: SchemaAlignment;
  effectStyle: SchemaEffectStyle;
  effectColor: SchemaColor;
  effectDistance: SchemaVec2;
  overflow: SchemaOverflow;
  maxLineCount: number;
  applyGradient: boolean;
  gradientTop: SchemaColor;
  gradientBottom: SchemaColor;
}

export interface ComponentNode extends UINodeBase {
  kind: 'Component';
  componentType: string;
  variant?: string;
  // 透传自 C# 侧 IComponentApplier.Read，TS 端不解析具体键名，仅整体存取 pluginData
  // (uisync_component) 并原样回传，供 Unity 导入侧还原。当 componentType==='Button' 时，
  // 由 Assets/Editor/UISync/Adapter/NGUI/NGUIButtonApplier.cs 写入，当前键集合：
  //   boxColliderSize: {w,h,d}                              <- BoxCollider.size
  //   hoverColor / pressedColor / disabledColor: SchemaColor <- UIButton.hover/pressed/disabledColor
  //   duration: number                                        <- UIButton.duration
  //   hoverSprite / pressedSprite / disabledSprite: string    <- UIButton.*Sprite
  //   pixelSnap / dragHighlight: boolean                      <- UIButton.*
  //   scaleHover / scalePressed: {x,y,z}                      <- UIButtonScale.hover/pressed
  //   scaleDuration: number                                   <- UIButtonScale.duration（故意与 UIButton.duration 分开命名）
  // 不含 tweenTarget（UIButton 为 GameObject / UIButtonScale 为 Transform）：两者在 NGUI
  // 的 Awake/Start 对 null tweenTarget 均自解析为自身，当前仅支持 tweenTarget 指向按钮
  // 自身根节点的场景，无需序列化引用关系。详见 .claude/skills/domain/ui-sync/references/field-mapping.md「Button」。
  props?: { [key: string]: any };
}

export type UINode = FrameNode | ImageNode | TextNode | ComponentNode;

export interface SchemaEnvelope {
  schemaVersion: number;
  root: ComponentNode;
}

export const SCHEMA_VERSION = 1;
