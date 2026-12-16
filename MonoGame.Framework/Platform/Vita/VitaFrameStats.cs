// MonoGame - Copyright (C) The MonoGame Team
// This file is subject to the terms and conditions defined in
// file 'LICENSE.txt', which is part of this source code package.

using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Microsoft.Xna.Framework
{
    // Where a frame's time goes on the Vita, logged to stderr every few seconds:
    //   frames: 52 in 5.0 s (10.4 fps), update 41.2/88.0 ms, draw 30.1/45.2, present 22.0/30.5, rest 2.1, gcs +3/+0/+0, main cpu 97%
    // update / draw / present are average/max ms per frame (Game.Update, Game.Draw and the GPU swap in
    // EndDraw), rest is the loop's own time (input, timing); gcs are collections per generation since the last line;
    // main cpu is the main thread's cpu time as a share of the wall time; loop splits rest into the run loop's
    // input, the tick's fixed-step wait and the queued main-thread actions; net cpu is the network thread's share;
    // log is the longest stderr write since the last report (on the log thread, not the main thread).
    // A second line lists the game methods GamePatcher's MethodTimingPatch times (TimeEnter/TimeExit):
    //   timed: collision 210.3 ms 4210x, terrain 80.1 ms 1500x, ...
    // as main-thread ms and calls per frame; slots under 0.05 ms are left out, except pure counts (Count).
    public static class VitaFrameStats
    {
        // Env VITA_PERF=1 (env.txt): full performance, no stats: every timer, counter and report here returns at
        // once (StardewVita and the launcher read it too)
        public static readonly bool Enabled = Environment.GetEnvironmentVariable("VITA_PERF") != "1";
        // env VITA_GPU_FINISH=1: Present first waits for the GPU to finish the frame (glFinish) and times that as
        // "gpuFinish", the GPU's work left after the CPU submitted the frame. It stops CPU and GPU from overlapping,
        // so it costs frame rate; for measuring only.
        public static readonly bool GpuFinish = Environment.GetEnvironmentVariable("VITA_GPU_FINISH") == "1";

        const double ReportSeconds = 5;
        // The clock is the process time in microseconds, read without a GC transition: Stopwatch's
        // clock_gettime P/Invoke cost ~2 us per read, twice per timed call (~4.7 us per pair, run65)
        const double TicksPerMs = 1000.0;

        [DllImport("mgvita", EntryPoint = "mgvita_time_us"), SuppressGCTransition]
        static extern long Now();

        // The calling thread's cpu time (mgvita.c: {priority, affinity, last cpu, cpu us low, high})
        [DllImport("mgvita", EntryPoint = "mgvita_thread_info")]
        static extern unsafe int ThreadInfo(int thid, int* info);

        // The main thread's states since the last call (mgvita.c, env VITA_WAIT_PROBE); 0 when the probe is off
        [DllImport("mgvita", EntryPoint = "mgvita_wait_report")]
        static extern unsafe int WaitReport(byte* buf, int size);

        static unsafe string WaitLine()
        {
            byte* buf = stackalloc byte[512];
            int len = WaitReport(buf, 512);
            return len > 0 ? "main thread: " + System.Text.Encoding.ASCII.GetString(buf, len) : null;
        }

        static unsafe long ThreadCpuUs(int thid)
        {
            int* info = stackalloc int[5];
            return ThreadInfo(thid, info) < 0 ? 0 : (uint)info[3] | (long)info[4] << 32;
        }

        // The main thread's cpu time at the report's start: under ~100% of the wall time, another thread
        // (a network thread, the GC) shares its core
        static long reportStartCpu;
        // The lines go to stderr (unbuffered, on the memory card) from a thread of their own: a write there can
        // stall for seconds (run115: a 3-line report took the main thread 2.7 s while another thread wrote a heap
        // trace). The longest write since the last report is logged as "log".
        static readonly object logLock = new object();
        static System.Text.StringBuilder logPending = new System.Text.StringBuilder(), logWriting = new System.Text.StringBuilder();
        static System.Threading.Thread logThread;
        static long logMaxWriteUs;

        static void Log(string line)
        {
            lock (logLock)
            {
                logPending.Append(line).Append('\n');
                System.Threading.Monitor.Pulse(logLock);
            }
            if (logThread == null)
            {
                logThread = new System.Threading.Thread(LogLoop) { IsBackground = true, Name = "VitaFrameStats log" };
                logThread.Start();
            }
        }

        static void LogLoop()
        {
            while (true)
            {
                lock (logLock)
                {
                    while (logPending.Length == 0)
                        System.Threading.Monitor.Wait(logLock);
                    (logPending, logWriting) = (logWriting, logPending);
                }
                long start = Now();
                Console.Error.Write(logWriting.ToString());
                logWriting.Clear();
                long us = Now() - start;
                if (us > System.Threading.Interlocked.Read(ref logMaxWriteUs))
                    System.Threading.Interlocked.Exchange(ref logMaxWriteUs, us);
            }
        }

        // The game's network thread (Lidgren's NetworkLoop, tools/GamePatcher/LidgrenPatch.cs), reported
        // as "net cpu" beside the main thread
        static int networkThread;
        static long reportStartNetCpu;

        public static unsafe void WatchNetworkThread()
        {
            int* info = stackalloc int[5];
            int thid = ThreadInfo(0, info);
            if (thid > 0)
            {
                networkThread = thid;
                reportStartNetCpu = 0;
            }
        }

        // Input, Tick and Queue are the run loop's steps (VitaGamePlatform.RunLoop); Tick holds Update, Draw
        // and Present, the rest of it is the fixed-step wait
        public enum Part { Update, Draw, Present, Input, Tick, Queue }
        const int PartCount = 6;

        static readonly long[] total = new long[PartCount], max = new long[PartCount], frameTicks = new long[PartCount];
        static long reportStart;
        static int frames;
        static readonly int[] lastGcs = new int[3];

        public const int Slots = 512;
        // MonoGame's own slots at the top (SpriteBatcher, GraphicsDevice); GamePatcher's MethodTimingPatch uses the rest
        public const int SpritesSlot = Slots - 1, SortSlot = Slots - 2, FlushSlot = Slots - 3,
            StateSlot = Slots - 4, DrawSlot = Slots - 5, RenderTargetSlot = Slots - 6, GpuFinishSlot = Slots - 7, EngineSlots = 7;
        static readonly string[] timedNames = new string[Slots];
        static readonly long[] timedTicks = new long[Slots];
        static readonly int[] timedCalls = new int[Slots], timedDepth = new int[Slots];
        static int mainThreadId;
        // A frame whose update and draw take longer than this gets a line of its own with the slots
        // it spent the time in (run78: 1.2-1.5 s stalls the 5 s averages could not place)
        const double SlowFrameMs = 300;
        static readonly long[] frameStartTicks = new long[Slots];
        static int frameStartGcs;

        // Only the outermost main-thread call of a slot is timed
        public static long TimeEnter(int slot)
        {
            if (!Enabled || Environment.CurrentManagedThreadId != mainThreadId)
                return 0;
            timedCalls[slot]++;
            return timedDepth[slot]++ == 0 ? Now() : 0;
        }

        public static void TimeExit(int slot, long start, string name)
        {
            if (!Enabled || Environment.CurrentManagedThreadId != mainThreadId)
                return;
            if (--timedDepth[slot] == 0)
                timedTicks[slot] += Now() - start;
            timedNames[slot] ??= name;
        }

        // A count without a time, e.g. sprites per frame
        public static void Count(int slot, int n, string name)
        {
            if (!Enabled || Environment.CurrentManagedThreadId != mainThreadId)
                return;
            timedCalls[slot] += n;
            timedNames[slot] ??= name;
        }

        // SpriteBatch draw calls per texture: a texture with many runs is split up by others in the
        // depth order. The "texture runs:" line lists the top ones per frame. Counted on the texture
        // and in a plain array: generic collections may stay interpreted under profile-only AOT.
        static Graphics.Texture[] runTextures = new Graphics.Texture[256];
        static int runTextureCount;
        const int TopTextures = 10;

        public static void CountTextureRun(Graphics.Texture texture)
        {
            if (!Enabled || Environment.CurrentManagedThreadId != mainThreadId || texture == null)
                return;
            if (texture._vitaRuns++ == 0)
            {
                if (runTextureCount == runTextures.Length)
                    Array.Resize(ref runTextures, runTextureCount * 2);
                runTextures[runTextureCount++] = texture;
            }
        }

        static string TextureRunsLine(int frames)
        {
            var line = new System.Text.StringBuilder("texture runs:");
            for (int n = 0; n < TopTextures; n++)
            {
                int top = -1;
                for (int i = 0; i < runTextureCount; i++)
                    if (runTextures[i]._vitaRuns > 0 && (top < 0 || runTextures[i]._vitaRuns > runTextures[top]._vitaRuns))
                        top = i;
                if (top < 0)
                    break;
                var t = runTextures[top];
                string name = string.IsNullOrEmpty(t.Name) && t is Graphics.Texture2D t2 ? $"{t2.Width}x{t2.Height}" : t.Name;
                line.Append($" {name} {t._vitaRuns / (double)frames:F1},");
                // Taken; negative so it is not picked again, reset below
                t._vitaRuns = -t._vitaRuns;
            }
            if (line[line.Length - 1] == ',')
                line.Length--;
            line.Append($" ({runTextureCount} textures)");
            for (int i = 0; i < runTextureCount; i++)
            {
                runTextures[i]._vitaRuns = 0;
                runTextures[i] = null;
            }
            runTextureCount = 0;
            return line.ToString();
        }

        public static long Start() => Enabled ? Now() : 0;

        public static void End(Part part, long start)
        {
            if (Enabled)
                frameTicks[(int)part] += Now() - start;
        }

        // Once per pass of the run loop
        public static void FrameDone()
        {
            if (!Enabled)
                return;
            long now = Now();
            // Nothing timed is running between frames; an exception thrown through a timed method
            // skips its TimeExit
            Array.Clear(timedDepth);
            if (reportStart == 0)
            {
                mainThreadId = Environment.CurrentManagedThreadId;
                reportStart = now;
                reportStartCpu = ThreadCpuUs(0);
                for (int g = 0; g < 3; g++)
                    lastGcs[g] = GC.CollectionCount(g);
                Array.Clear(frameTicks);
                return;
            }
            if ((frameTicks[(int)Part.Update] + frameTicks[(int)Part.Draw]) / TicksPerMs > SlowFrameMs)
                ReportSlowFrame();
            for (int p = 0; p < PartCount; p++)
            {
                total[p] += frameTicks[p];
                max[p] = Math.Max(max[p], frameTicks[p]);
                frameTicks[p] = 0;
            }
            frames++;

            double seconds = (now - reportStart) / 1e6;
            if (seconds < ReportSeconds)
            {
                FrameStart();
                return;
            }
            double frameMs = (now - reportStart) / TicksPerMs / frames;
            double rest = frameMs;
            var parts = new string[3];
            for (int p = 0; p < 3; p++)
            {
                double avg = total[p] / TicksPerMs / frames;
                rest -= avg;
                parts[p] = $"{avg:F1}/{max[p] / TicksPerMs:F1}";
            }
            long cpu = ThreadCpuUs(0);
            long netCpu = networkThread != 0 ? ThreadCpuUs(networkThread) : 0;
            // The server stopped: its thread is gone (run120 printed "net cpu -695%")
            if (netCpu == 0)
                networkThread = 0;
            // The run loop's parts besides the game's: input, the tick's own wait, the queued main-thread actions
            double Avg(Part p) => total[(int)p] / TicksPerMs / frames;
            double tickWait = Avg(Part.Tick) - Avg(Part.Update) - Avg(Part.Draw) - Avg(Part.Present);
            string loop = $", loop: input {Avg(Part.Input):F1}, wait {tickWait:F1}, queue {Avg(Part.Queue):F1}"
                + (networkThread != 0 && reportStartNetCpu != 0 ? $", net cpu {(netCpu - reportStartNetCpu) / 1e4 / seconds:F0}%" : "");
            reportStartNetCpu = netCpu;
            loop += $", log {System.Threading.Interlocked.Exchange(ref logMaxWriteUs, 0) / 1000.0:F1} ms";
            var gcs = new int[3];
            for (int g = 0; g < 3; g++)
            {
                int count = GC.CollectionCount(g);
                gcs[g] = count - lastGcs[g];
                lastGcs[g] = count;
            }
            Log($"frames: {frames} in {seconds:F1} s ({frames / seconds:F1} fps), update {parts[0]} ms, draw {parts[1]}, present {parts[2]}, rest {rest:F1}, gcs +{gcs[0]}/+{gcs[1]}/+{gcs[2]}, main cpu {(cpu - reportStartCpu) / 1e4 / seconds:F0}%{loop}");
            string wait = WaitLine();
            if (wait != null)
                Log(wait);
            var timed = new System.Text.StringBuilder("timed:");
            for (int slot = 0; slot < Slots; slot++)
            {
                double ms = timedTicks[slot] / TicksPerMs / frames;
                if (timedNames[slot] != null && (ms >= 0.05 || timedTicks[slot] == 0 && timedCalls[slot] > 0))
                    timed.Append($" {timedNames[slot]} {ms:F1} ms {timedCalls[slot] / frames}x,");
            }
            Log(timed.ToString().TrimEnd(','));
            Log(TextureRunsLine(frames));
            Array.Clear(timedTicks);
            Array.Clear(timedCalls);
            Array.Clear(total);
            Array.Clear(max);
            frames = 0;
            reportStart = now;
            reportStartCpu = cpu;
            FrameStart();
        }

        static void FrameStart()
        {
            Array.Copy(timedTicks, frameStartTicks, Slots);
            frameStartGcs = GC.CollectionCount(0);
        }

        static void ReportSlowFrame()
        {
            var line = new System.Text.StringBuilder(
                $"slow frame: update {frameTicks[(int)Part.Update] / TicksPerMs:F0} ms, draw {frameTicks[(int)Part.Draw] / TicksPerMs:F0}, gcs +{GC.CollectionCount(0) - frameStartGcs}:");
            for (int slot = 0; slot < Slots; slot++)
            {
                double ms = (timedTicks[slot] - frameStartTicks[slot]) / TicksPerMs;
                if (timedNames[slot] != null && ms >= 5)
                    line.Append($" {timedNames[slot]} {ms:F0},");
            }
            Log(line.ToString().TrimEnd(','));
        }
    }
}
