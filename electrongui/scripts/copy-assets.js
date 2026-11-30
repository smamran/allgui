const fs = require('fs');
const path = require('path');

const rootDir = path.resolve(__dirname, '..');
const dstDir = path.join(rootDir, 'dist', 'renderer');

const assetsToCopy = [
  {
    src: path.join(rootDir, 'src', 'renderer', 'index.html'),
    dst: path.join(dstDir, 'index.html'),
  },
  {
    src: path.join(rootDir, 'assets', 'electrongui.png'),
    dst: path.join(dstDir, 'electrongui.png'),
  },
];

fs.mkdirSync(dstDir, { recursive: true });
for (const { src, dst } of assetsToCopy) {
  fs.copyFileSync(src, dst);
  console.log(`Copied ${src} -> ${dst}`);
}
