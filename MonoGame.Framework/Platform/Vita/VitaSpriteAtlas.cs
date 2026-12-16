// MonoGame - Copyright (C) The MonoGame Team
// This file is subject to the terms and conditions defined in
// file 'LICENSE.txt', which is part of this source code package.

using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework.Graphics;

namespace Microsoft.Xna.Framework
{
    // One texture page for the small sprite sheets that alternate within a depth-sorted world batch.
    // Every change of texture in a batch is a draw call (~74 us each, run67), and on a grassy farm
    // the grass, object, shadow and tree sheets interleave by depth: 29 + 29 + 16 + 37 runs per
    // frame. Each sheet loaded under one of the names below is copied into the page by rendering it
    // there (any format, paletted included) at the start of the next frame, outside the game's
    // batches; from then on SpriteBatch draws it from the page (Texture2D._vitaAtlas), so those
    // sprites share one texture and one draw call. SpriteBatch keeps the original texture whenever
    // the page could look different: a custom effect, a sampler that filters or wraps, a source
    // rectangle outside the texture. A sheet that no longer fits stays a texture of its own.
    internal static class VitaSpriteAtlas
    {
        private const int PageWidth = 512, PageHeight = 1024, Gap = 1;

        // Content names (prefixes) of the sheets to share the page
        private static readonly string[] Members =
        {
            "Maps\\springobjects", "TerrainFeatures\\grass", "LooseSprites\\shadow", "TerrainFeatures\\tree",
            "TerrainFeatures\\hoeDirt",
        };

        private static RenderTarget2D _page;
        // Shelf packing: rows from the top with a fixed height each, the first that fits takes a sheet
        // (run70: filling only the last row left no room for grass beside springobjects)
        private static readonly List<(int Y, int Height, int X)> _shelves = new List<(int, int, int)>();
        private static int _shelvesBottom;
        // A sheet's place by content name: copies loaded by other content managers share it
        private static readonly Dictionary<string, Rectangle> _placed = new Dictionary<string, Rectangle>();
        private static readonly List<(Texture2D Texture, Rectangle Rect)> _pending = new List<(Texture2D, Rectangle)>();
        private static SpriteBatch _batch;

        // After a content manager loads a texture
        internal static void Consider(Texture2D texture)
        {
            string name = texture.Name?.Replace('/', '\\');
            if (name == null || !IsMember(name) || texture.Width > PageWidth || texture.Height > PageHeight)
                return;
            if (!_placed.TryGetValue(name, out var rect))
            {
                if (!Reserve(texture.Width, texture.Height, out rect))
                {
                    Console.Error.WriteLine($"sprite atlas: no room for {name} {texture.Width}x{texture.Height}");
                    return;
                }
                _placed[name] = rect;
                Console.Error.WriteLine($"sprite atlas: {name} {texture.Width}x{texture.Height} at {rect.X},{rect.Y}");
            }
            _pending.Add((texture, rect));
        }

        private static bool IsMember(string name)
        {
            foreach (var prefix in Members)
                if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        private static bool Reserve(int width, int height, out Rectangle rect)
        {
            for (int i = 0; i < _shelves.Count; i++)
            {
                var (y, shelfHeight, x) = _shelves[i];
                if (height <= shelfHeight && x + width <= PageWidth)
                {
                    rect = new Rectangle(x, y, width, height);
                    _shelves[i] = (y, shelfHeight, x + width + Gap);
                    return true;
                }
            }
            if (_shelvesBottom + height > PageHeight)
            {
                rect = default;
                return false;
            }
            rect = new Rectangle(0, _shelvesBottom, width, height);
            _shelves.Add((_shelvesBottom, height, width + Gap));
            _shelvesBottom += height + Gap;
            return true;
        }

        // Before the game draws a frame: copy the sheets loaded since the last one into the page
        internal static void Flush(GraphicsDevice device)
        {
            if (_pending.Count == 0 || device == null)
                return;
            if (_page == null)
            {
                _page = new RenderTarget2D(device, PageWidth, PageHeight, false, SurfaceFormat.Color, DepthFormat.None, 0,
                    RenderTargetUsage.PreserveContents, false, 1) { Name = "VitaSpriteAtlas" };
                _batch = new SpriteBatch(device);
            }
            var targets = device.GetRenderTargets();
            var viewport = device.Viewport;
            device.SetRenderTarget(_page);
            _batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp);
            foreach (var (texture, rect) in _pending)
                if (!texture.IsDisposed)
                    _batch.Draw(texture, rect, Color.White);
            _batch.End();
            device.SetRenderTargets(targets);
            device.Viewport = viewport;
            foreach (var (texture, rect) in _pending)
                if (!texture.IsDisposed)
                {
                    texture._vitaAtlas = _page;
                    texture._vitaAtlasRect = rect;
                }
            _pending.Clear();
        }
    }
}
