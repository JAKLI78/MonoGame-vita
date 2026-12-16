# PS Vita platform backend

This branch (`vita`) adds a PlayStation Vita platform backend to MonoGame, on top of
ConcernedApe's Stardew Valley branch. It exists for the
[Stardew Valley Vita port](https://github.com/JAKLI78/stardew-valley-vita) but the backend
itself is not game-specific.

Upstream's own README is unchanged — see [README.md](README.md).

## What this branch adds

| Area | Files |
|---|---|
| Platform | `Platform/Vita/VitaGamePlatform.cs`, `VitaGameWindow.cs`, `VitaNative.cs`, `VitaContentPack.cs`, `VitaFrameStats.cs`, `VitaSpriteAtlas.cs` |
| Graphics | `Platform/Graphics/GraphicsContext.Vita.cs`, `OpenGL.Vita.cs`, `Texture2D.Paletted.OpenGL.cs`, `Graphics/PaletteDecoder.cs` |
| Device/input | `Platform/GraphicsDeviceManager.Vita.cs`, `Platform/Input/GamePad.Vita.cs`, `KeyboardInput.Vita.cs` |
| Loader | `Platform/Utilities/FuncLoader.Vita.cs` |
| Project | `MonoGame.Framework/MonoGame.Framework.Vita.csproj` |

Changes to existing files, beyond the backend:

- **Paletted textures.** `Texture2DReader` accepts two custom surface formats — `SURFACE_P4`
  (16-entry RGBA8 palette, 4 bpp) and `SURFACE_P8` (256-entry, 8 bpp) — and uploads them with
  `glCompressedTexImage2D(GL_PALETTE{4,8}_RGBA8_OES)` unchanged, avoiding full-RGBA expansion.
  Verified on device.
- **`TitleContainer`.** The content root comes from the `MonoGame.TitleLocation` AppContext key,
  defaulting to `app0:/`.
- **`VitaContentPack`.** Reads title files in place from a *stored* (uncompressed) zip, one
  `FileStream` window per open, case-insensitive and seekable. A loose file under the content
  root takes precedence.
- **XACT / `WaveBank`.** Streams roughly a second of MS-ADPCM at a time instead of loading whole
  tracks, and fixes a deadlock where `BufferNeeded` could be raised up to three times in a row
  and a missed signal left the reader waiting for buffers while holding the instance lock,
  hanging the main thread in `Cue.Update`. The `AutoResetEvent` is now a `ManualResetEvent`.

## Building

The backend needs the Vita runtime's `System.Private.CoreLib.dll` and vitaGL, so it is built as
part of the port rather than standalone:

```bash
dotnet build MonoGame.Framework/MonoGame.Framework.Vita.csproj -c Release
```

Output lands at `Artifacts/MonoGame.Framework/Vita/Release/net8.0/MonoGame.Framework.dll`, which
the port's `game/build.sh` consumes. See that repository for the full toolchain and build order.

## Backend notes

Audio and `Microsoft.Xna.Framework.Graphics.SpriteBatch` must stay on Mono's AOT backend; with
LLVM they return through a saved LR of 0 (first sound, and `SpriteBatch.Setup` via `Begin` in
Immediate mode). The port sets `MONO_AOT_LLVM_EXCLUDE` accordingly. The root cause is unresolved
and is not a MonoGame bug as far as anyone has established — it sits at the LLVM-to-Mono native
wrapper boundary.

## Licence

Microsoft Public License (Ms-PL), unchanged from upstream — see [LICENSE.txt](LICENSE.txt).
