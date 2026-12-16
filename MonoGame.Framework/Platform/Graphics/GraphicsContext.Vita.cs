// MonoGame - Copyright (C) The MonoGame Team
// This file is subject to the terms and conditions defined in
// file 'LICENSE.txt', which is part of this source code package.

using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MonoGame.OpenGL
{
    /// <summary>
    /// vitaGL has a single implicit context, created with the window by VitaGameWindow.
    /// </summary>
    internal class GraphicsContext : IGraphicsContext, IDisposable
    {
        private bool _disposed;

        // vitaGL always waits for vblank
        public int SwapInterval { get; set; } = 1;

        public bool IsDisposed
        {
            get { return _disposed; }
        }

        public bool IsCurrent
        {
            get { return true; }
        }

        public GraphicsContext(IWindowInfo info)
        {
            OpenGL.GL.LoadEntryPoints();
        }

        public void MakeCurrent(IWindowInfo info)
        {
        }

        public void SwapBuffers()
        {
            if (!_disposed)
                VitaNative.GLSwap();
        }

        public void Dispose()
        {
            _disposed = true;
        }
    }
}
