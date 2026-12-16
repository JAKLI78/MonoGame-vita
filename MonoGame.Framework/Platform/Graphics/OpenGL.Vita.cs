// MonoGame - Copyright (C) The MonoGame Team
// This file is subject to the terms and conditions defined in
// file 'LICENSE.txt', which is part of this source code package.

using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;

namespace MonoGame.OpenGL
{
    partial class GL
    {
        static partial void LoadPlatformEntryPoints()
        {
            // vitaGL implements OpenGL ES 2 (plus some desktop GL entry points)
            BoundApi = RenderApi.ES;
            LoadDrawPath();
        }

        // The GL calls each sprite draw call makes (~8), called without a GC transition: through a
        // delegate or a DllImport every native call costs ~2 us on the Vita (run67), mostly Mono's switch
        // to GC-safe mode and back, which reads thread-local storage twice. These vitaGL functions only
        // record state or queue GPU work, never block or call back into managed code, so the GC can
        // wait for them. The rest of GL keeps its delegates (OpenGL.cs).
        private static unsafe delegate* unmanaged[SuppressGCTransition]<BufferTarget, int, void> _bindBuffer;
        private static unsafe delegate* unmanaged[SuppressGCTransition]<BufferTarget, IntPtr, IntPtr, BufferUsageHint, void> _bufferData;
        private static unsafe delegate* unmanaged[SuppressGCTransition]<GLPrimitiveType, int, DrawElementsType, IntPtr, void> _drawElements;
        private static unsafe delegate* unmanaged[SuppressGCTransition]<int, int, VertexAttribPointerType, byte, int, IntPtr, void> _vertexAttribPointer;
        private static unsafe delegate* unmanaged[SuppressGCTransition]<int, void> _enableVertexAttribArray;
        private static unsafe delegate* unmanaged[SuppressGCTransition]<int, void> _disableVertexAttribArray;
        private static unsafe delegate* unmanaged[SuppressGCTransition]<TextureUnit, void> _activeTexture;
        private static unsafe delegate* unmanaged[SuppressGCTransition]<TextureTarget, int, void> _bindTexture;
        private static unsafe delegate* unmanaged[SuppressGCTransition]<int, int, float*, void> _uniform4fv;
        private static unsafe delegate* unmanaged[SuppressGCTransition]<int, void> _useProgram;

        private static unsafe void LoadDrawPath()
        {
            _bindBuffer = (delegate* unmanaged[SuppressGCTransition]<BufferTarget, int, void>)Entry("glBindBuffer");
            _bufferData = (delegate* unmanaged[SuppressGCTransition]<BufferTarget, IntPtr, IntPtr, BufferUsageHint, void>)Entry("glBufferData");
            _drawElements = (delegate* unmanaged[SuppressGCTransition]<GLPrimitiveType, int, DrawElementsType, IntPtr, void>)Entry("glDrawElements");
            _vertexAttribPointer = (delegate* unmanaged[SuppressGCTransition]<int, int, VertexAttribPointerType, byte, int, IntPtr, void>)Entry("glVertexAttribPointer");
            _enableVertexAttribArray = (delegate* unmanaged[SuppressGCTransition]<int, void>)Entry("glEnableVertexAttribArray");
            _disableVertexAttribArray = (delegate* unmanaged[SuppressGCTransition]<int, void>)Entry("glDisableVertexAttribArray");
            _activeTexture = (delegate* unmanaged[SuppressGCTransition]<TextureUnit, void>)Entry("glActiveTexture");
            _bindTexture = (delegate* unmanaged[SuppressGCTransition]<TextureTarget, int, void>)Entry("glBindTexture");
            _uniform4fv = (delegate* unmanaged[SuppressGCTransition]<int, int, float*, void>)Entry("glUniform4fv");
            _useProgram = (delegate* unmanaged[SuppressGCTransition]<int, void>)Entry("glUseProgram");
        }

        private static IntPtr Entry(string function)
        {
            var ret = VitaNative.GLGetProcAddress(function);
            if (ret == IntPtr.Zero)
                throw new EntryPointNotFoundException(function);
            return ret;
        }

        internal static unsafe void BindBuffer(BufferTarget target, int buffer) => _bindBuffer(target, buffer);
        internal static unsafe void BufferData(BufferTarget target, IntPtr size, IntPtr data, BufferUsageHint usage) => _bufferData(target, size, data, usage);
        internal static unsafe void DrawElements(GLPrimitiveType primitiveType, int count, DrawElementsType elementType, IntPtr offset) =>
            _drawElements(primitiveType, count, elementType, offset);
        internal static unsafe void VertexAttribPointer(int location, int elementCount, VertexAttribPointerType type, bool normalize, int stride, IntPtr data) =>
            _vertexAttribPointer(location, elementCount, type, normalize ? (byte)1 : (byte)0, stride, data);
        internal static unsafe void EnableVertexAttribArray(int attrib) => _enableVertexAttribArray(attrib);
        internal static unsafe void DisableVertexAttribArray(int attrib) => _disableVertexAttribArray(attrib);
        internal static unsafe void ActiveTexture(TextureUnit textureUnit) => _activeTexture(textureUnit);
        internal static unsafe void BindTexture(TextureTarget target, int id) => _bindTexture(target, id);
        internal static unsafe void Uniform4fv(int location, int size, float* values) => _uniform4fv(location, size, values);
        internal static unsafe void UseProgram(int program) => _useProgram(program);

        private static T LoadFunction<T>(string function, bool throwIfNotFound = false)
        {
            var ret = VitaNative.GLGetProcAddress(function);
            if (ret == IntPtr.Zero)
            {
                if (throwIfNotFound)
                    throw new EntryPointNotFoundException(function);
                return default(T);
            }

            return Marshal.GetDelegateForFunctionPointer<T>(ret);
        }

        private static IGraphicsContext PlatformCreateContext(IWindowInfo info)
        {
            return new GraphicsContext(info);
        }
    }
}
