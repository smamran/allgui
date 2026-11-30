import * as fs from 'fs';
import * as path from 'path';
import * as zlib from 'zlib';

interface RGBA {
  r: number;
  g: number;
  b: number;
  a: number;
}

function clamp01(v: number): number {
  return v < 0 ? 0 : v > 1 ? 1 : v;
}

function lerp(a: number, b: number, t: number): number {
  return a + (b - a) * t;
}

function smoothstep(edge0: number, edge1: number, x: number): number {
  const t = clamp01((x - edge0) / (edge1 - edge0));
  return t * t * (3 - 2 * t);
}

function hex(hexStr: string, alpha = 1): RGBA {
  const clean = hexStr.replace('#', '');
  const r = parseInt(clean.slice(0, 2), 16) / 255;
  const g = parseInt(clean.slice(2, 4), 16) / 255;
  const b = parseInt(clean.slice(4, 6), 16) / 255;
  return { r, g, b, a: alpha };
}

function blendOver(dst: RGBA, src: RGBA): RGBA {
  const sa = clamp01(src.a);
  const da = clamp01(dst.a);
  const outA = sa + da * (1 - sa);
  if (outA <= 1e-6) {
    return { r: 0, g: 0, b: 0, a: 0 };
  }
  return {
    r: (src.r * sa + dst.r * da * (1 - sa)) / outA,
    g: (src.g * sa + dst.g * da * (1 - sa)) / outA,
    b: (src.b * sa + dst.b * da * (1 - sa)) / outA,
    a: outA,
  };
}

function lerpColor(c1: RGBA, c2: RGBA, t: number): RGBA {
  const k = clamp01(t);
  return {
    r: lerp(c1.r, c2.r, k),
    g: lerp(c1.g, c2.g, k),
    b: lerp(c1.b, c2.b, k),
    a: lerp(c1.a, c2.a, k),
  };
}

/**
 * Signed distance to an axis-aligned rounded box centered at (cx, cy)
 * with half-extents (hx, hy) and corner radius r.
 */
function sdRoundedBox(
  px: number,
  py: number,
  cx: number,
  cy: number,
  hx: number,
  hy: number,
  r: number
): number {
  const qx = Math.abs(px - cx) - (hx - r);
  const qy = Math.abs(py - cy) - (hy - r);
  const ox = Math.max(qx, 0);
  const oy = Math.max(qy, 0);
  return Math.hypot(ox, oy) + Math.min(Math.max(qx, qy), 0) - r;
}

/**
 * Signed distance to a rounded box with independent top and bottom corner radii.
 */
function sdRoundedBoxAsym(
  px: number,
  py: number,
  left: number,
  top: number,
  right: number,
  bottom: number,
  rTop: number,
  rBottom: number
): number {
  const cx = (left + right) * 0.5;
  const cy = (top + bottom) * 0.5;
  const hx = (right - left) * 0.5;
  const hy = (bottom - top) * 0.5;
  const r = py < cy ? rTop : rBottom;
  const qx = Math.abs(px - cx) - (hx - r);
  const qy = Math.abs(py - cy) - (hy - r);
  const ox = Math.max(qx, 0);
  const oy = Math.max(qy, 0);
  return Math.hypot(ox, oy) + Math.min(Math.max(qx, qy), 0) - r;
}

/**
 * Evaluates a single normalized sample (u, v in [0, 1]) of the cute mini
 * calendar/note card icon matching the popup's red header, silver rings,
 * dark card body, and golden-yellow bottom pill badge.
 */
function sampleIcon(u: number, v: number, pxSize: number): RGBA {
  const aa = Math.max(0.0025, 1.0 / pxSize);
  let col: RGBA = { r: 0, g: 0, b: 0, a: 0 };

  // Card geometry in normalized [0, 1] icon coordinates
  const cardLeft = 0.14;
  const cardRight = 0.86;
  const cardTop = 0.17;
  const cardBottom = 0.86;
  const headerBottom = 0.36;
  const cardRadius = 0.11;

  // 1. Soft outer drop shadow
  {
    const dShadow = sdRoundedBoxAsym(
      u,
      v - 0.032,
      cardLeft - 0.01,
      cardTop,
      cardRight + 0.01,
      cardBottom + 0.015,
      cardRadius,
      cardRadius
    );
    const shadowAlpha = (1 - smoothstep(-0.02, 0.085, dShadow)) * 0.42;
    if (shadowAlpha > 0.001) {
      col = blendOver(col, { r: 0, g: 0, b: 0, a: shadowAlpha });
    }
  }

  // 2. Main dark body (square top at headerBottom - overlap, rounded bottom)
  {
    const dBody = sdRoundedBoxAsym(
      u,
      v,
      cardLeft,
      headerBottom - 0.02,
      cardRight,
      cardBottom,
      0,
      cardRadius
    );
    const cov = 1 - smoothstep(-aa, aa, dBody);
    if (cov > 0.001) {
      const tY = clamp01((v - headerBottom) / (cardBottom - headerBottom));
      let bodyCol = lerpColor(hex('#171920'), hex('#0B0C10'), tY);

      // Subtle inner border along dark body edges
      const rim = smoothstep(-0.022, -0.004, dBody) * (1 - smoothstep(-0.004, aa, dBody));
      bodyCol = blendOver(bodyCol, { r: 1, g: 1, b: 1, a: rim * 0.11 });

      // Subtle minimal calendar dot accents inside dark body so it reads cleanly as a cute mini calendar
      const dotRows = [0.49, 0.61];
      const dotCols = [0.29, 0.43, 0.57, 0.71];
      for (let r = 0; r < dotRows.length; r++) {
        for (let c = 0; c < dotCols.length; c++) {
          const dist = Math.hypot(u - dotCols[c], v - dotRows[r]);
          const dotRadius = r === 0 && c === 2 ? 0.032 : 0.024;
          const dotCov = 1 - smoothstep(dotRadius - aa, dotRadius + aa, dist);
          if (dotCov > 0.001) {
            const dotColor =
              r === 0 && c === 2
                ? hex('#FFC20E', 0.85)
                : { r: 0.75, g: 0.79, b: 0.86, a: 0.22 };
            bodyCol = blendOver(bodyCol, { ...dotColor, a: dotColor.a * dotCov });
          }
        }
      }

      col = blendOver(col, { ...bodyCol, a: bodyCol.a * cov });
    }
  }

  // 3. Cheerful red top header
  {
    const dHeader = sdRoundedBoxAsym(
      u,
      v,
      cardLeft,
      cardTop,
      cardRight,
      headerBottom,
      cardRadius,
      0
    );
    const cov = 1 - smoothstep(-aa, aa, dHeader);
    if (cov > 0.001) {
      const tY = clamp01((v - cardTop) / (headerBottom - cardTop));
      let hdrCol =
        tY < 0.55
          ? lerpColor(hex('#E53935'), hex('#C92320'), tY / 0.55)
          : lerpColor(hex('#C92320'), hex('#9B1513'), (tY - 0.55) / 0.45);

      // Glossy top rim
      if (v < cardTop + 0.08) {
        const rim = smoothstep(-0.02, -0.003, dHeader) * (1 - smoothstep(-0.003, aa, dHeader));
        hdrCol = blendOver(hdrCol, { r: 1, g: 1, b: 1, a: rim * 0.28 });
      }

      // Bottom seam line
      if (v > headerBottom - 0.016) {
        const seamT = smoothstep(headerBottom - 0.016, headerBottom, v);
        hdrCol = blendOver(hdrCol, { r: 0, g: 0, b: 0, a: seamT * 0.48 });
      }

      col = blendOver(col, { ...hdrCol, a: hdrCol.a * cov });
    }
  }

  // 4. Four cute silver metallic binder rings & grommets
  const ringXs = [0.27, 0.423, 0.577, 0.73];
  const ringTop = 0.075;
  const grommetY = 0.225;
  const ringBottom = 0.242;
  const ringHalfW = 0.032;
  const grommetR = 0.048;

  for (const rx of ringXs) {
    // Cast shadow onto header
    const dRingShadow = sdRoundedBox(
      u,
      v,
      rx + 0.004,
      (cardTop + 0.005 + ringBottom + 0.04) * 0.5,
      ringHalfW + 0.012,
      (ringBottom + 0.04 - cardTop) * 0.5,
      ringHalfW + 0.012
    );
    const shCov = 1 - smoothstep(-aa, aa * 2.5, dRingShadow);
    if (shCov > 0.001 && v >= cardTop) {
      col = blendOver(col, { r: 0, g: 0, b: 0, a: shCov * 0.25 });
    }

    // Grommet dark hole
    const dHole = Math.hypot(u - rx, v - grommetY) - grommetR;
    const holeCov = 1 - smoothstep(-aa, aa, dHole);
    if (holeCov > 0.001) {
      const holeCol = hex('#140405');
      col = blendOver(col, { ...holeCol, a: holeCov });
    }

    // Metallic ring capsule
    const ringCy = (ringTop + ringBottom) * 0.5;
    const ringHy = (ringBottom - ringTop) * 0.5;
    const dRing = sdRoundedBox(u, v, rx, ringCy, ringHalfW, ringHy, ringHalfW);
    const ringCov = 1 - smoothstep(-aa, aa, dRing);
    if (ringCov > 0.001) {
      const tx = clamp01((u - (rx - ringHalfW)) / (ringHalfW * 2));
      let metal: RGBA;
      if (tx < 0.2) {
        metal = lerpColor(hex('#575D66'), hex('#C5CDD6'), tx / 0.2);
      } else if (tx < 0.38) {
        metal = lerpColor(hex('#C5CDD6'), hex('#F6F9FC'), (tx - 0.2) / 0.18);
      } else if (tx < 0.65) {
        metal = lerpColor(hex('#F6F9FC'), hex('#8E96A0'), (tx - 0.38) / 0.27);
      } else {
        metal = lerpColor(hex('#8E96A0'), hex('#3B4048'), (tx - 0.65) / 0.35);
      }

      const ty = clamp01((v - ringTop) / (ringBottom - ringTop));
      metal = blendOver(metal, { r: 0, g: 0, b: 0, a: Math.pow(ty, 2) * 0.4 });

      // Dark outer contour for crispness at small sizes
      const outline = smoothstep(-0.012, -0.001, dRing) * (1 - smoothstep(-0.001, aa, dRing));
      metal = blendOver(metal, { r: 0.07, g: 0.08, b: 0.1, a: outline * 0.55 });

      col = blendOver(col, { ...metal, a: ringCov });
    }
  }

  // 5. Warm golden-yellow bottom pill badge overlapping bottom edge
  {
    const pillCx = 0.5;
    const pillCy = cardBottom - 0.005;
    const pillHx = 0.235;
    const pillHy = 0.078;

    // Pill shadow
    const dPillShadow = sdRoundedBox(u, v - 0.022, pillCx, pillCy, pillHx + 0.012, pillHy + 0.012, pillHy + 0.012);
    const pShCov = 1 - smoothstep(-0.01, 0.045, dPillShadow);
    if (pShCov > 0.001) {
      col = blendOver(col, { r: 0, g: 0, b: 0, a: pShCov * 0.34 });
    }

    const dPill = sdRoundedBox(u, v, pillCx, pillCy, pillHx, pillHy, pillHy);
    const pillCov = 1 - smoothstep(-aa, aa, dPill);
    if (pillCov > 0.001) {
      const tY = clamp01((v - (pillCy - pillHy)) / (pillHy * 2));
      let pillCol =
        tY < 0.48
          ? lerpColor(hex('#FFE24D'), hex('#FFC20E'), tY / 0.48)
          : lerpColor(hex('#FFC20E'), hex('#F59A00'), (tY - 0.48) / 0.52);

      // Top inner highlight
      if (v < pillCy) {
        const rim = smoothstep(-0.02, -0.003, dPill) * (1 - smoothstep(-0.003, aa, dPill));
        pillCol = blendOver(pillCol, { r: 1, g: 1, b: 1, a: rim * 0.55 });
      }

      // Subtle warm amber outer stroke
      const stroke = smoothstep(-0.012, -0.002, dPill) * (1 - smoothstep(-0.002, aa, dPill));
      pillCol = blendOver(pillCol, { r: 0.51, g: 0.31, b: 0, a: stroke * 0.42 });

      col = blendOver(col, { ...pillCol, a: pillCov });
    }
  }

  return col;
}

/**
 * Renders an anti-aliased RGBA buffer at `size x size` using 4x4 supersampling.
 */
function renderIconBitmap(size: number): Buffer {
  const buf = Buffer.alloc(size * size * 4);
  const ss = size <= 48 ? 5 : 4;
  const invSs = 1 / ss;
  const invTotal = 1 / (ss * ss);

  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      let accR = 0;
      let accG = 0;
      let accB = 0;
      let accA = 0;

      for (let sy = 0; sy < ss; sy++) {
        for (let sx = 0; sx < ss; sx++) {
          const u = (x + (sx + 0.5) * invSs) / size;
          const v = (y + (sy + 0.5) * invSs) / size;
          const s = sampleIcon(u, v, size);
          // Premultiply during supersample averaging to prevent dark fringes
          accR += s.r * s.a;
          accG += s.g * s.a;
          accB += s.b * s.a;
          accA += s.a;
        }
      }

      const avgA = accA * invTotal;
      const idx = (y * size + x) * 4;
      if (avgA > 1e-5) {
        buf[idx] = Math.round(clamp01(accR * invTotal / avgA) * 255);
        buf[idx + 1] = Math.round(clamp01(accG * invTotal / avgA) * 255);
        buf[idx + 2] = Math.round(clamp01(accB * invTotal / avgA) * 255);
        buf[idx + 3] = Math.round(clamp01(avgA) * 255);
      } else {
        buf[idx] = 0;
        buf[idx + 1] = 0;
        buf[idx + 2] = 0;
        buf[idx + 3] = 0;
      }
    }
  }

  return buf;
}

// CRC32 table for PNG chunks
const CRC_TABLE = (() => {
  const table = new Uint32Array(256);
  for (let n = 0; n < 256; n++) {
    let c = n;
    for (let k = 0; k < 8; k++) {
      c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
    }
    table[n] = c >>> 0;
  }
  return table;
})();

function crc32(buf: Buffer): number {
  let c = 0xffffffff;
  for (let i = 0; i < buf.length; i++) {
    c = CRC_TABLE[(c ^ buf[i]) & 0xff] ^ (c >>> 8);
  }
  return (c ^ 0xffffffff) >>> 0;
}

function pngChunk(type: string, data: Buffer): Buffer {
  const len = Buffer.alloc(4);
  len.writeUInt32BE(data.length, 0);
  const typeBuf = Buffer.from(type, 'ascii');
  const crcBuf = Buffer.alloc(4);
  const crc = crc32(Buffer.concat([typeBuf, data]));
  crcBuf.writeUInt32BE(crc, 0);
  return Buffer.concat([len, typeBuf, data, crcBuf]);
}

function encodePng(width: number, height: number, rgba: Buffer): Buffer {
  const signature = Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]);

  const ihdr = Buffer.alloc(13);
  ihdr.writeUInt32BE(width, 0);
  ihdr.writeUInt32BE(height, 4);
  ihdr[8] = 8; // bit depth
  ihdr[9] = 6; // RGBA
  ihdr[10] = 0; // compression
  ihdr[11] = 0; // filter
  ihdr[12] = 0; // interlace

  const stride = width * 4;
  const raw = Buffer.alloc((stride + 1) * height);
  for (let y = 0; y < height; y++) {
    const rowStart = y * (stride + 1);
    raw[rowStart] = 0; // filter type 0 (None)
    rgba.copy(raw, rowStart + 1, y * stride, (y + 1) * stride);
  }

  const compressed = zlib.deflateSync(raw, { level: 9 });
  return Buffer.concat([
    signature,
    pngChunk('IHDR', ihdr),
    pngChunk('IDAT', compressed),
    pngChunk('IEND', Buffer.alloc(0)),
  ]);
}

/**
 * Encodes a 32-bit BGRA DIB (BITMAPINFOHEADER + bottom-up XOR pixels + 1-bpp AND mask)
 * for classic Windows .ico frames (16x16, 32x32, 48x48).
 */
function encodeIcoBmpDib(width: number, height: number, rgba: Buffer): Buffer {
  const headerSize = 40;
  const xorSize = width * height * 4;
  const andRowBytes = Math.ceil(width / 32) * 4;
  const andSize = andRowBytes * height;
  const dib = Buffer.alloc(headerSize + xorSize + andSize);

  dib.writeUInt32LE(headerSize, 0);
  dib.writeInt32LE(width, 4);
  dib.writeInt32LE(height * 2, 8); // ICO DIB height includes both XOR + AND masks
  dib.writeUInt16LE(1, 12); // planes
  dib.writeUInt16LE(32, 14); // bitCount
  dib.writeUInt32LE(0, 16); // BI_RGB
  dib.writeUInt32LE(xorSize + andSize, 20);

  // Bottom-up BGRA pixel data
  for (let y = 0; y < height; y++) {
    const srcY = height - 1 - y;
    for (let x = 0; x < width; x++) {
      const srcIdx = (srcY * width + x) * 4;
      const dstIdx = headerSize + (y * width + x) * 4;
      dib[dstIdx] = rgba[srcIdx + 2];     // B
      dib[dstIdx + 1] = rgba[srcIdx + 1]; // G
      dib[dstIdx + 2] = rgba[srcIdx];     // R
      dib[dstIdx + 3] = rgba[srcIdx + 3]; // A
    }
  }

  // 1-bpp AND mask (1 for transparent pixels where alpha == 0)
  const andOffset = headerSize + xorSize;
  for (let y = 0; y < height; y++) {
    const srcY = height - 1 - y;
    for (let x = 0; x < width; x++) {
      const alpha = rgba[(srcY * width + x) * 4 + 3];
      if (alpha === 0) {
        const byteIdx = andOffset + y * andRowBytes + (x >> 3);
        dib[byteIdx] |= 0x80 >> (x & 7);
      }
    }
  }

  return dib;
}

function buildIco(frames: Array<{ size: number; payload: Buffer }>): Buffer {
  const header = Buffer.alloc(6);
  header.writeUInt16LE(0, 0); // reserved
  header.writeUInt16LE(1, 2); // type 1 = ICO
  header.writeUInt16LE(frames.length, 4);

  const dirEntries: Buffer[] = [];
  let offset = 6 + frames.length * 16;

  for (const frame of frames) {
    const entry = Buffer.alloc(16);
    entry[0] = frame.size >= 256 ? 0 : frame.size;
    entry[1] = frame.size >= 256 ? 0 : frame.size;
    entry[2] = 0; // color count
    entry[3] = 0; // reserved
    entry.writeUInt16LE(1, 4); // planes
    entry.writeUInt16LE(32, 6); // bpp
    entry.writeUInt32LE(frame.payload.length, 8);
    entry.writeUInt32LE(offset, 12);
    dirEntries.push(entry);
    offset += frame.payload.length;
  }

  return Buffer.concat([header, ...dirEntries, ...frames.map((f) => f.payload)]);
}

function main(): void {
  const assetsDir = path.resolve(__dirname, '..', 'assets');
  fs.mkdirSync(assetsDir, { recursive: true });

  const sizes = [16, 32, 48, 256] as const;
  const icoFrames: Array<{ size: number; payload: Buffer }> = [];
  let png256: Buffer | null = null;

  for (const size of sizes) {
    const rgba = renderIconBitmap(size);
    if (size === 256) {
      const png = encodePng(size, size, rgba);
      png256 = png;
      icoFrames.push({ size, payload: png });
    } else {
      icoFrames.push({ size, payload: encodeIcoBmpDib(size, size, rgba) });
    }
  }

  const icoBuffer = buildIco(icoFrames);
  const icoPath = path.join(assetsDir, 'icon.ico');
  const pngPath = path.join(assetsDir, 'icon.png');

  fs.writeFileSync(icoPath, icoBuffer);
  if (png256) {
    fs.writeFileSync(pngPath, png256);
  }

  console.log(`Generated ${icoPath} (${icoBuffer.length} bytes) with sizes: ${sizes.join(', ')}`);
  console.log(`Generated ${pngPath} (${png256?.length ?? 0} bytes)`);
}

main();
