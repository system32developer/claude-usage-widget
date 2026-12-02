import { execFileSync } from 'node:child_process';
import { fileURLToPath, pathToFileURL } from 'node:url';
import path from 'node:path';

const here = path.dirname(fileURLToPath(import.meta.url));
const assets = path.resolve(here, '../../src/ClaudeUsageWidget/Assets');
const chrome = process.env.CHROME ?? 'C:/Program Files/Google/Chrome/Application/chrome.exe';
// 6 expressions x 6 variants; each renders a 6x4 sprite sheet of 24 frames, 128 px per frame.
for (const face of ['normal', 'happy', 'sweat', 'scared', 'sleep', 'dead']) {
  for (let v = 1; v <= 6; v++) {
    const only = process.argv.slice(2);
    if (only.length && !only.some(a => a === face || a === `${face}-${v}`)) continue;
    const url = pathToFileURL(path.join(here, 'index.html')).href + `?face=${face}&v=${v}`;
    execFileSync(chrome, [
      '--headless=new', '--disable-gpu-sandbox', '--use-angle=swiftshader', '--enable-unsafe-swiftshader',
      '--hide-scrollbars', '--default-background-color=00000000', '--window-size=768,512',
      '--virtual-time-budget=20000', `--screenshot=${path.join(assets, `anim-${face}-${v}.png`)}`, url,
    ], { stdio: 'ignore' });
    console.log('rendered', face, v);
  }
}
