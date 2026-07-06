// Schema ↔ JSON 的唯一入口（Figma 侧）。与 C# JsonSerializer 对齐。
import {
  SchemaEnvelope, ComponentNode, UINode, UINodeKind,
  FrameNode, ImageNode, TextNode, SCHEMA_VERSION
} from '../schema';

export function toJson(root: ComponentNode): string {
  const envelope: SchemaEnvelope = { schemaVersion: SCHEMA_VERSION, root };
  return JSON.stringify(envelope, null, 2);
}

export function fromJson(json: string): ComponentNode {
  const env = JSON.parse(json) as SchemaEnvelope;
  if (!env || env.schemaVersion !== SCHEMA_VERSION) {
    throw new Error('Schema 版本不匹配：期望 ' + SCHEMA_VERSION + '，实际 ' + (env && env.schemaVersion));
  }
  // C# 侧序列化 kind 为枚举数字（1=Image,2=Text,3=Component,0=Frame），TS 侧用字符串判别。
  // 这里统一规整为字符串 kind，递归遍历整棵子树。
  normalizeKinds(env.root);
  return env.root as ComponentNode;
}

// 数字 kind → 字符串 kind（与 C# UINodeKind 枚举顺序对齐：Frame=0,Image=1,Text=2,Component=3）。
const KIND_NUM_TO_STR: Record<number, UINodeKind> = {
  0: 'Frame', 1: 'Image', 2: 'Text', 3: 'Component',
};

function normalizeKinds(node: any): void {
  if (!node || typeof node !== 'object') return;
  if (node.kind !== undefined && typeof node.kind === 'number') {
    const mapped = KIND_NUM_TO_STR[node.kind];
    if (!mapped) throw new Error('未知的数字 UINode kind: ' + node.kind);
    node.kind = mapped;
  }
  if (Array.isArray(node.children)) {
    for (const child of node.children) normalizeKinds(child);
  }
}

// 按 kind 实例化具体节点（与 C# UINodeConverter 对齐）
export function instantiateNode(kind: UINodeKind): UINode {
  switch (kind) {
    case 'Frame': { const n: FrameNode = { kind: 'Frame', name: '', x: 0, y: 0, width: 0, height: 0, pivot: 4, depth: 0, rotationZ: 0, scaleX: 1, scaleY: 1, color: { r: 1, g: 1, b: 1, a: 1 }, visible: true, layout: 0 }; return n; }
    case 'Image': { const n: ImageNode = { kind: 'Image', name: '', x: 0, y: 0, width: 0, height: 0, pivot: 4, depth: 0, rotationZ: 0, scaleX: 1, scaleY: 1, color: { r: 1, g: 1, b: 1, a: 1 }, visible: true, spriteType: 0, flip: 0, fillCenter: true }; return n; }
    case 'Text': { const n: TextNode = { kind: 'Text', name: '', x: 0, y: 0, width: 0, height: 0, pivot: 4, depth: 0, rotationZ: 0, scaleX: 1, scaleY: 1, color: { r: 1, g: 1, b: 1, a: 1 }, visible: true, text: '', fontSize: 16, fontStyle: 0, alignment: 0, effectStyle: 0, effectColor: { r: 0, g: 0, b: 0, a: 1 }, effectDistance: { x: 0, y: 0 }, overflow: 0, maxLineCount: 0, applyGradient: false, gradientTop: { r: 1, g: 1, b: 1, a: 1 }, gradientBottom: { r: 0, g: 0, b: 0, a: 1 } }; return n; }
    default: throw new Error('无法实例化节点 kind: ' + kind);
  }
}
