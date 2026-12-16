// MonoGame - Copyright (C) The MonoGame Team
// This file is subject to the terms and conditions defined in
// file 'LICENSE.txt', which is part of this source code package.

using System;
using System.IO;
using MonoGame.Framework.Utilities;

namespace Microsoft.Xna.Framework
{
    partial class TitleContainer
    {
        static partial void PlatformInit()
        {
#if VITA
            // The package root (managed code lives in app0:/managed), unless the app points
            // AppContext data "MonoGame.TitleLocation" elsewhere before the first content access
            Location = AppContext.GetData("MonoGame.TitleLocation") as string ?? "app0:/";
            // Packed title files (see VitaContentPack); loose files next to it take precedence
            var packPath = Path.Combine(Location, "Content.zip");
            if (File.Exists(packPath))
                _pack = new VitaContentPack(packPath);
#elif WINDOWS || DESKTOPGL
#if DESKTOPGL
            // Check for the package Resources Folder first. This is where the assets
            // will be bundled.
            if (CurrentPlatform.OS == OS.MacOSX)
                Location = Path.Combine (AppDomain.CurrentDomain.BaseDirectory, "..", "Resources");
            if (!Directory.Exists (Location))
#endif
            Location = AppDomain.CurrentDomain.BaseDirectory;
#endif
        }

#if VITA
        private static VitaContentPack _pack;
#endif

        private static Stream PlatformOpenStream(string safeName)
        {
            var absolutePath = Path.Combine(Location, safeName);
#if VITA
            if (_pack != null && !File.Exists(absolutePath))
                return _pack.Open(safeName);
#endif
            return File.OpenRead(absolutePath);
        }
    }
}

