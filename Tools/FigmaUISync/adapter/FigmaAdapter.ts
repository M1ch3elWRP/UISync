// IBuilderAdapter 的 Figma 实现。与 C# NGUIAdapter 对齐：是 Figma 侧唯一知道
// Figma API 的类。Image 用真实 PNG 切图（base64 内联进 JSON，沙箱不读磁盘）；
// Text 按 SchemaAlignment 映射 textAlignHorizontal，pivot=Center 时居中父容器；
// Metadata/Props 存 setPluginData；字体用 Inter 占位（fontRef 存 pluginData）。
import { UINode, ImageNode, TextNode, ComponentNode, Metadata, SchemaColor, SchemaPivot } from '../schema';

export interface BuildCtx {
  parent: BaseNode | null;
  root: BaseNode | null;
  component: ComponentNode | null;
}

export interface IBuilderAdapter {
  createContainer(node: UINode, parent: BaseNode | null, ctx: BuildCtx): BaseNode;
  createImage(node: ImageNode, parent: BaseNode | null, ctx: BuildCtx): BaseNode;
  createText(node: TextNode, parent: BaseNode | null, ctx: BuildCtx): BaseNode;
  // root-* 角色：把「直接挂在组件根 GO 上」的 widget 落到组件根本身而非新建独立子节点，
  // 与 C# NGUIAdapter.ApplyRootWidget 对偶。root-background 作为根 IMAGE fill（保双层结构），
  // root-label 仍需独立 Text 子节点（Figma Frame 不能是 Text）。
  applyRootWidget(node: UINode, root: BaseNode, ctx: BuildCtx): void;
  applyMetadata(root: BaseNode, meta: Metadata): void;
  applyComponent(root: BaseNode, comp: ComponentNode): void;
  getRootHandle(): BaseNode | null;
}

function toFigmaColor(c: SchemaColor) {
  return { r: c.r, g: c.g, b: c.b };
}

// NGUI pivot 枚举到「widget 中心相对 transform 位置的偏移」映射（y-up 语义）。
// pivot 是 widget 的锚点；transform 位置 = 锚点位置；中心 = transform + offset。
// TopLeft: 锚在左上 → 中心向右下偏 (w/2, -h/2)。Center: 锚在中心 → 偏移 0。
function pivotCenterOffset(pivot: SchemaPivot, w: number, h: number): { cx: number; cy: number } {
  switch (pivot) {
    case 0: return { cx: w / 2, cy: -h / 2 };   // TopLeft
    case 1: return { cx: 0, cy: -h / 2 };        // Top
    case 2: return { cx: -w / 2, cy: -h / 2 };   // TopRight
    case 3: return { cx: w / 2, cy: 0 };         // Left
    case 4: return { cx: 0, cy: 0 };             // Center
    case 5: return { cx: -w / 2, cy: 0 };        // Right
    case 6: return { cx: w / 2, cy: h / 2 };     // BottomLeft
    case 7: return { cx: 0, cy: h / 2 };         // Bottom
    case 8: return { cx: -w / 2, cy: h / 2 };    // BottomRight
    default: return { cx: 0, cy: 0 };
  }
}

// NGUIText.Alignment.Automatic 的实际对齐由 pivot 决定（对齐 UILabel.alignmentByPivot）：
// 左列 pivot（TopLeft/Left/BottomLeft=0/3/6）→ LEFT；右列（TopRight/Right/BottomRight=2/5/8）→ RIGHT；
// 中列（Top/Center/Bottom=1/4/7）→ CENTER。
function alignByPivot(pivot: SchemaPivot): 'LEFT' | 'CENTER' | 'RIGHT' {
  if (pivot === 0 || pivot === 3 || pivot === 6) return 'LEFT';
  if (pivot === 2 || pivot === 5 || pivot === 8) return 'RIGHT';
  return 'CENTER';
}

// NGUI 坐标（y-up，transform 位置 = pivot 锚点，相对父 pivot）→ Figma 坐标（y-down，左上角，相对父左上）。
// 假设父 pivot = Center（NGUI 容器常见），父在 Figma 0,0 size PW×PH。
function nguiToFigmaPos(node: UINode, parentW: number, parentH: number): { x: number; y: number } {
  const w = node.width || 0;
  const h = node.height || 0;
  const { cx, cy } = pivotCenterOffset(node.pivot, w, h);
  // widget 中心在父空间（y-up，父中心原点）：(node.x + cx, node.y + cy)
  // 翻 y → Figma 父中心 (PW/2, PH/2) 处：(PW/2 + node.x + cx, PH/2 - (node.y + cy))
  // 左上角再减 (w/2, h/2)
  const x = parentW / 2 + node.x + cx - w / 2;
  const y = parentH / 2 - (node.y + cy) - h / 2;
  return { x, y };
}

function parentSize(parent: BaseNode | null): { w: number; h: number } {
  if (!parent) return { w: 0, h: 0 };
  if ('width' in parent && 'height' in parent) {
    return { w: (parent as FrameNode).width, h: (parent as FrameNode).height };
  }
  return { w: 0, h: 0 };
}

// base64 → Uint8Array。优先用 Figma 内置 figma.base64Decode（沙箱原生支持），
// 不可用时回退手写解码。
function base64ToBytes(b64: string): Uint8Array {
  const w: any = (figma as any);
  if (w && typeof w.base64Decode === 'function') {
    return w.base64Decode(b64);
  }
  const lookup: number[] = [];
  for (let i = 0; i < 256; i++) lookup[i] = -1;
  const chars = 'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/';
  for (let i = 0; i < chars.length; i++) lookup[chars.charCodeAt(i)] = i;
  const clean = b64.replace(/=+$/g, '');
  const len = Math.floor(clean.length * 3 / 4);
  const out = new Uint8Array(len);
  let p = 0;
  for (let i = 0; i < clean.length; i += 4) {
    const a = lookup[clean.charCodeAt(i)] << 18
      | lookup[clean.charCodeAt(i + 1)] << 12
      | (lookup[clean.charCodeAt(i + 2)] ?? 0) << 6
      | (lookup[clean.charCodeAt(i + 3)] ?? 0);
    if (p < len) out[p++] = (a >> 16) & 0xff;
    if (p < len) out[p++] = (a >> 8) & 0xff;
    if (p < len) out[p++] = a & 0xff;
  }
  return out;
}

export class FigmaAdapter implements IBuilderAdapter {
  private root: BaseNode | null = null;

  // 把切图作为 IMAGE fill 写到目标节点（Rectangle/Frame 均可）。Simple 与 Sliced 统一：
  // display 尺寸 + CROP 单位矩阵，非等比拉伸铺满、显示全部像素（不用 FILL，避免等比裁边/留边）。
  // 无 spritePngData 时退回纯色。返回九宫格 border（Sliced 且有 border 时），否则 null。
  // createImage 与 applyRootWidget(root-background 写根 Frame fill) 共用此逻辑。
  private buildImagePaint(target: RectangleNode | FrameNode, node: ImageNode): { l: number; t: number; r: number; b: number } | null {
    let slice9: { l: number; t: number; r: number; b: number } | null = null;
    if (node.spritePngData) {
      try {
        const bytes = base64ToBytes(node.spritePngData);
        const img = figma.createImage(bytes);
        if (node.spriteType === 1 && !!node.border) {
          slice9 = { l: node.border.l, t: node.border.t, r: node.border.r, b: node.border.b };
        }
        target.fills = [{
          type: 'IMAGE',
          imageHash: img.hash,
          scaleMode: 'CROP',
          imageTransform: [[1, 0, 0], [0, 1, 0]],
        }];
      } catch (e) {
        target.fills = [{ type: 'SOLID', color: toFigmaColor(node.color), opacity: node.color.a }];
      }
    } else {
      target.fills = [{ type: 'SOLID', color: toFigmaColor(node.color), opacity: node.color.a }];
    }
    return slice9;
  }

  createContainer(node: UINode, parent: BaseNode | null, ctx: BuildCtx): BaseNode {
    const f = figma.createFrame();
    f.name = node.name || 'Container';
    // 根 Component 节点 width/height 常为 0（Button GO 无 UIWidget），用 BoxCollider size 兜底
    let w = node.width || 0;
    let h = node.height || 0;
    if ((w === 0 || h === 0) && ctx.component && ctx.component.props) {
      const bc = ctx.component.props.boxColliderSize as { w?: number; h?: number } | undefined;
      if (bc) {
        if (w === 0 && bc.w) w = bc.w;
        if (h === 0 && bc.h) h = bc.h;
      }
    }
    if (w === 0) w = 100;
    if (h === 0) h = 60;
    const ps = parentSize(parent);
    const pos = nguiToFigmaPos(node, ps.w, ps.h);
    f.x = pos.x;
    f.y = pos.y;
    f.resize(w, h);
    f.visible = node.visible;
    f.rotation = node.rotationZ;
    f.fills = [{ type: 'SOLID', color: { r: 0, g: 0, b: 0 }, opacity: 0 }];
    if (parent) parent.appendChild(f);
    if (!this.root) this.root = f;
    return f;
  }

  createImage(node: ImageNode, parent: BaseNode | null, _ctx: BuildCtx): BaseNode {
    const w = node.width || 100;
    const h = node.height || 100;
    const ps = parentSize(parent);
    const pos = nguiToFigmaPos(node, ps.w, ps.h);

    // 思路一：挂 UISprite 的 GO 若还有子节点，用 Frame 承载（Rectangle 不能有子节点，
    // 而 Frame 支持 IMAGE fill + appendChild），层级与 Unity 1:1 对齐。无子节点时仍用
    // Rectangle（更轻）。两者的 fill/尺寸/pluginData 逻辑完全一致，仅节点类型不同。
    const hasChildren = !!(node.children && node.children.length > 0);
    const r: RectangleNode | FrameNode = hasChildren ? figma.createFrame() : figma.createRectangle();
    if (hasChildren) {
      // Frame 默认 clipsContent=true 会裁掉溢出子节点；NGUI 不裁剪，保 1:1 视觉。
      (r as FrameNode).clipsContent = false;
    }
    r.visible = node.visible;
    r.rotation = node.rotationZ;

    // 节点尺寸/位置：**一律** NGUI display 尺寸（mWidth/mHeight），Simple 与 Sliced 完全相同，
    // 与 Unity 各节点一致。用户要求「图的大小肯定是一样的」——不因九宫格改节点尺寸。
    // 原始 PNG 切图作为 fill 内联（字节不重采样，保留原切图）。九宫格边框缩放由用户在
    // Figma 侧「9-Slice Scaling (New)」插件手动完成——插件按节点名 [9slice L T R B] 标记 +
    // slice9 pluginData 里的 border 做九宫格，不改变节点 display 尺寸。
    r.resize(w, h);
    r.x = pos.x;
    r.y = pos.y;
    // fill 逻辑抽到 buildImagePaint，root-background 走 applyRootWidget 时复用同一套 CROP 内联。
    const slice9 = this.buildImagePaint(r, node);

    // 节点名带 9-slice 标记：选中后在「9-Slice Scaling (New)」插件里按 L/T/R/B 填 px 值。
    if (slice9) {
      r.name = `${node.name || 'Image'} [9slice L${slice9.l} T${slice9.t} R${slice9.r} B${slice9.b}]`;
    } else {
      r.name = node.name || 'Image';
    }

    r.setPluginData('uisync_image', JSON.stringify({
      base: { pivot: node.pivot, depth: node.depth, scaleX: node.scaleX, scaleY: node.scaleY, rotationZ: node.rotationZ },
      atlasRef: node.atlasRef || '',
      spriteName: node.spriteName || '',
      spriteType: node.spriteType,
      flip: node.flip,
      fillCenter: node.fillCenter,
      border: node.border || null,
      // 节点已是 display 尺寸，displayW/H 与节点等大；保留供回程与手动插件流程参考。
      slice9: slice9 ? { border: slice9, displayW: w, displayH: h } : null,
    }));
    if (parent) parent.appendChild(r);
    if (!this.root) this.root = r;
    return r;
  }

  createText(node: TextNode, parent: BaseNode | null, _ctx: BuildCtx): BaseNode {
    const t = figma.createText();
    t.name = node.name || 'Label';
    const w = node.width || 100;
    const h = node.height || node.fontSize || 16;
    const ps = parentSize(parent);
    const pos = nguiToFigmaPos(node, ps.w, ps.h);
    t.x = pos.x;
    t.y = pos.y;
    t.resize(w, h);
    t.visible = node.visible;
    t.rotation = node.rotationZ;
    t.fontSize = node.fontSize;
    t.characters = node.text || '';
    t.fills = [{ type: 'SOLID', color: toFigmaColor(node.color), opacity: node.color.a }];
    // SchemaAlignment: 0=Left/1=Center/2=Right/3=Justified/4=Automatic → Figma textAlignHorizontal。
    // Automatic 在 NGUI 下不固定对齐，而是跟随 pivot：左列 pivot→左对齐、右列→右对齐、中列→居中，
    // 与 UILabel 的 alignmentByPivot 一致。这样 pivot=Center 的 Automatic 标签在 Figma 正确居中。
    switch (node.alignment) {
      case 0: t.textAlignHorizontal = 'LEFT'; break;
      case 1: t.textAlignHorizontal = 'CENTER'; break;
      case 2: t.textAlignHorizontal = 'RIGHT'; break;
      case 3: t.textAlignHorizontal = 'JUSTIFIED'; break;
      case 4: t.textAlignHorizontal = alignByPivot(node.pivot); break;
      default: t.textAlignHorizontal = 'CENTER'; break;
    }
    t.textAlignVertical = 'CENTER';
    t.textAutoResize = 'NONE';

    // 描边/阴影：NGUI effectStyle 1=Shadow/2=Outline/3=Outline8 → Figma effects
    const effects: Effect[] = [];
    if (node.effectStyle === 1 || node.effectStyle === 2 || node.effectStyle === 3) {
      const ec = node.effectColor;
      const dx = node.effectDistance?.x || 1;
      const dy = node.effectDistance?.y || 1;
      effects.push({
        type: 'DROP_SHADOW',
        color: { r: ec.r, g: ec.g, b: ec.b, a: ec.a },
        offset: { x: dx, y: dy },
        radius: 0,
        visible: true,
      });
      if (node.effectStyle === 2 || node.effectStyle === 3) {
        // Outline: 8 方向阴影模拟（Figma 无原生 outline，用 4 个方向的 drop shadow 近似）
        for (let a = 0; a < 4; a++) {
          const ang = a * Math.PI / 2;
          effects.push({
            type: 'DROP_SHADOW',
            color: { r: ec.r, g: ec.g, b: ec.b, a: ec.a },
            offset: { x: Math.cos(ang) * dx, y: Math.sin(ang) * dy },
            radius: 0,
            visible: true,
          });
        }
      }
    }
    if (effects.length > 0) t.effects = effects;

    t.setPluginData('uisync_text', JSON.stringify({
      base: { pivot: node.pivot, depth: node.depth, scaleX: node.scaleX, scaleY: node.scaleY, rotationZ: node.rotationZ },
      fontRef: node.fontRef || '',
      fontStyle: node.fontStyle,
      alignment: node.alignment,
      effectStyle: node.effectStyle,
      effectColor: node.effectColor,
      effectDistance: node.effectDistance,
      overflow: node.overflow,
      maxLineCount: node.maxLineCount,
      applyGradient: node.applyGradient,
      gradientTop: node.gradientTop,
      gradientBottom: node.gradientBottom,
    }));
    if (parent) parent.appendChild(t);
    if (!this.root) this.root = t;
    return t;
  }

  // root-* 角色：与 C# NGUIAdapter.ApplyRootWidget 对偶。root-background 直接挂在组件根 GO 上，
  // 不新建独立子节点，而是把切图落成组件根 Frame 自身的 IMAGE fill——保双层结构（根 Frame 承载背景 +
  // 唯一子节点是 root-label 文本）。root-label 仍建独立 Text 子节点(Figma Frame 不能是 Text)。
  // 非视觉字段写 uisync_root_background pluginData，供 FigmaImporter 回程无损重建 root-background 子节点。
  applyRootWidget(node: UINode, root: BaseNode, _ctx: BuildCtx): void {
    if (node.role === 'root-background') {
      const img = node as ImageNode;
      const slice9 = this.buildImagePaint(root as FrameNode, img);
      // 节点名带 9-slice 标记：与 createImage 一致，供手动「9-Slice Scaling (New)」插件填 L/T/R/B。
      if (slice9) {
        root.name = `${root.name} [9slice L${slice9.l} T${slice9.t} R${slice9.r} B${slice9.b}]`;
      }
      root.setPluginData('uisync_root_background', JSON.stringify({
        role: 'root-background',
        name: img.name || '',
        x: img.x, y: img.y, width: img.width, height: img.height,
        visible: img.visible,
        color: img.color,
        base: { pivot: img.pivot, depth: img.depth, scaleX: img.scaleX, scaleY: img.scaleY, rotationZ: img.rotationZ },
        atlasRef: img.atlasRef || '',
        spriteName: img.spriteName || '',
        spriteType: img.spriteType,
        flip: img.flip,
        fillCenter: img.fillCenter,
        border: img.border || null,
        slice9: slice9 ? { border: slice9, displayW: img.width, displayH: img.height } : null,
      }));
    } else if (node.role === 'root-label') {
      // root-label 无法作为根 Frame 自身承载（Frame 不能是 Text），仍建独立 Text 子节点，
      // 打 uisync_role 标记供回程识别写回根 GO。
      const t = this.createText(node as TextNode, root, _ctx);
      t.setPluginData('uisync_role', 'root-label');
    }
  }

  applyMetadata(root: BaseNode, meta: Metadata): void {
    root.setPluginData('uisync_meta', JSON.stringify(meta));
  }

  applyComponent(root: BaseNode, comp: ComponentNode): void {
    root.setPluginData('uisync_component', JSON.stringify({
      componentType: comp.componentType,
      variant: comp.variant || '',
      props: comp.props || {},
    }));
  }

  getRootHandle(): BaseNode | null { return this.root; }
}
