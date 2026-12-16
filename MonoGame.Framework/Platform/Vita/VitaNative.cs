// MonoGame - Copyright (C) The MonoGame Team
// This file is subject to the terms and conditions defined in
// file 'LICENSE.txt', which is part of this source code package.

using System;
using System.Runtime.InteropServices;

namespace Microsoft.Xna.Framework
{
    /// <summary>
    /// Calls into the native half of the Vita platform layer (engine/vita/mgvita.c),
    /// which is linked statically into the app and resolved by its P/Invoke table.
    /// </summary>
    internal static class VitaNative
    {
        private const string Lib = "mgvita";

        public const int ScreenWidth = 960;
        public const int ScreenHeight = 544;

        [StructLayout(LayoutKind.Sequential)]
        public struct PadState
        {
            public uint Buttons;
            public byte LX, LY, RX, RY;
        }

        [DllImport(Lib, EntryPoint = "mgvita_gl_init")]
        private static extern int GLInitNative(int width, int height);

        public static bool GLInit(int width, int height) => GLInitNative(width, height) != 0;

        [DllImport(Lib, EntryPoint = "mgvita_gl_swap")]
        public static extern void GLSwap();

        [DllImport(Lib, EntryPoint = "mgvita_gl_get_proc")]
        public static extern IntPtr GLGetProcAddress([MarshalAs(UnmanagedType.LPStr)] string name);

        [DllImport(Lib, EntryPoint = "mgvita_pad_read")]
        private static extern int ReadPadNative(out PadState pad);

        public static bool ReadPad(out PadState pad) => ReadPadNative(out pad) != 0;

        /// <summary>Front panel touches as (id, x, y) triples in screen pixels.</summary>
        [DllImport(Lib, EntryPoint = "mgvita_touch_read")]
        public static extern unsafe int ReadTouch(int* touches, int max);

        [DllImport(Lib, EntryPoint = "mgvita_ime_open", CharSet = CharSet.Unicode)]
        private static extern int ImeOpenNative(string title, string text, int password);

        /// <summary>Opens the system keyboard dialog; returns 0 or the native error code.</summary>
        public static int ImeOpen(string title, string text, bool password) => ImeOpenNative(title, text, password ? 1 : 0);

        [DllImport(Lib, EntryPoint = "mgvita_ime_poll")]
        private static extern unsafe int ImePollNative(char* text, int max);

        /// <summary>-1 while the dialog is open, then 1 (entered, text set) or 0 (canceled).</summary>
        public static unsafe int ImePoll(out string text)
        {
            char* buffer = stackalloc char[2049];
            int status = ImePollNative(buffer, 2049);
            text = status == 1 ? new string(buffer) : null;
            return status;
        }

        [DllImport(Lib, EntryPoint = "mgvita_ime_abort")]
        public static extern void ImeAbort();

        [DllImport(Lib, EntryPoint = "mgvita_get_symbol")]
        private static extern IntPtr GetSymbol([MarshalAs(UnmanagedType.LPStr)] string name);

        [DllImport(Lib, EntryPoint = "mgvita_float_probe")]
        private static extern float FloatProbe(float a, float b, float c, float d, float e);

        [DllImport(Lib, EntryPoint = "mgvita_float_probe"), SuppressGCTransition]
        private static extern float FloatProbeNoTransition(float a, float b, float c, float d, float e);

        /// <summary>The address of a native function of the app (mgvita_*, vitaGL, ...); throws when missing.</summary>
        public static IntPtr Symbol(string name)
        {
            var symbol = GetSymbol(name);
            if (symbol == IntPtr.Zero)
                throw new EntryPointNotFoundException(name);
            return symbol;
        }

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate float FloatProbeDelegate(float a, float b, float c, float d, float e);

        // What one native call costs as a DllImport, as a delegate over a function pointer (how
        // MonoGame's GL class calls vitaGL, ~10 calls per sprite draw call) and as an unmanaged
        // function pointer, with and without the GC transition, against the bare loop, logged once at startup
        // (run67: DllImport 2.02 us, delegate 2.02 us, fnptr 1.96 us; the GL draw path now goes without
        // the transition, OpenGL.Vita.cs)
        public static unsafe void LogCallCost()
        {
            const int N = 20000;
            IntPtr symbol = GetSymbol("mgvita_float_probe");
            if (symbol == IntPtr.Zero)
                return;
            var del = Marshal.GetDelegateForFunctionPointer<FloatProbeDelegate>(symbol);
            var fn = (delegate* unmanaged<float, float, float, float, float, float>)symbol;
            var fast = (delegate* unmanaged[SuppressGCTransition]<float, float, float, float, float, float>)symbol;
            float sum = 0;
            for (int i = 0; i < 100; i++)
                sum += FloatProbe(i, 1, 2, 3, 4) + del(i, 1, 2, 3, 4) + fn(i, 1, 2, 3, 4) + fast(i, 1, 2, 3, 4) +
                    FloatProbeNoTransition(i, 1, 2, 3, 4);

            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int i = 0; i < N; i++)
                sum += FloatProbe(i, 1, 2, 3, 4);
            long t1 = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int i = 0; i < N; i++)
                sum += del(i, 1, 2, 3, 4);
            long t2 = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int i = 0; i < N; i++)
                sum += fn(i, 1, 2, 3, 4);
            long t3 = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int i = 0; i < N; i++)
                sum += fast(i, 1, 2, 3, 4);
            long t4 = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int i = 0; i < N; i++)
                sum += i + 1f + 2f + 3f + 4f;
            long t5 = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int i = 0; i < N; i++)
                sum += FloatProbeNoTransition(i, 1, 2, 3, 4);
            long t6 = System.Diagnostics.Stopwatch.GetTimestamp();
            double us = 1e6 / System.Diagnostics.Stopwatch.Frequency / N;
            Console.Error.WriteLine($"native call: DllImport {(t1 - t0) * us:F2} us, delegate {(t2 - t1) * us:F2} us, fnptr {(t3 - t2) * us:F2} us, " +
                $"fnptr without GC transition {(t4 - t3) * us:F2} us, DllImport without GC transition {(t6 - t5) * us:F2} us, " +
                $"bare loop {(t5 - t4) * us:F2} us ({sum})");
        }

        // What SpriteBatch.Draw and End cost per sprite, logged once at startup: 2,000 sprites as the game's
        // world batch draws them (depth-sorted, source rectangle, scale 4), invisible (transparent)
        public static unsafe void LogSpriteCost(Graphics.GraphicsDevice device)
        {
            const int N = 2000;
            using var texture = new Graphics.Texture2D(device, 16, 16);
            using var batch = new Graphics.SpriteBatch(device);
            var source = new Rectangle(0, 0, 8, 8);
            long t0 = 0, t1 = 0, t2 = 0;
            // The first pass warms up; one method without a lambda, so it is AOT-compiled whole (aot-methods.txt)
            for (int pass = 0; pass < 2; pass++)
            {
                batch.Begin(Graphics.SpriteSortMode.FrontToBack, Graphics.BlendState.AlphaBlend, Graphics.SamplerState.PointClamp);
                t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                for (int i = 0; i < N; i++)
                    batch.Draw(texture, new Vector2(i % 900, i % 500), source, Color.Transparent, 0f, Vector2.Zero, 4f,
                        Graphics.SpriteEffects.None, i * 7919 % 1000 / 1000f);
                t1 = System.Diagnostics.Stopwatch.GetTimestamp();
                batch.End();
                t2 = System.Diagnostics.Stopwatch.GetTimestamp();
            }
            double us = 1e6 / System.Diagnostics.Stopwatch.Frequency / N;
            Console.Error.WriteLine($"sprite cost: Draw {(t1 - t0) * us:F2} us, End {(t2 - t1) * us:F2} us per sprite ({N}, depth-sorted)");

            // The same, piece by piece (run87: Draw 3.12 us, End 2.26 us per sprite with its math and sort in C)
            var batcher = new Graphics.SpriteBatcher(device);
            var items = new Graphics.SpriteBatchItem[N];
            var drawScaled = (delegate* unmanaged[SuppressGCTransition]<Graphics.VertexPositionColorTexture*, float, float, int, int,
                int, int, float, float, uint, float, float, float, float, float, int, float, void>)Symbol("mgvita_sprite_draw_scaled");
            var sort = (delegate* unmanaged[SuppressGCTransition]<float*, int, Graphics.VertexPositionColorTexture*,
                Graphics.VertexPositionColorTexture*, int*, int>)Symbol("mgvita_sprite_sort");
            var keys = new float[N];
            var order = new int[N];
            var vertices = new Graphics.VertexPositionColorTexture[4 * N];
            var sorted = new Graphics.VertexPositionColorTexture[4 * N];
            for (int i = 0; i < N; i++)
                keys[i] = i * 7919 % 1000 / 1000f;
            long p0 = 0, p1 = 0, p2 = 0, p3 = 0, p4 = 0, p5 = 0, p6 = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                p0 = System.Diagnostics.Stopwatch.GetTimestamp();
                for (int i = 0; i < N; i++)
                {
                    var item = batcher.CreateBatchItem();
                    item.Texture = texture;
                    item.SortKey = keys[i];
                    items[i] = item;
                }
                p1 = System.Diagnostics.Stopwatch.GetTimestamp();
                for (int i = 0; i < N; i++)
                    drawScaled(items[i]._vitaVertices, i % 900, i % 500, 0, 0, 8, 8, 1 / 16f, 1 / 16f, 0, 0, 0, 0, 4, 4, 0, 0);
                p2 = System.Diagnostics.Stopwatch.GetTimestamp();
                batcher.DrawBatch(Graphics.SpriteSortMode.FrontToBack, null);
                p3 = System.Diagnostics.Stopwatch.GetTimestamp();
                fixed (float* k = keys)
                fixed (int* o = order)
                fixed (Graphics.VertexPositionColorTexture* v = vertices, d = sorted)
                {
                    sort(k, N, v, d, o);
                    p4 = System.Diagnostics.Stopwatch.GetTimestamp();
                    device.VitaSetSpriteVertices(d, 4 * N);
                    p5 = System.Diagnostics.Stopwatch.GetTimestamp();
                }
                for (int i = 0; i < N; i++)
                    items[i] = null;
                p6 = System.Diagnostics.Stopwatch.GetTimestamp();
            }
            batcher.Dispose();
            Console.Error.WriteLine($"sprite cost parts: item+texture+key {(p1 - p0) * us:F2} us, vertices in C {(p2 - p1) * us:F2} us, " +
                $"DrawBatch {(p3 - p2) * us:F2} us, sort in C {(p4 - p3) * us:F2} us, vertex upload {(p5 - p4) * us:F2} us, " +
                $"array store loop {(p6 - p5) * us:F2} us per sprite");
        }
    }
}
