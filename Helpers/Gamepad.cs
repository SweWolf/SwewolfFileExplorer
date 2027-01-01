using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Threading;

namespace SwewolfFileExplorer.Helpers;

/// <summary>The buttons of a game controller that the program uses.</summary>
public enum GamepadButton { Up, Down, Left, Right, A, B, X, Y, LeftShoulder, RightShoulder, View }

/// <summary>
/// Game controllers that speak XInput (Xbox controllers and the many that work like one), read with the XInput that is
/// part of Windows. Each press is reported through a callback; <see cref="Tap"/> turns it into a real key press, so it
/// works in windows, menus and dialogs alike. Nothing is reported while another program is in front.
/// Self-contained: when copying to another app, change the namespace.
///
/// History:
///   2026-12-31  Made from SweWolf Start Menu's Gamepad.cs: the buttons go to a callback, "in front" is decided here,
///               View button added.
/// </summary>
public sealed class Gamepad
{
    private const ushort XUp = 0x0001, XDown = 0x0002, XLeft = 0x0004, XRight = 0x0008, XView = 0x0020,
        XLeftShoulder = 0x0100, XRightShoulder = 0x0200, XA = 0x1000, XB = 0x2000, XX = 0x4000, XY = 0x8000;

    private static readonly (ushort Bit, GamepadButton Button)[] Map =
    {
        (XUp, GamepadButton.Up), (XDown, GamepadButton.Down), (XLeft, GamepadButton.Left), (XRight, GamepadButton.Right),
        (XA, GamepadButton.A), (XB, GamepadButton.B), (XX, GamepadButton.X), (XY, GamepadButton.Y),
        (XLeftShoulder, GamepadButton.LeftShoulder), (XRightShoulder, GamepadButton.RightShoulder), (XView, GamepadButton.View),
    };

    /// <summary>Held down, these press themselves again and again, as a key does.</summary>
    private const ushort Repeating = XUp | XDown | XLeft | XRight | XLeftShoulder | XRightShoulder;

    private const short StickThreshold = 16000; // of 32767: a stick that rests a little off center does nothing

    private static readonly TimeSpan FirstRepeat = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan NextRepeat = TimeSpan.FromMilliseconds(110);

    private readonly Func<bool> _enabled;
    private readonly Action<GamepadButton> _pressed;
    private readonly DispatcherTimer _timer;
    private readonly ushort[] _held = new ushort[4];
    private readonly bool[] _connected = new bool[4];
    private DateTime _nextSearch, _repeatAt;
    private bool _wasListening;

    public Gamepad(Func<bool> enabled, Action<GamepadButton> pressed)
    {
        _enabled = enabled;
        _pressed = pressed;
        _timer = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(30) };
        _timer.Tick += (_, _) => Poll();
        _timer.Start();
    }

    public void Stop() => _timer.Stop();

    private void Poll()
    {
        if (!_enabled()) { _wasListening = false; return; }

        bool listening = IsInFront();
        var now = DateTime.UtcNow;
        bool search = now >= _nextSearch; // asking for a controller that is not there is slow: seldom
        if (search) _nextSearch = now.AddSeconds(2);
        bool wasListening = _wasListening;
        _wasListening = listening;

        for (int i = 0; i < 4; i++)
        {
            if (!_connected[i] && !search) continue;
            bool found;
            State state;
            try { found = XInputGetState(i, out state) == 0; }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
                _timer.Stop();
                return;
            }

            ushort buttons = found ? Buttons(state) : (ushort)0;
            // What is already held when a controller appears, or when the program comes to the front, is not a press.
            bool fresh = !_connected[i] || !wasListening;
            ushort pressed = fresh ? (ushort)0 : (ushort)(buttons & ~_held[i]);
            _connected[i] = found;
            _held[i] = buttons;
            if (!listening) continue;

            // The timer for repeating is set first: a press can open a dialog, which keeps this call from returning.
            if (pressed != 0)
            {
                _repeatAt = now + FirstRepeat;
                Report(pressed);
            }
            else if ((buttons & Repeating) != 0 && !fresh && now >= _repeatAt)
            {
                _repeatAt = now + NextRepeat;
                Report((ushort)(buttons & Repeating));
            }
        }
    }

    private void Report(ushort buttons)
    {
        foreach (var (bit, button) in Map)
            if ((buttons & bit) != 0) _pressed(button);
    }

    /// <summary>The window in front belongs to this program.</summary>
    private static bool IsInFront()
    {
        IntPtr window = GetForegroundWindow();
        if (window == IntPtr.Zero) return false;
        GetWindowThreadProcessId(window, out uint process);
        return process == (uint)Environment.ProcessId;
    }

    /// <summary>The buttons held, with the left stick counted as the direction pad.</summary>
    private static ushort Buttons(State state)
    {
        ushort buttons = state.Buttons;
        if (state.LeftX < -StickThreshold) buttons |= XLeft;
        if (state.LeftX > StickThreshold) buttons |= XRight;
        if (state.LeftY > StickThreshold) buttons |= XUp;
        if (state.LeftY < -StickThreshold) buttons |= XDown;
        return buttons;
    }

    /// <summary>Presses and releases a key.</summary>
    public static void Tap(Key key)
    {
        ushort code = (ushort)KeyInterop.VirtualKeyFromKey(key);
        uint flags = key is Key.Up or Key.Down or Key.Left or Key.Right or Key.PageUp or Key.PageDown or Key.Apps ? 1u : 0u; // extended key

        var inputs = new[]
        {
            new Input { Type = 1, Key = code, Flags = flags },
            new Input { Type = 1, Key = code, Flags = flags | 2 } // released
        };
        SendInput(2, inputs, Marshal.SizeOf<Input>());
    }

    // XINPUT_STATE, with the gamepad part's fields in line.
    [StructLayout(LayoutKind.Sequential)]
    private struct State
    {
        public uint Packet;
        public ushort Buttons;
        public byte LeftTrigger, RightTrigger;
        public short LeftX, LeftY, RightX, RightY;
    }

    // INPUT for a keyboard event. The size is that of the largest kind (the mouse's), which SendInput insists on.
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct Input
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public ushort Key;
        [FieldOffset(12)] public uint Flags;
    }

    [DllImport("xinput1_4.dll")]
    private static extern int XInputGetState(int user, out State state);

    [DllImport("user32.dll")]
    private static extern uint SendInput(uint count, Input[] inputs, int size);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
}
