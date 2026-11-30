package main

import (
	"bytes"
	"encoding/binary"
	"fmt"
	"image"
	"image/png"
	"math"
	"os"
	"path/filepath"

	"appgocute/gfx"
)

func renderIconCanvas(size int) *gfx.Canvas {
	c := gfx.NewCanvas(size, size)
	s := float64(size) / 256.0

	cardX := 28.0 * s
	cardY := 40.0 * s
	cardW := 200.0 * s
	cardH := 184.0 * s
	cardRad := 38.0 * s
	headerH := 58.0 * s

	cardRect := gfx.Rect{X: cardX, Y: cardY, W: cardW, H: cardH}
	headerRect := gfx.Rect{X: cardX, Y: cardY, W: cardW, H: headerH}
	bodyRect := gfx.Rect{X: cardX, Y: cardY + headerH, W: cardW, H: cardH - headerH}

	// 1. Soft card drop shadow.
	for i := 10; i >= 1; i-- {
		ratio := float64(i) / 10.0
		spread := 16.0 * s * ratio
		offY := 9.0 * s
		alpha := uint8(math.Round(math.Pow(1.0-ratio, 2) * 34.0))
		if alpha == 0 {
			continue
		}
		sr := cardRect.Expand(-0.7*spread, -0.35*spread+offY, +0.7*spread, +0.9*spread+offY)
		c.FillRoundedRect(sr, gfx.UniformRadii(cardRad+0.4*spread), gfx.Solid(gfx.RGBA(0, 0, 0, alpha)))
	}

	// 2. Dark body.
	bodyRadii := gfx.Radii{BR: cardRad, BL: cardRad}
	c.FillRoundedRect(bodyRect, bodyRadii, gfx.VerticalGradient(bodyRect.Y, bodyRect.Bottom(), []gfx.Stop{
		{Pos: 0.0, Color: gfx.Hex(0x181A22)},
		{Pos: 1.0, Color: gfx.Hex(0x0B0C10)},
	}))

	// Subtle inner border along left, bottom, right of dark body.
	bodyClip := gfx.RoundedRectSDF(bodyRect, bodyRadii)
	c.StrokeRoundedRect(
		gfx.Rect{X: bodyRect.X + 1.5*s, Y: bodyRect.Y - 20*s, W: bodyRect.W - 3.0*s, H: bodyRect.H + 20*s - 1.5*s},
		gfx.Radii{BR: cardRad - 1.5*s, BL: cardRad - 1.5*s},
		math.Max(1.0, 2.2*s),
		bodyClip,
		gfx.Solid(gfx.RGBA(255, 255, 255, 28)),
	)

	// 3. Top red glossy header.
	headerRadii := gfx.Radii{TL: cardRad, TR: cardRad}
	c.FillRoundedRect(headerRect, headerRadii, gfx.VerticalGradient(headerRect.Y, headerRect.Bottom(), []gfx.Stop{
		{Pos: 0.00, Color: gfx.Hex(0xEE423E)},
		{Pos: 0.55, Color: gfx.Hex(0xC92320)},
		{Pos: 1.00, Color: gfx.Hex(0x961412)},
	}))
	headerClip := gfx.RoundedRectSDF(headerRect, headerRadii)
	curveClip := func(px, py float64) float64 {
		return math.Max(headerClip(px, py), py-(headerRect.Y+cardRad))
	}
	c.StrokeRoundedRect(
		gfx.Rect{X: headerRect.X + 1.8*s, Y: headerRect.Y + 1.8*s, W: headerRect.W - 3.6*s, H: headerRect.H + 20*s},
		gfx.Radii{TL: cardRad - 1.8*s, TR: cardRad - 1.8*s},
		math.Max(1.0, 2.8*s),
		curveClip,
		gfx.Solid(gfx.RGBA(255, 255, 255, 85)),
	)
	c.StrokeHorizontalLine(headerRect.X, headerRect.Right(), headerRect.Bottom()-1.0*s, math.Max(1.0, 2.5*s), gfx.Solid(gfx.RGBA(0, 0, 0, 150)))

	// 4. Two chunky metallic binding rings.
	ringW := 24.0 * s
	ringTop := 12.0 * s
	grommetY := cardY + 24.0*s
	ringBottom := grommetY + 4.0*s
	ringRectH := ringBottom - ringTop
	ringRadii := gfx.UniformRadii(ringW * 0.5)

	for _, cx := range []float64{84.0 * s, 172.0 * s} {
		// Cast shadow onto header.
		c.FillRoundedRectClipped(
			gfx.Rect{X: cx - 15*s, Y: cardY + 2*s, W: 32*s, H: 38*s},
			gfx.UniformRadii(15*s),
			headerClip,
			gfx.Solid(gfx.RGBA(0, 0, 0, 70)),
		)
		// Grommet outer rim.
		c.FillCircle(cx, grommetY, 18.0*s, gfx.VerticalGradient(grommetY-18*s, grommetY+18*s, []gfx.Stop{
			{Pos: 0.0, Color: gfx.RGBA(0, 0, 0, 130)},
			{Pos: 1.0, Color: gfx.RGBA(255, 145, 145, 55)},
		}))
		// Dark hole.
		c.FillCircle(cx, grommetY, 15.0*s, gfx.RadialGradient(cx, grommetY+2*s, 15.0*s, []gfx.Stop{
			{Pos: 0.00, Color: gfx.Hex(0x070203)},
			{Pos: 0.75, Color: gfx.Hex(0x100506)},
			{Pos: 1.00, Color: gfx.Hex(0x2B0809)},
		}))

		// Metallic ring capsule.
		rl := cx - ringW*0.5
		rr := gfx.Rect{X: rl, Y: ringTop, W: ringW, H: ringRectH}
		ringClip := gfx.RoundedRectSDF(rr, ringRadii)
		c.FillRoundedRect(rr, ringRadii, gfx.HorizontalGradient(rl, rl+ringW, []gfx.Stop{
			{Pos: 0.00, Color: gfx.Hex(0x575D66)},
			{Pos: 0.18, Color: gfx.Hex(0xBDC5CE)},
			{Pos: 0.36, Color: gfx.Hex(0xF6F9FC)},
			{Pos: 0.56, Color: gfx.Hex(0x9AA2AC)},
			{Pos: 0.82, Color: gfx.Hex(0x676E78)},
			{Pos: 1.00, Color: gfx.Hex(0x3B4048)},
		}))
		c.FillRoundedRectClipped(rr, ringRadii, ringClip, gfx.VerticalGradient(ringTop, ringBottom, []gfx.Stop{
			{Pos: 0.00, Color: gfx.RGBA(255, 255, 255, 70)},
			{Pos: 0.25, Color: gfx.RGBA(255, 255, 255, 12)},
			{Pos: 0.72, Color: gfx.RGBA(0, 0, 0, 12)},
			{Pos: 1.00, Color: gfx.RGBA(0, 0, 0, 130)},
		}))
		specX := rl + ringW*0.34
		c.StrokeRoundCapSegment(
			specX, ringTop+5.5*s, specX, ringBottom-6.5*s,
			math.Max(1.0, 2.8*s), ringClip,
			gfx.VerticalGradient(ringTop+5.5*s, ringBottom-6.5*s, []gfx.Stop{
				{Pos: 0.0, Color: gfx.RGBA(255, 255, 255, 215)},
				{Pos: 1.0, Color: gfx.RGBA(255, 255, 255, 30)},
			}),
		)
		c.StrokeRoundedRect(rr, ringRadii, math.Max(0.9, 1.8*s), nil, gfx.Solid(gfx.RGBA(18, 20, 24, 165)))
	}

	// 5. Cute kawaii face on the dark body (centered around y = 144*s).
	// Warm rosy blush cheeks.
	for _, bx := range []float64{72.0 * s, 184.0 * s} {
		blushRect := gfx.Rect{X: bx - 15*s, Y: 147*s, W: 30*s, H: 18*s}
		c.FillRoundedRect(blushRect, gfx.UniformRadii(9*s), gfx.RadialGradient(bx, 156*s, 15*s, []gfx.Stop{
			{Pos: 0.0, Color: gfx.RGBA(255, 105, 135, 190)},
			{Pos: 1.0, Color: gfx.RGBA(255, 105, 135, 0)},
		}))
	}

	// Expressive glossy eyes (warm golden-cream outer + cute dark pupil? No, on dark background
	// bright warm cream eyes with cute dark bottom-crescent or bright white sparkle looks super cute!).
	for _, ex := range []float64{92.0 * s, 164.0 * s} {
		ey := 138.0 * s
		eyeR := 12.5 * s
		c.FillCircle(ex, ey, eyeR, gfx.VerticalGradient(ey-eyeR, ey+eyeR, []gfx.Stop{
			{Pos: 0.0, Color: gfx.Hex(0xFFF9E6)},
			{Pos: 1.0, Color: gfx.Hex(0xFFE082)},
		}))
		// Tiny sparkle highlight inside each eye (upper-left) for extra cuteness on larger icons.
		if size >= 48 {
			c.FillCircle(ex-3.5*s, ey-3.8*s, 3.6*s, gfx.Solid(gfx.RGBA(255, 255, 255, 240)))
		}
	}

	// Cute happy smile arc between eyes.
	smileCX := 128.0 * s
	smileCY := 147.0 * s
	smileR := 14.0 * s
	smileW := math.Max(1.6, 5.2*s)
	smileBounds := gfx.Rect{X: smileCX - smileR - smileW, Y: smileCY, W: (smileR + smileW) * 2, H: smileR + smileW*2}
	smileSDF := func(px, py float64) float64 {
		// Lower semi-circle arc from 25 deg to 155 deg.
		dx := px - smileCX
		dy := py - smileCY
		ang := math.Atan2(dy, dx) // 0 is right, pi/2 is down
		minA := 22.0 * math.Pi / 180.0
		maxA := 158.0 * math.Pi / 180.0
		if ang >= minA && ang <= maxA {
			return math.Abs(math.Hypot(dx, dy) - smileR)
		}
		// Distance to arc endpoints for round caps.
		x1, y1 := smileCX+smileR*math.Cos(minA), smileCY+smileR*math.Sin(minA)
		x2, y2 := smileCX+smileR*math.Cos(maxA), smileCY+smileR*math.Sin(maxA)
		return math.Min(math.Hypot(px-x1, py-y1), math.Hypot(px-x2, py-y2))
	}
	c.FillSDF(smileBounds, func(px, py float64) float64 {
		return smileSDF(px, py) - smileW*0.5
	}, nil, gfx.Solid(gfx.Hex(0xFFF3CF)))

	// 6. Overlapping golden yellow pill at the bottom of the card.
	pillW := 118.0 * s
	pillH := 36.0 * s
	pillRad := pillH * 0.5
	pillRect := gfx.Rect{
		X: cardRect.CenterX() - pillW*0.5,
		Y: cardRect.Bottom() - pillH*0.5,
		W: pillW,
		H: pillH,
	}
	for i := 7; i >= 1; i-- {
		ratio := float64(i) / 7.0
		spread := 9.0 * s * ratio
		offY := 5.0 * s
		alpha := uint8(math.Round(math.Pow(1.0-ratio, 2) * 32.0))
		if alpha == 0 {
			continue
		}
		sr := pillRect.Expand(-0.7*spread, -0.3*spread+offY, +0.7*spread, +spread+offY)
		c.FillRoundedRect(sr, gfx.UniformRadii(pillRad+0.4*spread), gfx.Solid(gfx.RGBA(0, 0, 0, alpha)))
	}
	pillRadii := gfx.UniformRadii(pillRad)
	c.FillRoundedRect(pillRect, pillRadii, gfx.VerticalGradient(pillRect.Y, pillRect.Bottom(), []gfx.Stop{
		{Pos: 0.00, Color: gfx.Hex(0xFFE556)},
		{Pos: 0.48, Color: gfx.Hex(0xFFC20E)},
		{Pos: 1.00, Color: gfx.Hex(0xF59A00)},
	}))
	pillClip := gfx.RoundedRectSDF(pillRect, pillRadii)
	insetPill := pillRect.Inset(1.8 * s)
	c.StrokeRoundedRect(insetPill, gfx.UniformRadii(pillRad-1.8*s), math.Max(1.0, 2.2*s), pillClip, gfx.VerticalGradient(insetPill.Y, insetPill.Bottom(), []gfx.Stop{
		{Pos: 0.00, Color: gfx.RGBA(255, 255, 255, 165)},
		{Pos: 0.50, Color: gfx.RGBA(255, 255, 255, 0)},
		{Pos: 1.00, Color: gfx.RGBA(255, 255, 255, 0)},
	}))
	c.StrokeRoundedRect(pillRect.Inset(0.8*s), gfx.UniformRadii(pillRad-0.8*s), math.Max(0.9, 1.8*s), nil, gfx.Solid(gfx.RGBA(130, 78, 0, 125)))

	return c
}

// encodePNG encodes the canvas as straight-alpha NRGBA PNG (used for 256x256 ICO entry).
func encodePNG(c *gfx.Canvas) ([]byte, error) {
	rgba := c.ToRGBA()
	nrgba := image.NewNRGBA(rgba.Bounds())
	for y := 0; y < c.Height; y++ {
		for x := 0; x < c.Width; x++ {
			off := rgba.PixOffset(x, y)
			a := rgba.Pix[off+3]
			if a == 0 {
				continue
			}
			r := uint8(math.Min(255, math.Round(float64(rgba.Pix[off+0])*255.0/float64(a))))
			g := uint8(math.Min(255, math.Round(float64(rgba.Pix[off+1])*255.0/float64(a))))
			b := uint8(math.Min(255, math.Round(float64(rgba.Pix[off+2])*255.0/float64(a))))
			nrgba.Pix[off+0] = r
			nrgba.Pix[off+1] = g
			nrgba.Pix[off+2] = b
			nrgba.Pix[off+3] = a
		}
	}
	var buf bytes.Buffer
	if err := png.Encode(&buf, nrgba); err != nil {
		return nil, err
	}
	return buf.Bytes(), nil
}

// encodeBMP32 encodes the canvas as a 32-bit bottom-up BGRA DIB + 1-bpp AND mask (for ICO/RT_ICON <= 128px).
func encodeBMP32(c *gfx.Canvas) []byte {
	w, h := c.Width, c.Height
	rgba := c.ToRGBA()

	var buf bytes.Buffer
	// BITMAPINFOHEADER (40 bytes), biHeight = 2 * h (XOR + AND masks).
	_ = binary.Write(&buf, binary.LittleEndian, uint32(40))
	_ = binary.Write(&buf, binary.LittleEndian, int32(w))
	_ = binary.Write(&buf, binary.LittleEndian, int32(h*2))
	_ = binary.Write(&buf, binary.LittleEndian, uint16(1))
	_ = binary.Write(&buf, binary.LittleEndian, uint16(32))
	_ = binary.Write(&buf, binary.LittleEndian, uint32(0)) // BI_RGB
	_ = binary.Write(&buf, binary.LittleEndian, uint32(w*h*4))
	_ = binary.Write(&buf, binary.LittleEndian, int32(0))
	_ = binary.Write(&buf, binary.LittleEndian, int32(0))
	_ = binary.Write(&buf, binary.LittleEndian, uint32(0))
	_ = binary.Write(&buf, binary.LittleEndian, uint32(0))

	// Bottom-up straight-alpha BGRA pixels (standard Windows 32-bit icon format).
	for y := h - 1; y >= 0; y-- {
		for x := 0; x < w; x++ {
			off := rgba.PixOffset(x, y)
			a := rgba.Pix[off+3]
			if a == 0 {
				buf.Write([]byte{0, 0, 0, 0})
				continue
			}
			r := uint8(math.Min(255, math.Round(float64(rgba.Pix[off+0])*255.0/float64(a))))
			g := uint8(math.Min(255, math.Round(float64(rgba.Pix[off+1])*255.0/float64(a))))
			b := uint8(math.Min(255, math.Round(float64(rgba.Pix[off+2])*255.0/float64(a))))
			buf.Write([]byte{b, g, r, a})
		}
	}

	// Bottom-up 1-bpp AND mask (rows padded to 4-byte boundary).
	andRowBytes := ((w + 31) / 32) * 4
	andMask := make([]byte, andRowBytes*h)
	for y := 0; y < h; y++ {
		dstY := h - 1 - y
		for x := 0; x < w; x++ {
			a := rgba.Pix[rgba.PixOffset(x, y)+3]
			if a == 0 {
				andMask[dstY*andRowBytes+(x/8)] |= 1 << uint(7-(x%8))
			}
		}
	}
	buf.Write(andMask)
	return buf.Bytes()
}

type iconEntry struct {
	size int
	data []byte
}

func buildICO(entries []iconEntry) []byte {
	var buf bytes.Buffer
	_ = binary.Write(&buf, binary.LittleEndian, uint16(0))            // reserved
	_ = binary.Write(&buf, binary.LittleEndian, uint16(1))            // type = ICON
	_ = binary.Write(&buf, binary.LittleEndian, uint16(len(entries))) // count

	offset := 6 + 16*len(entries)
	for _, e := range entries {
		dim := byte(e.size)
		if e.size >= 256 {
			dim = 0
		}
		buf.WriteByte(dim)                                           // bWidth
		buf.WriteByte(dim)                                           // bHeight
		buf.WriteByte(0)                                             // bColorCount
		buf.WriteByte(0)                                             // bReserved
		_ = binary.Write(&buf, binary.LittleEndian, uint16(1))       // wPlanes
		_ = binary.Write(&buf, binary.LittleEndian, uint16(32))      // wBitCount
		_ = binary.Write(&buf, binary.LittleEndian, uint32(len(e.data)))
		_ = binary.Write(&buf, binary.LittleEndian, uint32(offset))
		offset += len(e.data)
	}
	for _, e := range entries {
		buf.Write(e.data)
	}
	return buf.Bytes()
}

// buildCOFFSyso generates a Windows amd64 COFF .syso object file containing RT_ICON and RT_GROUP_ICON (ID 1).
func buildCOFFSyso(entries []iconEntry) []byte {
	// Build GRPICONDIR payload for RT_GROUP_ICON (ID 1).
	var grp bytes.Buffer
	_ = binary.Write(&grp, binary.LittleEndian, uint16(0))
	_ = binary.Write(&grp, binary.LittleEndian, uint16(1))
	_ = binary.Write(&grp, binary.LittleEndian, uint16(len(entries)))
	for i, e := range entries {
		dim := byte(e.size)
		if e.size >= 256 {
			dim = 0
		}
		grp.WriteByte(dim)
		grp.WriteByte(dim)
		grp.WriteByte(0)
		grp.WriteByte(0)
		_ = binary.Write(&grp, binary.LittleEndian, uint16(1))
		_ = binary.Write(&grp, binary.LittleEndian, uint16(32))
		_ = binary.Write(&grp, binary.LittleEndian, uint32(len(e.data)))
		_ = binary.Write(&grp, binary.LittleEndian, uint16(i+1)) // nID matches RT_ICON ID (1..N)
	}
	grpBytes := grp.Bytes()

	// Layout .rsrc section:
	// [0] Root dir (16 + 2*8 = 32 bytes): RT_ICON (3), RT_GROUP_ICON (14)
	// [1] Type3 dir (16 + N*8 bytes)
	// [2] Type14 dir (16 + 1*8 bytes)
	// [3] Lang dirs for RT_ICON[0..N-1] and RT_GROUP_ICON (each 16 + 8 = 24 bytes)
	// [4] Data entries for RT_ICON[0..N-1] and RT_GROUP_ICON (each 16 bytes)
	// [5] Raw data payloads (4-byte aligned)
	n := len(entries)
	rootSize := 16 + 2*8
	type3Off := rootSize
	type3Size := 16 + n*8
	type14Off := type3Off + type3Size
	type14Size := 16 + 1*8
	langStart := type14Off + type14Size
	langSize := 24
	dataEntryStart := langStart + (n+1)*langSize
	dataStart := dataEntryStart + (n+1)*16

	var rsrc bytes.Buffer
	writeDir := func(numIDs int) {
		_ = binary.Write(&rsrc, binary.LittleEndian, uint32(0)) // Characteristics
		_ = binary.Write(&rsrc, binary.LittleEndian, uint32(0)) // TimeDateStamp
		_ = binary.Write(&rsrc, binary.LittleEndian, uint16(0)) // MajorVersion
		_ = binary.Write(&rsrc, binary.LittleEndian, uint16(0)) // MinorVersion
		_ = binary.Write(&rsrc, binary.LittleEndian, uint16(0)) // NumberOfNamedEntries
		_ = binary.Write(&rsrc, binary.LittleEndian, uint16(numIDs))
	}
	writeDirEntry := func(id uint32, off uint32, isSubdir bool) {
		_ = binary.Write(&rsrc, binary.LittleEndian, id)
		if isSubdir {
			off |= 0x80000000
		}
		_ = binary.Write(&rsrc, binary.LittleEndian, off)
	}

	// Root directory.
	writeDir(2)
	writeDirEntry(3, uint32(type3Off), true)   // RT_ICON
	writeDirEntry(14, uint32(type14Off), true) // RT_GROUP_ICON

	// RT_ICON directory.
	writeDir(n)
	for i := 0; i < n; i++ {
		writeDirEntry(uint32(i+1), uint32(langStart+i*langSize), true)
	}

	// RT_GROUP_ICON directory.
	writeDir(1)
	writeDirEntry(1, uint32(langStart+n*langSize), true)

	// Language directories (0x0409).
	for i := 0; i < n+1; i++ {
		writeDir(1)
		writeDirEntry(0x0409, uint32(dataEntryStart+i*16), false)
	}

	// Compute aligned data offsets & write IMAGE_RESOURCE_DATA_ENTRY records.
	type reloc struct {
		va uint32
	}
	var relocs []reloc
	var blobs [][]byte
	for _, e := range entries {
		blobs = append(blobs, e.data)
	}
	blobs = append(blobs, grpBytes)

	curDataOff := dataStart
	for _, blob := range blobs {
		relocs = append(relocs, reloc{va: uint32(rsrc.Len())})
		_ = binary.Write(&rsrc, binary.LittleEndian, uint32(curDataOff))
		_ = binary.Write(&rsrc, binary.LittleEndian, uint32(len(blob)))
		_ = binary.Write(&rsrc, binary.LittleEndian, uint32(0))
		_ = binary.Write(&rsrc, binary.LittleEndian, uint32(0))
		padded := (len(blob) + 3) &^ 3
		curDataOff += padded
	}

	// Append aligned data blobs.
	for _, blob := range blobs {
		rsrc.Write(blob)
		for rsrc.Len()%4 != 0 {
			rsrc.WriteByte(0)
		}
	}

	rsrcBytes := rsrc.Bytes()
	const coffHeaderSize = 20
	const secHeaderSize = 40
	rawDataPtr := uint32(coffHeaderSize + secHeaderSize)
	relocPtr := rawDataPtr + uint32(len(rsrcBytes))
	symPtr := relocPtr + uint32(len(relocs)*10)

	var out bytes.Buffer
	// COFF Header (20 bytes).
	_ = binary.Write(&out, binary.LittleEndian, uint16(0x8664)) // IMAGE_FILE_MACHINE_AMD64
	_ = binary.Write(&out, binary.LittleEndian, uint16(1))      // NumberOfSections
	_ = binary.Write(&out, binary.LittleEndian, uint32(0))      // TimeDateStamp
	_ = binary.Write(&out, binary.LittleEndian, symPtr)         // PointerToSymbolTable
	_ = binary.Write(&out, binary.LittleEndian, uint32(1))      // NumberOfSymbols
	_ = binary.Write(&out, binary.LittleEndian, uint16(0))      // SizeOfOptionalHeader
	_ = binary.Write(&out, binary.LittleEndian, uint16(0x0104)) // Characteristics

	// Section Header ".rsrc" (40 bytes).
	var secName [8]byte
	copy(secName[:], ".rsrc")
	out.Write(secName[:])
	_ = binary.Write(&out, binary.LittleEndian, uint32(0))                // VirtualSize
	_ = binary.Write(&out, binary.LittleEndian, uint32(0))                // VirtualAddress
	_ = binary.Write(&out, binary.LittleEndian, uint32(len(rsrcBytes)))   // SizeOfRawData
	_ = binary.Write(&out, binary.LittleEndian, rawDataPtr)               // PointerToRawData
	_ = binary.Write(&out, binary.LittleEndian, relocPtr)                 // PointerToRelocations
	_ = binary.Write(&out, binary.LittleEndian, uint32(0))                // PointerToLinenumbers
	_ = binary.Write(&out, binary.LittleEndian, uint16(len(relocs)))      // NumberOfRelocations
	_ = binary.Write(&out, binary.LittleEndian, uint16(0))                // NumberOfLinenumbers
	_ = binary.Write(&out, binary.LittleEndian, uint32(0x40000040))       // INITIALIZED_DATA | MEM_READ

	// Section raw data.
	out.Write(rsrcBytes)

	// Relocations (IMAGE_REL_AMD64_ADDR32NB = 0x0003).
	for _, rl := range relocs {
		_ = binary.Write(&out, binary.LittleEndian, rl.va)
		_ = binary.Write(&out, binary.LittleEndian, uint32(0)) // SymbolTableIndex = 0 (.rsrc)
		_ = binary.Write(&out, binary.LittleEndian, uint16(0x0003))
	}

	// Symbol table (1 symbol: ".rsrc", section 1, static).
	out.Write(secName[:])
	_ = binary.Write(&out, binary.LittleEndian, uint32(0)) // Value
	_ = binary.Write(&out, binary.LittleEndian, int16(1))  // SectionNumber = 1
	_ = binary.Write(&out, binary.LittleEndian, uint16(0)) // Type
	out.WriteByte(3)                                       // IMAGE_SYM_CLASS_STATIC
	out.WriteByte(0)                                       // NumberOfAuxSymbols

	// Empty string table (4-byte length = 4).
	_ = binary.Write(&out, binary.LittleEndian, uint32(4))

	return out.Bytes()
}

func main() {
	sizes := []int{16, 24, 32, 48, 64, 256}
	entries := make([]iconEntry, 0, len(sizes))

	for _, sz := range sizes {
		c := renderIconCanvas(sz)
		var data []byte
		if sz >= 256 {
			var err error
			data, err = encodePNG(c)
			if err != nil {
				panic(err)
			}
			// Also save a 256px PNG in assets/ for easy viewing/reference.
			if err := os.MkdirAll("assets", 0o755); err != nil {
				panic(err)
			}
			if err := os.WriteFile(filepath.Join("assets", "app_256.png"), data, 0o644); err != nil {
				panic(err)
			}
		} else {
			data = encodeBMP32(c)
		}
		entries = append(entries, iconEntry{size: sz, data: data})
	}

	icoBytes := buildICO(entries)
	if err := os.WriteFile(filepath.Join("assets", "app.ico"), icoBytes, 0o644); err != nil {
		panic(err)
	}

	sysoBytes := buildCOFFSyso(entries)
	if err := os.WriteFile("rsrc_windows_amd64.syso", sysoBytes, 0o644); err != nil {
		panic(err)
	}

	fmt.Printf("Generated assets/app.ico (%d bytes) and rsrc_windows_amd64.syso (%d bytes)\n", len(icoBytes), len(sysoBytes))
}
