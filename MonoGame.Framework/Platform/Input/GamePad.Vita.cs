// MonoGame - Copyright (C) The MonoGame Team
// This file is subject to the terms and conditions defined in
// file 'LICENSE.txt', which is part of this source code package.

namespace Microsoft.Xna.Framework.Input
{
    static partial class GamePad
    {
        // SceCtrlButtons
        private const uint VitaSelect = 0x1;
        private const uint VitaStart = 0x8;
        private const uint VitaUp = 0x10;
        private const uint VitaRight = 0x20;
        private const uint VitaDown = 0x40;
        private const uint VitaLeft = 0x80;
        private const uint VitaL = 0x100;
        private const uint VitaR = 0x200;
        private const uint VitaTriangle = 0x1000;
        private const uint VitaCircle = 0x2000;
        private const uint VitaCross = 0x4000;
        private const uint VitaSquare = 0x8000;

        private static int PlatformGetMaxNumberOfGamePads()
        {
            return 1;
        }

        private static GamePadCapabilities PlatformGetCapabilities(int index)
        {
            if (index != 0)
                return new GamePadCapabilities();

            return new GamePadCapabilities
            {
                IsConnected = true,
                DisplayName = "PS Vita",
                Identifier = "Vita",
                GamePadType = GamePadType.GamePad,
                HasAButton = true,
                HasBButton = true,
                HasXButton = true,
                HasYButton = true,
                HasBackButton = true,
                HasStartButton = true,
                HasDPadUpButton = true,
                HasDPadDownButton = true,
                HasDPadLeftButton = true,
                HasDPadRightButton = true,
                HasLeftShoulderButton = true,
                HasRightShoulderButton = true,
                HasLeftXThumbStick = true,
                HasLeftYThumbStick = true,
                HasRightXThumbStick = true,
                HasRightYThumbStick = true,
            };
        }

        // 0..255 with 128 at rest -> -1..1
        private static float VitaAxis(byte value)
        {
            return MathHelper.Clamp((value - 128) / 127.5f, -1f, 1f);
        }

        private static ButtonState VitaButton(uint buttons, uint mask)
        {
            return (buttons & mask) != 0 ? ButtonState.Pressed : ButtonState.Released;
        }

        private static GamePadState PlatformGetState(int index, GamePadDeadZone leftDeadZoneMode, GamePadDeadZone rightDeadZoneMode)
        {
            if (index != 0 || !VitaNative.ReadPad(out var pad))
                return GamePadState.Default;

            // The Vita's stick Y grows downward; XNA's grows upward
            var thumbSticks = new GamePadThumbSticks(
                new Vector2(VitaAxis(pad.LX), -VitaAxis(pad.LY)),
                new Vector2(VitaAxis(pad.RX), -VitaAxis(pad.RY)),
                leftDeadZoneMode, rightDeadZoneMode);

            var buttons = (Buttons)0;
            uint raw = pad.Buttons;
            if ((raw & VitaCross) != 0) buttons |= Buttons.A;
            if ((raw & VitaCircle) != 0) buttons |= Buttons.B;
            if ((raw & VitaSquare) != 0) buttons |= Buttons.X;
            if ((raw & VitaTriangle) != 0) buttons |= Buttons.Y;
            if ((raw & VitaStart) != 0) buttons |= Buttons.Start;
            if ((raw & VitaSelect) != 0) buttons |= Buttons.Back;
            if ((raw & VitaL) != 0) buttons |= Buttons.LeftShoulder;
            if ((raw & VitaR) != 0) buttons |= Buttons.RightShoulder;

            var dPad = new GamePadDPad(
                VitaButton(raw, VitaUp), VitaButton(raw, VitaDown),
                VitaButton(raw, VitaLeft), VitaButton(raw, VitaRight));

            return new GamePadState(thumbSticks, new GamePadTriggers(0, 0), new GamePadButtons(buttons), dPad);
        }

        private static bool PlatformSetVibration(int index, float leftMotor, float rightMotor, float leftTrigger, float rightTrigger)
        {
            return false;
        }
    }
}
