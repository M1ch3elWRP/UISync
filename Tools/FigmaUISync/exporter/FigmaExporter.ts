// FigmaExporter：Schema ComponentNode → Figma 节点（导入到 Figma）。
// 入口：先加载占位字体（Inter Regular），再用 BuilderFactory + FigmaAdapter 构建。
import { ComponentNode } from '../schema';
import { BuilderFactory } from '../builder/Builder';
import { FigmaAdapter, BuildCtx } from '../adapter/FigmaAdapter';

export async function exportToFigma(comp: ComponentNode): Promise<BaseNode> {
  // 加载占位字体（Figma 要求创建文本前先 loadFontAsync）
  await figma.loadFontAsync({ family: 'Inter', style: 'Regular' });

  const adapter = new FigmaAdapter();
  const ctx: BuildCtx = { parent: null, root: null, component: null };
  BuilderFactory.get('Component').build(comp, adapter, ctx);
  const root = adapter.getRootHandle();
  if (!root) throw new Error('Figma 导出未生成根节点');
  // 滚动到结果
  figma.viewport.scrollAndZoomIntoView([root]);
  return root;
}
