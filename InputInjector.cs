namespace RemoteView;

internal sealed class InputInjector
{
    private readonly object _gate = new();
    private Rectangle _bounds;

    public InputInjector(Rectangle bounds)
    {
        _bounds = bounds;
    }

    public void SetBounds(Rectangle bounds)
    {
        lock (_gate)
        {
            _bounds = bounds;
        }
    }

    public void Move(int x, int y)
    {
        SendMouse(x, y, 0, Native.MOUSEEVENTF_MOVE | Native.MOUSEEVENTF_ABSOLUTE | Native.MOUSEEVENTF_VIRTUALDESK);
    }

    public void Button(byte button, bool down, int x, int y)
    {
        uint flag = button switch
        {
            1 => down ? Native.MOUSEEVENTF_RIGHTDOWN : Native.MOUSEEVENTF_RIGHTUP,
            2 => down ? Native.MOUSEEVENTF_MIDDLEDOWN : Native.MOUSEEVENTF_MIDDLEUP,
            _ => down ? Native.MOUSEEVENTF_LEFTDOWN : Native.MOUSEEVENTF_LEFTUP
        };

        SendMouse(x, y, 0, Native.MOUSEEVENTF_MOVE | Native.MOUSEEVENTF_ABSOLUTE | Native.MOUSEEVENTF_VIRTUALDESK | flag);
    }

    public void Wheel(int delta, int x, int y)
    {
        SendMouse(x, y, unchecked((uint)delta), Native.MOUSEEVENTF_MOVE | Native.MOUSEEVENTF_ABSOLUTE | Native.MOUSEEVENTF_VIRTUALDESK | Native.MOUSEEVENTF_WHEEL);
    }

    public void Key(int virtualKey, bool down, bool extended)
    {
        uint flags = 0;
        if (!down)
        {
            flags |= Native.KEYEVENTF_KEYUP;
        }

        if (extended)
        {
            flags |= Native.KEYEVENTF_EXTENDEDKEY;
        }

        var input = new Native.INPUT
        {
            type = Native.INPUT_KEYBOARD,
            U = new Native.InputUnion
            {
                ki = new Native.KEYBDINPUT
                {
                    wVk = (ushort)virtualKey,
                    wScan = (ushort)Native.MapVirtualKey((uint)virtualKey, 0),
                    dwFlags = flags
                }
            }
        };

        Native.SendInput(1, new[] { input }, MarshalSize());
    }

    private void SendMouse(int x, int y, uint data, uint flags)
    {
        Rectangle bounds;
        lock (_gate)
        {
            bounds = _bounds;
        }

        var screenX = bounds.X + Math.Clamp(x, 0, Math.Max(0, bounds.Width - 1));
        var screenY = bounds.Y + Math.Clamp(y, 0, Math.Max(0, bounds.Height - 1));
        var virtualLeft = Native.GetSystemMetrics(Native.SM_XVIRTUALSCREEN);
        var virtualTop = Native.GetSystemMetrics(Native.SM_YVIRTUALSCREEN);
        var virtualWidth = Math.Max(1, Native.GetSystemMetrics(Native.SM_CXVIRTUALSCREEN));
        var virtualHeight = Math.Max(1, Native.GetSystemMetrics(Native.SM_CYVIRTUALSCREEN));

        var absX = (int)Math.Round((screenX - virtualLeft) * 65535.0 / Math.Max(1, virtualWidth - 1));
        var absY = (int)Math.Round((screenY - virtualTop) * 65535.0 / Math.Max(1, virtualHeight - 1));

        var input = new Native.INPUT
        {
            type = Native.INPUT_MOUSE,
            U = new Native.InputUnion
            {
                mi = new Native.MOUSEINPUT
                {
                    dx = absX,
                    dy = absY,
                    mouseData = data,
                    dwFlags = flags
                }
            }
        };

        Native.SendInput(1, new[] { input }, MarshalSize());
    }

    private static int MarshalSize() => System.Runtime.InteropServices.Marshal.SizeOf<Native.INPUT>();
}
