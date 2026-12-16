// MonoGame - Copyright (C) The MonoGame Team
// This file is subject to the terms and conditions defined in
// file 'LICENSE.txt', which is part of this source code package.

using System;
using System.Threading;
using Microsoft.Xna.Framework.Graphics;

namespace Microsoft.Xna.Framework
{
    internal class VitaGamePlatform : GamePlatform
    {
        private readonly VitaGameWindow _view;
        private int _isExiting;

        public VitaGamePlatform(Game game)
            : base(game)
        {
            Window = _view = new VitaGameWindow(game);
        }

        public override GameRunBehavior DefaultRunBehavior
        {
            get { return GameRunBehavior.Synchronous; }
        }

        public override void RunLoop()
        {
            VitaNative.LogCallCost();
            VitaNative.LogSpriteCost(Game.GraphicsDevice);
            while (Interlocked.CompareExchange(ref _isExiting, 0, 0) == 0)
            {
                long start = VitaFrameStats.Start();
                _view.PollTouch();
                Input.KeyboardInput.PlatformUpdate();
                VitaFrameStats.End(VitaFrameStats.Part.Input, start);
                start = VitaFrameStats.Start();
                Game.Tick();
                VitaFrameStats.End(VitaFrameStats.Part.Tick, start);
                start = VitaFrameStats.Start();
                Threading.Run();
                VitaFrameStats.End(VitaFrameStats.Part.Queue, start);
                VitaFrameStats.FrameDone();
            }
        }

        public override void StartRunLoop()
        {
            throw new NotSupportedException("The Vita platform does not support asynchronous run loops");
        }

        public override void Exit()
        {
            Interlocked.Increment(ref _isExiting);
        }

        public override bool BeforeUpdate(GameTime gameTime)
        {
            return true;
        }

        public override bool BeforeDraw(GameTime gameTime)
        {
            VitaSpriteAtlas.Flush(Game.GraphicsDevice);
            return true;
        }

        public override void EnterFullScreen()
        {
        }

        public override void ExitFullScreen()
        {
        }

        public override void BeginScreenDeviceChange(bool willBeFullScreen)
        {
        }

        public override void EndScreenDeviceChange(string screenDeviceName, int clientWidth, int clientHeight)
        {
        }

        internal override void OnPresentationChanged(PresentationParameters pp)
        {
        }

        public override void Present()
        {
            if (VitaFrameStats.GpuFinish)
            {
                long start = VitaFrameStats.TimeEnter(VitaFrameStats.GpuFinishSlot);
                MonoGame.OpenGL.GL.Finish();
                VitaFrameStats.TimeExit(VitaFrameStats.GpuFinishSlot, start, "gpuFinish");
            }
            Game.GraphicsDevice?.Present();
        }
    }
}
