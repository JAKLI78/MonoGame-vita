// MonoGame - Copyright (C) The MonoGame Team
// This file is subject to the terms and conditions defined in
// file 'LICENSE.txt', which is part of this source code package.

using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;

namespace Microsoft.Xna.Framework
{
    /// <summary>
    /// The Vita's fixed 960x544 screen. Also turns front-panel touches into TouchPanel
    /// events and mirrors the first touch to the mouse.
    /// </summary>
    internal class VitaGameWindow : GameWindow
    {
        private const int MaxTouches = 6;

        private readonly int[] _touchBuffer = new int[MaxTouches * 3];
        // Touches down last frame and where they were: a lifted finger is released there
        private readonly Dictionary<int, Vector2> _activeTouches = new Dictionary<int, Vector2>();
        private readonly HashSet<int> _seenTouches = new HashSet<int>();
        private readonly List<int> _releasedTouches = new List<int>();
        private bool _created;

        public VitaGameWindow(Game game)
        {
            TouchPanelState = new TouchPanelState(this);
            // TouchPanel.DisplayWidth would go through the primary window, which isn't set yet
            TouchPanelState.DisplayWidth = VitaNative.ScreenWidth;
            TouchPanelState.DisplayHeight = VitaNative.ScreenHeight;
        }

        public void CreateWindow()
        {
            if (_created)
                return;
            if (!VitaNative.GLInit(VitaNative.ScreenWidth, VitaNative.ScreenHeight))
                throw new NoSuitableGraphicsDeviceException("vitaGL initialization failed");
            _created = true;
        }

        public override bool AllowUserResizing
        {
            get { return false; }
            set { }
        }

        public override Rectangle ClientBounds
        {
            get { return new Rectangle(0, 0, VitaNative.ScreenWidth, VitaNative.ScreenHeight); }
        }

        public override DisplayOrientation CurrentOrientation
        {
            get { return DisplayOrientation.LandscapeLeft; }
        }

        public override IntPtr Handle
        {
            get { return IntPtr.Zero; }
        }

        public override string ScreenDeviceName
        {
            get { return "Vita"; }
        }

        public override Rectangle GetDisplayBounds(int index)
        {
            return ClientBounds;
        }

        public override bool CenterOnDisplay(int index)
        {
            return true;
        }

        public override int GetDisplayIndex()
        {
            return 0;
        }

        public override void BeginScreenDeviceChange(bool willBeFullScreen)
        {
        }

        public override void EndScreenDeviceChange(string screenDeviceName, int clientWidth, int clientHeight)
        {
        }

        protected internal override void SetSupportedOrientations(DisplayOrientation orientations)
        {
        }

        protected override void SetTitle(string title)
        {
        }

        internal unsafe void PollTouch()
        {
            int count;
            fixed (int* buffer = _touchBuffer)
                count = VitaNative.ReadTouch(buffer, MaxTouches);

            _seenTouches.Clear();
            for (int i = 0; i < count; i++)
            {
                int id = _touchBuffer[i * 3];
                var position = new Vector2(_touchBuffer[i * 3 + 1], _touchBuffer[i * 3 + 2]);
                _seenTouches.Add(id);
                bool pressed = !_activeTouches.ContainsKey(id);
                _activeTouches[id] = position;
                TouchPanelState.AddEvent(id, pressed ? TouchLocationState.Pressed : TouchLocationState.Moved, position);
                if (i == 0)
                {
                    MouseState.X = (int)position.X;
                    MouseState.Y = (int)position.Y;
                }
            }

            _releasedTouches.Clear();
            foreach (var touch in _activeTouches)
            {
                if (!_seenTouches.Contains(touch.Key))
                {
                    // Games act on where the finger lifted (a tap is a release on a button)
                    TouchPanelState.AddEvent(touch.Key, TouchLocationState.Released, touch.Value);
                    _releasedTouches.Add(touch.Key);
                }
            }
            foreach (int id in _releasedTouches)
                _activeTouches.Remove(id);

            MouseState.LeftButton = count > 0 ? ButtonState.Pressed : ButtonState.Released;
        }
    }
}
