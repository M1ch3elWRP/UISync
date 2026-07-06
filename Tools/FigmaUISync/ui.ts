// 插件 UI 线程：仅做 textarea/剪贴板与主线程的消息中转。
const json = document.getElementById('json') as HTMLTextAreaElement;
const log = document.getElementById('log') as HTMLDivElement;

function setLog(msg: string) { log.textContent = msg; }

document.getElementById('pasteBtn')!.addEventListener('click', async () => {
  try { json.value = await navigator.clipboard.readText(); setLog('已粘贴剪贴板'); }
  catch { setLog('剪贴板读取失败，请手动粘贴'); }
});

document.getElementById('copyBtn')!.addEventListener('click', async () => {
  try { await navigator.clipboard.writeText(json.value); setLog('已复制 JSON 到剪贴板'); }
  catch { setLog('剪贴板写入失败'); }
});

document.getElementById('importBtn')!.addEventListener('click', () => {
  const text = json.value.trim();
  if (!text) { setLog('JSON 为空'); return; }
  parent.postMessage({ pluginMessage: { type: 'import', json: text } }, '*');
  setLog('导入中...');
});

document.getElementById('exportBtn')!.addEventListener('click', () => {
  parent.postMessage({ pluginMessage: { type: 'export' } }, '*');
  setLog('导出中...');
});

window.onmessage = (ev) => {
  const msg = ev.data.pluginMessage;
  if (!msg) return;
  if (msg.type === 'importResult') {
    setLog(msg.ok ? `导入成功：${msg.summary}` : `导入失败：${msg.error}`);
  } else if (msg.type === 'exportResult') {
    if (msg.ok) { json.value = msg.json; setLog('导出成功，已填入 JSON'); }
    else setLog('导出失败：' + msg.error);
  }
};
