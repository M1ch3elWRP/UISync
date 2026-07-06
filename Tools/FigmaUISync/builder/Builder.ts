// Builder 接口（Figma 侧）。与 C# IBuilder 对齐：Builder 对应 Schema，
// 不感知 Figma 具体 API——每个原始节点委托 IBuilderAdapter 创建。
import { UINode, UINodeKind, ComponentNode } from '../schema';
import { IBuilderAdapter, BuildCtx } from '../adapter/FigmaAdapter';

export interface IBuilder {
  canBuild(kind: UINodeKind): boolean;
  build(node: UINode, adapter: IBuilderAdapter, ctx: BuildCtx): void;
}

export function buildChildren(node: UINode, adapter: IBuilderAdapter, ctx: BuildCtx): void {
  if (!node.children || node.children.length === 0) return;
  for (const child of node.children) {
    BuilderFactory.get(child.kind).build(child, adapter, ctx);
  }
}

// ---- 具体 Builder ----

class FrameBuilder implements IBuilder {
  canBuild(k: UINodeKind) { return k === 'Frame'; }
  build(node: UINode, adapter: IBuilderAdapter, ctx: BuildCtx) {
    const handle = adapter.createContainer(node, ctx.parent, ctx);
    buildChildren(node, adapter, { ...ctx, parent: handle });
  }
}

class ImageBuilder implements IBuilder {
  canBuild(k: UINodeKind) { return k === 'Image'; }
  build(node: UINode, adapter: IBuilderAdapter, ctx: BuildCtx) {
    // 思路一：挂 UISprite 的 GO 若还有子节点，FigmaAdapter 建带 IMAGE fill 的 Frame 承载子节点，
    // 句柄作为父继续递归；无子节点时 createImage 返回轻量 Rectangle，buildChildren 空转。
    const handle = adapter.createImage(node as any, ctx.parent, ctx);
    buildChildren(node, adapter, { ...ctx, parent: handle });
  }
}

class TextBuilder implements IBuilder {
  canBuild(k: UINodeKind) { return k === 'Text'; }
  build(node: UINode, adapter: IBuilderAdapter, ctx: BuildCtx) {
    // Figma Text 是叶子节点(无法 appendChild)，故不递归 children。C# 侧 TextBuilder 递归是为
    // Unity UILabel GO 可挂真实子 GO 的导入对称；Figma 侧 text-with-children 不渲染(已知边界)。
    adapter.createText(node as any, ctx.parent, ctx);
  }
}

class ComponentBuilder implements IBuilder {
  canBuild(k: UINodeKind) { return k === 'Component'; }
  build(node: UINode, adapter: IBuilderAdapter, ctx: BuildCtx) {
    const comp = node as ComponentNode;
    // createContainer 需读 comp.props.boxColliderSize 兜底根尺寸，必须先把 component 放进 ctx，
    // 否则根 Frame 会退回硬编码 100×60（component 此前只在 buildChildren 的 ctx 里设置）。
    const root = adapter.createContainer(comp, ctx.parent, { ...ctx, component: comp });
    // 先建子树，再 ApplyComponent / Metadata（与 C# ComponentBuilder 对齐）。
    // 按 role 分发（对齐 C# ComponentBuilder.Build）：root-* 角色的 widget 直接挂在组件根 GO 上，
    // 走 applyRootWidget 落到组件根本身（root-background→根 Frame IMAGE fill，保双层结构），
    // 其余子节点走 BuilderFactory 正常建独立子节点。不复用 buildChildren（它无 role 感知）。
    if (comp.children) {
      const childCtx = { ...ctx, parent: root, component: comp };
      for (const child of comp.children) {
        if (child.role === 'root-background' || child.role === 'root-label') {
          adapter.applyRootWidget(child, root, childCtx);
        } else {
          BuilderFactory.get(child.kind).build(child, adapter, childCtx);
        }
      }
    }
    adapter.applyComponent(root, comp);
    if (comp.metadata) adapter.applyMetadata(root, comp.metadata);
  }
}

// ---- Factory ----

export const BuilderFactory = {
  _map: new Map<UINodeKind, IBuilder>([
    ['Frame', new FrameBuilder()],
    ['Image', new ImageBuilder()],
    ['Text', new TextBuilder()],
    ['Component', new ComponentBuilder()],
  ]),
  get(kind: UINodeKind): IBuilder {
    const b = this._map.get(kind);
    if (!b) throw new Error('未注册的 Builder: ' + kind);
    return b;
  },
};
