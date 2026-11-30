const fs = require('fs');
const path = require('path');

const srcHtml = path.resolve(__dirname, '..', 'src', 'renderer', 'index.html');
const dstDir = path.resolve(__dirname, '..', 'dist', 'renderer');
const dstHtml = path.join(dstDir, 'index.html');

fs.mkdirSync(dstDir, { recursive: true });
fs.copyFileSync(srcHtml, dstHtml);
console.log(`Copied ${srcHtml} -> ${dstHtml}`);
