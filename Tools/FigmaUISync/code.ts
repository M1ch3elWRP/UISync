// 插件主线程：接 UI 消息，调用 jsonSerializer + FigmaExporter / FigmaImporter。
import { fromJson, toJson } from './serializer/jsonSerializer';
import { exportToFigma } from './exporter/FigmaExporter';
import { importFromFigma } from './importer/FigmaImporter';

figma.showUI(__html__, { width: 520, height: 460 });

figma.ui.onmessage = async (msg: any) => {
  if (msg.type === 'import') {
    try {
      const comp = fromJson(msg.json as string);
      await exportToFigma(comp); // createFrame 已自动挂到 currentPage
      figma.ui.postMessage({
        type: 'importResult',
        ok: true,
        summary: `componentType=${comp.componentType}, children=${comp.children ? comp.children.length : 0}`,
      });
    } catch (e: any) {
      figma.ui.postMessage({ type: 'importResult', ok: false, error: e.message || String(e) });
    }
    return;
  }

  if (msg.type === 'export') {
    try {
      const sel = figma.currentPage.selection;
      const frame = sel.find((n) => n.type === 'FRAME') as FrameNode | undefined;
      if (!frame) {
        figma.ui.postMessage({ type: 'exportResult', ok: false, error: '请先选中一个 Frame（含 uisync_meta）' });
        return;
      }
      const comp = importFromFigma(frame);
      const json = toJson(comp);
      figma.ui.postMessage({ type: 'exportResult', ok: true, json });
    } catch (e: any) {
      figma.ui.postMessage({ type: 'exportResult', ok: false, error: e.message || String(e) });
    }
    return;
  }
};
