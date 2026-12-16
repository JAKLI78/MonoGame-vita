// MonoGame - Copyright (C) The MonoGame Team
// This file is subject to the terms and conditions defined in
// file 'LICENSE.txt', which is part of this source code package.

using System;

namespace Microsoft.Xna.Framework.Graphics
{
	public partial class RenderTarget2D : Texture2D, IRenderTarget
	{
		public DepthFormat DepthStencilFormat { get; private set; }
		
		public int MultiSampleCount { get; private set; }
		
		public RenderTargetUsage RenderTargetUsage { get; private set; }
		
		public bool IsContentLost { get { return false; } }
		
		public event EventHandler<EventArgs> ContentLost;
		
        private bool SuppressEventHandlerWarningsUntilEventsAreProperlyImplemented()
        {
            return ContentLost != null;
        }

	    public RenderTarget2D(GraphicsDevice graphicsDevice, int width, int height, bool mipMap, SurfaceFormat preferredFormat, DepthFormat preferredDepthFormat, int preferredMultiSampleCount, RenderTargetUsage usage, bool shared, int arraySize)
#if VITA
	        // The base constructor allocates the texture's storage: reclaim vitaGL's deleted textures before it
	        : base(ReclaimBefore(graphicsDevice), width, height, mipMap, QuerySelectedFormat(graphicsDevice, preferredFormat), SurfaceType.RenderTarget, shared, arraySize)
#else
	        : base(graphicsDevice, width, height, mipMap, QuerySelectedFormat(graphicsDevice, preferredFormat), SurfaceType.RenderTarget, shared, arraySize)
#endif
	    {
            DepthStencilFormat = preferredDepthFormat;
            MultiSampleCount = graphicsDevice.GetClampedMultisampleCount(preferredMultiSampleCount);
            RenderTargetUsage = usage;

            PlatformConstruct(graphicsDevice, width, height, mipMap, preferredDepthFormat, preferredMultiSampleCount, usage, shared);
#if VITA
            int pool = TexPool(glTexture);
            Console.Error.WriteLine($"RenderTarget2D: {width}x{height} {preferredFormat} {usage} in {(pool == 0 ? "cdram" : pool == 1 ? "RAM (slow)" : "pool " + pool)}");
#endif
	    }

#if VITA
        // mgvita.c: free what vitaGL still holds for deleted textures before allocating, so the target gets CDRAM
        [System.Runtime.InteropServices.DllImport("mgvita", EntryPoint = "mgvita_gl_reclaim")]
        static extern void ReclaimGLMemory();

        static GraphicsDevice ReclaimBefore(GraphicsDevice graphicsDevice)
        {
            ReclaimGLMemory();
            return graphicsDevice;
        }

        [System.Runtime.InteropServices.DllImport("mgvita", EntryPoint = "mgvita_tex_pool")]
        static extern int TexPool(int texture);
#endif
        
#if VITA
        // For GamePatcher's RenderTargetReusePatch: Stardew recreates its screen-sized targets on every location
        // entry at the same size. vitaGL frees the old texture only after the GPU is done with it, so the new
        // one (8 MB at zoom 0.5) often found no room in VRAM and went to RAM, where rendering into it is slow
        // (run63: 13 fps in the farmhouse, present 11 ms). Returns current when it already fits.
        public static RenderTarget2D ReuseOrCreate(GraphicsDevice graphicsDevice, int width, int height, bool mipMap,
            SurfaceFormat preferredFormat, DepthFormat preferredDepthFormat, int preferredMultiSampleCount,
            RenderTargetUsage usage, RenderTarget2D current)
        {
            if (current != null && !current.IsDisposed && current.GraphicsDevice == graphicsDevice &&
                current.Width == width && current.Height == height && (current.LevelCount > 1) == mipMap &&
                current.Format == QuerySelectedFormat(graphicsDevice, preferredFormat) &&
                current.DepthStencilFormat == preferredDepthFormat &&
                current.MultiSampleCount == graphicsDevice.GetClampedMultisampleCount(preferredMultiSampleCount) &&
                current.RenderTargetUsage == usage)
                return current;
            return new RenderTarget2D(graphicsDevice, width, height, mipMap, preferredFormat, preferredDepthFormat,
                preferredMultiSampleCount, usage);
        }
#endif

        protected static SurfaceFormat QuerySelectedFormat(GraphicsDevice graphicsDevice, SurfaceFormat preferredFormat)
        {
			SurfaceFormat selectedFormat = preferredFormat;
			DepthFormat selectedDepthFormat;
			int selectedMultiSampleCount;

            if (graphicsDevice != null)
            {
                graphicsDevice.Adapter.QueryRenderTargetFormat(graphicsDevice.GraphicsProfile, preferredFormat, DepthFormat.None, 0,
                    out selectedFormat, out selectedDepthFormat, out selectedMultiSampleCount);
            }
            
            return selectedFormat;
        }

        public RenderTarget2D (GraphicsDevice graphicsDevice, int width, int height, bool mipMap, SurfaceFormat preferredFormat, DepthFormat preferredDepthFormat, int preferredMultiSampleCount, RenderTargetUsage usage, bool shared)
			: this(graphicsDevice, width, height, mipMap, preferredFormat, preferredDepthFormat, preferredMultiSampleCount, usage, shared, 1)
        {
			
        }

		public RenderTarget2D (GraphicsDevice graphicsDevice, int width, int height, bool mipMap, SurfaceFormat preferredFormat, DepthFormat preferredDepthFormat, int preferredMultiSampleCount, RenderTargetUsage usage)
			:this (graphicsDevice, width, height, mipMap, preferredFormat, preferredDepthFormat, preferredMultiSampleCount, usage, false)
        {}

		public RenderTarget2D(GraphicsDevice graphicsDevice, int width, int height, bool mipMap, SurfaceFormat preferredFormat, DepthFormat preferredDepthFormat)
			:this (graphicsDevice, width, height, mipMap, preferredFormat, preferredDepthFormat, 0, RenderTargetUsage.DiscardContents) 
		{}
		
		public RenderTarget2D(GraphicsDevice graphicsDevice, int width, int height)
			: this(graphicsDevice, width, height, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.DiscardContents) 
		{}

        /// <summary>
        /// Allows child class to specify the surface type, eg: a swap chain.
        /// </summary>        
        protected RenderTarget2D(GraphicsDevice graphicsDevice,
                        int width,
                        int height,
                        bool mipMap,
                        SurfaceFormat format,
                        DepthFormat depthFormat,
                        int preferredMultiSampleCount,
                        RenderTargetUsage usage,
                        SurfaceType surfaceType)
            : base(graphicsDevice, width, height, mipMap, format, surfaceType)
        {
            DepthStencilFormat = depthFormat;
            MultiSampleCount = preferredMultiSampleCount;
            RenderTargetUsage = usage;
		}

        protected internal override void GraphicsDeviceResetting()
        {
            PlatformGraphicsDeviceResetting();
            base.GraphicsDeviceResetting();
        }        
	}
}
