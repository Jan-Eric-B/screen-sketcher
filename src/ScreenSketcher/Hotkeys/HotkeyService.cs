using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace ScreenSketcher.Hotkeys
{
    /// <summary>
    /// The global hotkey (Ctrl+F8). Owns a message-only window that receives the hotkey, so it works
    /// independently of the overlay window. Must be created, used and disposed on the UI thread.
    /// </summary>
    internal sealed partial class HotkeyService : IDisposable
    {
        /// <summary>
        /// The hotkey as shown to the user; keep in sync with the two constants below
        /// </summary>
        public const string DisplayText = "Ctrl+F8";

        public const int ERROR_HOTKEY_ALREADY_REGISTERED = 1409;

        private const uint MOD_CONTROL = 0x0002;

        // Holding the keys down does not send repeated WM_HOTKEY messages
        private const uint MOD_NOREPEAT = 0x4000;
        private const uint VK_F8 = 0x77;

        private const int WM_HOTKEY = 0x0312;

        // Identifies our hotkey among those registered on our window
        private const int HotkeyId = 1;

        // Parent handle that makes a window message-only: never shown, only receives messages
        private static readonly IntPtr HWND_MESSAGE = new(-3);

        private readonly Action _onPressed;
        private readonly HwndSource _source;
        private bool _registered;

        public HotkeyService(Action onPressed)
        {
            _onPressed = onPressed;

            HwndSourceParameters parameters = new("ScreenSketcher.Hotkey") { ParentWindow = HWND_MESSAGE };
            _source = new HwndSource(parameters);
            _source.AddHook(WndProc);
        }

        /// <summary>
        /// Registers the hotkey system-wide
        /// </summary>
        /// <exception cref="Win32Exception">
        /// Registration failed; <see cref="Win32Exception.NativeErrorCode"/> is <see cref="ERROR_HOTKEY_ALREADY_REGISTERED"/>
        /// when another application already uses the key combination
        /// </exception>
        public void Register()
        {
            if (!RegisterHotKey(_source.Handle, HotkeyId, MOD_CONTROL | MOD_NOREPEAT, VK_F8))
            {
                int error = Marshal.GetLastPInvokeError();
                throw new Win32Exception(error, $"RegisterHotKey failed (error {error}).");
            }
            _registered = true;
        }

        public void Dispose()
        {
            if (_registered)
            {
                UnregisterHotKey(_source.Handle, HotkeyId);
                _registered = false;
            }

            _source.RemoveHook(WndProc);
            _source.Dispose();
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY && wParam == HotkeyId)
            {
                handled = true;
                _onPressed();
            }
            return IntPtr.Zero;
        }

        [LibraryImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [LibraryImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool UnregisterHotKey(IntPtr hWnd, int id);
    }
}
