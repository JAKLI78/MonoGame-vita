// MonoGame - Copyright (C) The MonoGame Team
// This file is subject to the terms and conditions defined in
// file 'LICENSE.txt', which is part of this source code package.

using System;
using System.Runtime.InteropServices;

namespace MonoGame.Framework.Utilities
{
    /// <summary>
    /// The Vita has no dynamic linking: native libraries (OpenAL) are linked into the app and
    /// their functions are looked up by name in its static symbol table.
    /// </summary>
    internal class FuncLoader
    {
        private static readonly IntPtr StaticLibrary = new IntPtr(1);

        [DllImport("mgvita", EntryPoint = "mgvita_get_symbol")]
        private static extern IntPtr GetSymbol([MarshalAs(UnmanagedType.LPStr)] string name);

        public static IntPtr LoadLibraryExt(string libname)
        {
            return StaticLibrary;
        }

        public static IntPtr LoadLibrary(string libname)
        {
            return StaticLibrary;
        }

        public static T LoadFunction<T>(IntPtr library, string function, bool throwIfNotFound = false)
        {
            var ret = GetSymbol(function);
            if (ret == IntPtr.Zero)
            {
                if (throwIfNotFound)
                    throw new EntryPointNotFoundException(function);
                return default(T);
            }

            return Marshal.GetDelegateForFunctionPointer<T>(ret);
        }
    }
}
