// MonoGame - Copyright (C) The MonoGame Team
// This file is subject to the terms and conditions defined in
// file 'LICENSE.txt', which is part of this source code package.

using System;
using System.Runtime.InteropServices;

namespace Microsoft.Xna.Framework.Graphics
{
    /// <summary>
    /// Expands GL_PALETTE{4,8}_RGBA8_OES data (palette, then indices; P4 rows padded to whole bytes,
    /// first pixel in the high nibble) to packed RGBA8 pixels.
    /// </summary>
    internal static class PaletteDecoder
    {
        internal static void Decode(byte[] data, bool palette4, int textureWidth, int x, int y, int w, int h, Span<uint> dst)
        {
            int paletteBytes = (palette4 ? 16 : 256) * 4;
            ReadOnlySpan<uint> palette = MemoryMarshal.Cast<byte, uint>(data.AsSpan(0, paletteBytes));
            ReadOnlySpan<byte> indices = data.AsSpan(paletteBytes);
            int stride = palette4 ? (textureWidth + 1) / 2 : textureWidth;
            int i = 0;
            for (int row = y; row < y + h; row++)
            {
                ReadOnlySpan<byte> line = indices.Slice(row * stride, stride);
                for (int col = x; col < x + w; col++)
                {
                    int index = !palette4 ? line[col] : (col & 1) == 0 ? line[col >> 1] >> 4 : line[col >> 1] & 0xF;
                    dst[i++] = palette[index];
                }
            }
        }
    }
}
