// MonoGame - Copyright (C) The MonoGame Team
// This file is subject to the terms and conditions defined in
// file 'LICENSE.txt', which is part of this source code package.

using System;
using System.Threading.Tasks;

namespace Microsoft.Xna.Framework.Input
{
    // The system IME dialog (engine/vita/mgvita.c); the platform polls it once per frame.
    public static partial class KeyboardInput
    {
        private static TaskCompletionSource<string> tcs;
        private static string cancelResult;

        private static Task<string> PlatformShow(string title, string description, string defaultText, bool usePasswordMode)
        {
            tcs = new TaskCompletionSource<string>();
            cancelResult = defaultText;
            // The dialog has a title only; prefer the description when both are given
            string heading = string.IsNullOrEmpty(description) ? title : description;
            int error = VitaNative.ImeOpen(heading ?? "", defaultText ?? "", usePasswordMode);
            if (error != 0)
                tcs.SetException(new InvalidOperationException($"sceImeDialogInit failed: 0x{error:X8}"));
            return tcs.Task;
        }

        private static void PlatformCancel(string result)
        {
            cancelResult = result;
            VitaNative.ImeAbort();
        }

        internal static void PlatformUpdate()
        {
            if (tcs == null)
                return;
            string text;
            int status = VitaNative.ImePoll(out text);
            if (status < 0)
                return;
            var done = tcs;
            tcs = null;
            done.SetResult(status == 1 ? text : cancelResult);
        }
    }
}
