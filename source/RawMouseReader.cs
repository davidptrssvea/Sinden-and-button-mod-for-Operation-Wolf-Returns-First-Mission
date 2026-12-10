using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

// Observes Unity's existing WM_INPUT route. It deliberately does not register a new
// mouse raw-input target, which would steal the engine's per-process registration.
internal sealed class RawMouseReader : IDisposable
{
    private readonly object gate = new object();
    private readonly Dictionary<IntPtr, IntPtr> previous = new Dictionary<IntPtr, IntPtr>();
    private readonly Dictionary<IntPtr, bool> matches = new Dictionary<IntPtr, bool>();
    private readonly Action<string> log;
    private readonly string filter;
    private readonly uint pid;
    private readonly WindowProc callback;
    private readonly IntPtr callbackPtr;
    private IntPtr buffer = Marshal.AllocHGlobal(96);
    private IntPtr selected;
    private bool disposed;
    private bool hasPosition;
    private int rawX, rawY, sampleTime;
    private ushort rawFlags;
    private long sampleCount;
    // Keep callbacks alive even if another window subclass chains through this one.
    private static readonly List<RawMouseReader> roots = new List<RawMouseReader>();

    internal RawMouseReader(uint processId, string deviceFilter, Action<string> logger)
    {
        pid = processId;
        filter = deviceFilter;
        log = logger;
        callback = WndProc;
        callbackPtr = Marshal.GetFunctionPointerForDelegate(callback);
        roots.Add(this);
    }

    internal void EnsureHook(IntPtr gameWindow)
    {
        lock (gate)
        {
            if (disposed) return;
            Hook(gameWindow);
            uint size = (uint)Marshal.SizeOf(typeof(RawInputDevice));
            uint count = 0;
            GetRegisteredRawInputDevices(null, ref count, size);
            if (count == 0 || count > 256) return;
            RawInputDevice[] registrations = new RawInputDevice[count];
            uint result = GetRegisteredRawInputDevices(registrations, ref count, size);
            if (result == uint.MaxValue) return;
            for (int i = 0; i < result; i++)
                if (registrations[i].UsagePage == 1 && registrations[i].Usage == 2)
                    Hook(registrations[i].Target);
        }
    }

    private void Hook(IntPtr window)
    {
        uint owner;
        if (window == IntPtr.Zero || previous.ContainsKey(window)) return;
        GetWindowThreadProcessId(window, out owner);
        if (owner != pid) return;
        IntPtr old = SetWindowLongPtr(window, -4, callbackPtr);
        if (old == IntPtr.Zero)
        {
            log("Raw input: could not observe a game window (Win32 " + Marshal.GetLastWin32Error() + ").");
            return;
        }
        previous.Add(window, old);
        log("Raw input: observing existing Unity window messages.");
    }

    private IntPtr WndProc(IntPtr window, uint message, IntPtr wparam, IntPtr lparam)
    {
        IntPtr old;
        lock (gate)
        {
            if (!previous.TryGetValue(window, out old)) return DefWindowProc(window, message, wparam, lparam);
            if (!disposed && message == 0x00FF)
            {
                // Never let a managed exception cross the native window callback boundary.
                try { Capture(lparam); }
                catch { }
            }
        }
        // Unity still receives every message, including raw buttons and all keyboard input.
        IntPtr result = CallWindowProc(old, window, message, wparam, lparam);
        if (message == 0x0082) { lock (gate) { previous.Remove(window); } }
        return result;
    }

    private void Capture(IntPtr rawHandle)
    {
        uint size = 96;
        int header = 8 + IntPtr.Size * 2;
        uint copied = GetRawInputData(rawHandle, 0x10000003, buffer, ref size, (uint)header);
        if (copied == uint.MaxValue || copied < header + 24 || Marshal.ReadInt32(buffer) != 0) return;
        IntPtr device = Marshal.ReadIntPtr(buffer, 8);
        if (device == IntPtr.Zero) return;
        bool match;
        if (!matches.TryGetValue(device, out match))
        {
            uint length = 0;
            GetRawInputDeviceInfo(device, 0x20000007, null, ref length);
            if (length == 0 || length > 4096) return;
            var name = new StringBuilder((int)length + 1);
            uint result = GetRawInputDeviceInfo(device, 0x20000007, name, ref length);
            match = result != uint.MaxValue && name.ToString().IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
            matches[device] = match;
        }
        if (!match) return;
        if (selected != IntPtr.Zero && selected != device)
        {
            uint oldLength = 0;
            if (GetRawInputDeviceInfo(selected, 0x20000007, null, ref oldLength) != uint.MaxValue) return;
            // A reconnected USB gun gets a new handle. Do not stay bound to the dead one.
            selected = IntPtr.Zero;
            hasPosition = false;
        }
        ushort flags = (ushort)Marshal.ReadInt16(buffer, header);
        int x = Marshal.ReadInt32(buffer, header + 12);
        int y = Marshal.ReadInt32(buffer, header + 16);
        if ((flags & 1) == 0 || x < 0 || x > 65535 || y < 0 || y > 65535) return;
        bool first = !hasPosition;
        selected = device;
        rawX = x;
        rawY = y;
        rawFlags = flags;
        sampleTime = Environment.TickCount;
        sampleCount++;
        hasPosition = true;
        if (first) log("RAW ACTIVE: Sinden absolute HID coordinates received (" + filter + "). Other mouse motion is ignored in gameplay.");
    }

    internal bool TryGetDesktopPosition(out int x, out int y, out uint ageMs, out long samples)
    {
        lock (gate)
        {
            x = y = 0;
            ageMs = 0;
            samples = sampleCount;
            if (!hasPosition || disposed) return false;
            ageMs = unchecked((uint)(Environment.TickCount - sampleTime));
            bool virtualDesktop = (rawFlags & 2) != 0;
            int left = virtualDesktop ? GetSystemMetrics(76) : 0;
            int top = virtualDesktop ? GetSystemMetrics(77) : 0;
            int width = GetSystemMetrics(virtualDesktop ? 78 : 0);
            int height = GetSystemMetrics(virtualDesktop ? 79 : 1);
            x = left + (int)Math.Round(rawX / 65535.0 * (width - 1));
            y = top + (int)Math.Round(rawY / 65535.0 * (height - 1));
            // Hold the most recent gun sample rather than jumping to a different mouse
            // during a tracking interruption. New samples resume immediately.
            return true;
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            foreach (var pair in previous)
            {
                uint owner;
                GetWindowThreadProcessId(pair.Key, out owner);
                if (owner == pid && GetWindowLongPtr(pair.Key, -4) == callbackPtr)
                    SetWindowLongPtr(pair.Key, -4, pair.Value);
            }
            Marshal.FreeHGlobal(buffer);
            buffer = IntPtr.Zero;
        }
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate IntPtr WindowProc(IntPtr window, uint message, IntPtr wparam, IntPtr lparam);
    [StructLayout(LayoutKind.Sequential)] private struct RawInputDevice { public ushort UsagePage, Usage; public uint Flags; public IntPtr Target; }
    [DllImport("user32.dll", SetLastError = true)] private static extern uint GetRegisteredRawInputDevices([Out] RawInputDevice[] devices, ref uint count, uint size);
    [DllImport("user32.dll", SetLastError = true)] private static extern uint GetRawInputData(IntPtr raw, uint command, IntPtr data, ref uint size, uint headerSize);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern uint GetRawInputDeviceInfo(IntPtr device, uint command, StringBuilder data, ref uint size);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)] private static extern IntPtr SetWindowLongPtr(IntPtr window, int index, IntPtr value);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr window, int index);
    [DllImport("user32.dll", EntryPoint = "CallWindowProcW")] private static extern IntPtr CallWindowProc(IntPtr procedure, IntPtr window, uint message, IntPtr wparam, IntPtr lparam);
    [DllImport("user32.dll", EntryPoint = "DefWindowProcW")] private static extern IntPtr DefWindowProc(IntPtr window, uint message, IntPtr wparam, IntPtr lparam);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
}
