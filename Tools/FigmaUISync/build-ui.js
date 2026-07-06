// 把编译后的 dist/ui.js 内联进 ui.html，产出自包含的 dist/ui.html。
// 原因：Figma 插件 UI 是通过 __html__ 注入的自包含 iframe，无法加载
// <script src="dist/ui.js"> 这类相对路径外链脚本，必须内联否则事件监听器不执行。
const fs = require('fs');
const path = require('path');

const dir = __dirname;
const js = fs.readFileSync(path.join(dir, 'dist', 'ui.js'), 'utf8');
const tpl = fs.readFileSync(path.join(dir, 'ui.html'), 'utf8');

// 用替换函数而非字符串，避免 bundle 里的 $&、$1 等被当成 replace 特殊模式。
const html = tpl.replace('<!-- UI_SCRIPT:', () => '<script>\n' + js + '\n</script>\n<!-- UI_SCRIPT:');

fs.writeFileSync(path.join(dir, 'dist', 'ui.html'), html);
console.log('dist/ui.html built (' + html.length + ' bytes)');
