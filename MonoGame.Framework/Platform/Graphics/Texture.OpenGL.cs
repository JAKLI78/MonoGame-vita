// MonoGame - Copyright (C) The MonoGame Team
// This file is subject to the terms and conditions defined in
// file 'LICENSE.txt', which is part of this source code package.

using MonoGame.OpenGL;

namespace Microsoft.Xna.Framework.Graphics
{
    public abstract partial class Texture
    {
        internal int glTexture = -1;
        internal TextureTarget glTarget;
        internal TextureUnit glTextureUnit = TextureUnit.Texture0;
        internal PixelInternalFormat glInternalFormat;
        internal PixelFormat glFormat;
        internal PixelType glType;
        internal SamplerState glLastSamplerState;

        private void PlatformGraphicsDeviceResetting()
        {
            DeleteGLTexture();
            glLastSamplerState = null;
        }

        protected override void Dispose(bool disposing)
        {
            if (!IsDisposed)
            {
                DeleteGLTexture();
                glLastSamplerState = null;
            }

            base.Dispose(disposing);
        }

        protected void DeleteGLTexture()
        {
            if (glTexture > 0)
            {
                GraphicsDevice.DisposeTexture(glTexture);
            }
            glTexture = -1;
            SetGpuBytes(0);
        }

        // Diagnostics: the GPU memory live textures take (size of their storage format; render
        // targets also counted on their own, without their depth buffers)
        public static long GpuBytes => System.Threading.Interlocked.Read(ref _gpuBytes);
        public static int GpuTextures => _gpuTextures;
        public static long RenderTargetBytes => System.Threading.Interlocked.Read(ref _renderTargetBytes);
        private static long _gpuBytes, _renderTargetBytes;
        private static int _gpuTextures;
        private long _textureGpuBytes;

        internal void SetGpuBytes(long bytes)
        {
            if (bytes == _textureGpuBytes)
                return;
            if (_textureGpuBytes == 0)
                System.Threading.Interlocked.Increment(ref _gpuTextures);
            else if (bytes == 0)
                System.Threading.Interlocked.Decrement(ref _gpuTextures);
            System.Threading.Interlocked.Add(ref _gpuBytes, bytes - _textureGpuBytes);
            if (this is IRenderTarget)
                System.Threading.Interlocked.Add(ref _renderTargetBytes, bytes - _textureGpuBytes);
            _textureGpuBytes = bytes;
        }
    }
}

