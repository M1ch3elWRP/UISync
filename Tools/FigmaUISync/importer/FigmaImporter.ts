// FigmaImporter：Figma 选中节点 → Schema ComponentNode JSON（从 Figma 导出）。
// 读 Frame 根的 pluginData（uisync_meta/uisync_component）恢复 Metadata/Props，
// 递归遍历子树 Rectangle/带 uisync_image 的 Frame→ImageNode、Text→TextNode、
// 纯 Frame→FrameNode（从 pluginData 恢复 atlas/font 等）。与 C# UnityExporter 对偶。
// schema 的 ImageNode/TextNode/FrameNode 与 Figma 全局 SceneNode 同名，全部起别名，
// 避免 `node as TextNode` 误解析为 schema 类型（读不到 characters/rotation 等 Figma 字段）。
import { ComponentNode, ImageNode as SchemaImageNode, TextNode as SchemaTextNode, FrameNode as SchemaFrameNode, UINode, Metadata, SchemaColor } from '../schema';

function readPluginData(n: BaseNode, key: string): any | null {
  const raw = n.getPluginData(key);
  if (!raw) return null;
  try { return JSON.parse(raw); } catch { return null; }
}

function colorFromNode(n: BaseNode, alpha = 1): SchemaColor {
  // 取首个 SOLID fill；无则白
  const fills = (n as any).fills as ReadonlyArray<any> | undefined;
  if (fills && fills.length && fills[0].type === 'SOLID') {
    const c = fills[0].color;
    return { r: c.r, g: c.g, b: c.b, a: fills[0].opacity != null ? fills[0].opacity : alpha };
  }
  return { r: 1, g: 1, b: 1, a: alpha };
}

// 递归读取一个 Figma 节点为 UINode。思路一：
// - RECTANGLE，或带 uisync_image pluginData 的 FRAME（有子节点的图）→ ImageNode（子节点递归填 children）
// - TEXT → TextNode（Figma text 为叶子，不递归）
// - 其余 FRAME（无 uisync_image）→ FrameNode 容器（子节点递归填 children）
function readNode(node: SceneNode): UINode | null {
  const imgInfo = readPluginData(node, 'uisync_image');
  const isImage = node.type === 'RECTANGLE' || (node.type === 'FRAME' && !!imgInfo);
  if (isImage) {
    const info = imgInfo || {};
    const base = info.base || {};
    const g = node as RectangleNode | FrameNode;
    // 节点在 Figma 侧一律为 NGUI display 尺寸(Simple 与 Sliced 相同，见 FigmaAdapter.createImage)，
    // 回 Unity 直接用节点 x/y/width/height 即可，无需从 slice9 反推尺寸。
    const img: SchemaImageNode = {
      kind: 'Image',
      name: g.name,
      x: g.x, y: g.y, width: g.width, height: g.height,
      pivot: base.pivot ?? 4, depth: base.depth ?? 0,
      rotationZ: base.rotationZ ?? g.rotation,
      scaleX: base.scaleX ?? 1, scaleY: base.scaleY ?? 1,
      color: colorFromNode(g),
      visible: g.visible,
      atlasRef: info.atlasRef,
      spriteName: info.spriteName,
      spriteType: info.spriteType ?? 0,
      flip: info.flip ?? 0,
      fillCenter: info.fillCenter ?? true,
      border: info.border ?? undefined,
    };
    const kids = readChildrenOf(node);
    if (kids.length) img.children = kids;
    return img;
  }
  if (node.type === 'TEXT') {
    const t = node as TextNode;
    const info = readPluginData(t, 'uisync_text') || {};
    const base = info.base || {};
    const txt: SchemaTextNode = {
      kind: 'Text',
      name: t.name,
      x: t.x, y: t.y, width: t.width, height: t.height,
      pivot: base.pivot ?? 4, depth: base.depth ?? 0,
      rotationZ: base.rotationZ ?? t.rotation,
      scaleX: base.scaleX ?? 1, scaleY: base.scaleY ?? 1,
      color: colorFromNode(t),
      visible: t.visible,
      text: t.characters,
      fontRef: info.fontRef,
      fontSize: (t as any).fontSize as number,
      fontStyle: info.fontStyle ?? 0,
      alignment: info.alignment ?? 0,
      effectStyle: info.effectStyle ?? 0,
      effectColor: info.effectColor ?? { r: 0, g: 0, b: 0, a: 1 },
      effectDistance: info.effectDistance ?? { x: 0, y: 0 },
      overflow: info.overflow ?? 0,
      maxLineCount: info.maxLineCount ?? 0,
      applyGradient: info.applyGradient ?? false,
      gradientTop: info.gradientTop ?? { r: 1, g: 1, b: 1, a: 1 },
      gradientBottom: info.gradientBottom ?? { r: 0, g: 0, b: 0, a: 1 },
    };
    // root-label：Figma 侧作为根 Frame 下独立 Text 子节点，打了 uisync_role 标记，
    // 回程恢复 role 让 C# ComponentBuilder 走 ApplyRootWidget 写回组件根 GO（field-mapping 坑点10）。
    const roleTag = t.getPluginData('uisync_role');
    if (roleTag === 'root-label') txt.role = 'root-label';
    return txt;
  }
  if (node.type === 'FRAME') {
    const g = node as FrameNode;
    const frame: SchemaFrameNode = {
      kind: 'Frame',
      name: g.name,
      x: g.x, y: g.y, width: g.width, height: g.height,
      pivot: 4, depth: 0, rotationZ: g.rotation, scaleX: 1, scaleY: 1,
      color: { r: 1, g: 1, b: 1, a: 1 },
      visible: g.visible,
      layout: 0,
    };
    const kids = readChildrenOf(node);
    if (kids.length) frame.children = kids;
    return frame;
  }
  return null;
}

function readChildrenOf(node: SceneNode): UINode[] {
  const out: UINode[] = [];
  const kids = (node as any).children as ReadonlyArray<SceneNode> | undefined;
  if (!kids) return out;
  for (const child of kids) {
    const n = readNode(child);
    if (n) out.push(n);
  }
  return out;
}

export function importFromFigma(root: FrameNode): ComponentNode {
  const meta = readPluginData(root, 'uisync_meta') as Metadata | null;
  const compInfo = readPluginData(root, 'uisync_component');
  const componentType = (compInfo && compInfo.componentType) || 'Unknown';
  const variant = compInfo ? compInfo.variant : undefined;
  const props = compInfo ? compInfo.props : undefined;

  const children: UINode[] = [];
  // root-background：Figma 侧被提升为组件根 Frame 自身的 IMAGE fill（双层结构，无独立子节点），
  // 非视觉字段存在 uisync_root_background pluginData。回程从中重建 role='root-background' 的
  // ImageNode，C# ComponentBuilder 见 role 走 ApplyRootWidget 把 widget 写回根 GO（field-mapping 坑点10）。
  const rootBg = readPluginData(root, 'uisync_root_background');
  if (rootBg) {
    const bgBase = rootBg.base || {};
    const bg: SchemaImageNode = {
      kind: 'Image',
      role: 'root-background',
      name: rootBg.name || root.name,
      x: rootBg.x ?? 0, y: rootBg.y ?? 0,
      width: rootBg.width ?? root.width, height: rootBg.height ?? root.height,
      pivot: bgBase.pivot ?? 4, depth: bgBase.depth ?? 0,
      rotationZ: bgBase.rotationZ ?? 0,
      scaleX: bgBase.scaleX ?? 1, scaleY: bgBase.scaleY ?? 1,
      color: rootBg.color ?? { r: 1, g: 1, b: 1, a: 1 },
      visible: rootBg.visible ?? true,
      atlasRef: rootBg.atlasRef,
      spriteName: rootBg.spriteName,
      spriteType: rootBg.spriteType ?? 0,
      flip: rootBg.flip ?? 0,
      fillCenter: rootBg.fillCenter ?? true,
      border: rootBg.border ?? undefined,
    };
    children.push(bg);
  }
  for (const c of readChildrenOf(root)) children.push(c);

  const comp: ComponentNode = {
    kind: 'Component',
    name: root.name,
    x: root.x, y: root.y, width: root.width, height: root.height,
    pivot: 4, depth: 0, rotationZ: root.rotation, scaleX: 1, scaleY: 1,
    color: { r: 1, g: 1, b: 1, a: 1 },
    visible: root.visible,
    componentType,
    variant,
    props,
    children: children.length ? children : undefined,
    metadata: meta || undefined,
  };
  return comp;
}
