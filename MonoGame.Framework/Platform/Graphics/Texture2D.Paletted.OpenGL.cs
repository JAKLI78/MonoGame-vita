// MonoGame - Copyright (C) The MonoGame Team
// This file is subject to the terms and conditions defined in
// file 'LICENSE.txt', which is part of this source code package.

using System.Runtime.InteropServices;
using System.Threading;
using MonoGame.OpenGL;

namespace Microsoft.Xna.Framework.Graphics
{
    // Paletted storage for Color textures loaded from Palette8/Palette4 content.
    // The texture stays SurfaceFormat.Color to the game; any partial SetData promotes it to RGBA.
    public partial class Texture2D
    {
        // Kept for GetData: paletted GL textures can't be read back through a framebuffer.
        private byte[] _paletteData;
        private bool _palette4;

        /// <summary>Bytes of paletted data all live textures keep for GetData (diagnostics).</summary>
        public static long PalettedBytes => Interlocked.Read(ref _palettedBytes);
        private static long _palettedBytes;

        private void SetPaletteStorage(byte[] data, bool palette4)
        {
            Interlocked.Add(ref _palettedBytes, (data?.Length ?? 0) - (_paletteData?.Length ?? 0));
            _paletteData = data;
            _palette4 = palette4;
        }

        protected override void Dispose(bool disposing)
        {
            if (!IsDisposed)
                SetPaletteStorage(null, false);
#if VITA
            _vitaAtlas = null; // drawing it must still fail as disposed
#endif
            base.Dispose(disposing);
        }

        internal void SetPalettedData(byte[] data, bool palette4)
        {
            if (!GraphicsDevice.GraphicsCapabilities.SupportsPalettedTextures)
            {
                var pixels = new uint[ActualWidth * ActualHeight];
                PaletteDecoder.Decode(data, palette4, ActualWidth, 0, 0, ActualWidth, ActualHeight, pixels);
                PlatformSetDataBody(0, pixels, 0, pixels.Length);
                return;
            }

            var prevTexture = GraphicsExtensions.GetBoundTexture2D();
            if (prevTexture != glTexture)
            {
                GL.BindTexture(TextureTarget.Texture2D, glTexture);
                GraphicsExtensions.CheckGLError();
            }

            var dataHandle = GCHandle.Alloc(data, GCHandleType.Pinned);
            try
            {
                var format = palette4 ? PixelInternalFormat.Palette4Rgba8Oes : PixelInternalFormat.Palette8Rgba8Oes;
                GL.CompressedTexImage2D(TextureTarget.Texture2D, 0, format, ActualWidth, ActualHeight, 0, data.Length, dataHandle.AddrOfPinnedObject());
                GraphicsExtensions.CheckGLError();
            }
            finally
            {
                dataHandle.Free();
            }

            if (prevTexture != glTexture)
            {
                GL.BindTexture(TextureTarget.Texture2D, prevTexture);
                GraphicsExtensions.CheckGLError();
            }

            SetPaletteStorage(data, palette4);
            SetGpuBytes(palette4 ? (long)ActualWidth * ActualHeight / 2 + 64 : (long)ActualWidth * ActualHeight + 1024);
        }

        private void PromoteFromPalette()
        {
            if (_paletteData == null)
                return;
            var pixels = new uint[ActualWidth * ActualHeight];
            PaletteDecoder.Decode(_paletteData, _palette4, ActualWidth, 0, 0, ActualWidth, ActualHeight, pixels);
            PlatformSetDataBody(0, pixels, 0, pixels.Length);
        }
    }
}
