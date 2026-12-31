using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SystrayLauncher.Services
{
    internal sealed class CapsLockStateChangedEventArgs : EventArgs
    {
        public bool CapsOn { get; private set; }

        public CapsLockStateChangedEventArgs(bool capsOn)
        {
            CapsOn = capsOn;
        }
    }

    internal class CapsLockWatchSrv : IDisposable
    {
        private const int WH_KEYBOARD_LL = 13;

        //private const int WM_KEYDOWN = 0x0100;
        //private const int WM_SYSKEYDOWN = 0x0104;

        private const int WM_KEYUP = 0x0101;
        private const int WM_SYSKEYUP = 0x0105;

        private const int VK_CAPITAL = 0x14;

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(
            int idHook,
            LowLevelKeyboardProc lpfn,
            IntPtr hMod,
            uint dwThreadId
        );

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr CallNextHookEx(
            IntPtr hhk,
            int nCode,
            IntPtr wParam,
            IntPtr lParam
        );

        [DllImport("user32.dll")]
        private static extern short GetKeyState(int nVirtKey);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        private LowLevelKeyboardProc hookProc;
        private IntPtr hookId = IntPtr.Zero;
        private Control dispatcher;
        private bool isWatching;
        private bool isDisposed;

        public event EventHandler<CapsLockStateChangedEventArgs> StateChanged;
        public event EventHandler DisplaySettingsChanged;

        public bool IsWatching
        {
            get { return isWatching; }
        }

        public bool CurrentCapsState
        {
            get => GetCapsLockState();
        }

        public CapsLockWatchSrv()
        {
            dispatcher = new Control();
            dispatcher.CreateControl();
        }

        public void Start()
        {
            if (isDisposed)
            {
                throw new ObjectDisposedException("CapsLockWatchSrv");
            }

            if (isWatching)
            {
                return;
            }

            EnsureDispatcher();

            hookProc = HookCallback;
            hookId = SetWindowsHookEx(WH_KEYBOARD_LL, hookProc, GetModuleHandle(null), 0);

            if (hookId == IntPtr.Zero)
            {
                hookProc = null;
                return;
            }

            isWatching = true;

            SystemEvents.SessionSwitch += SystemEvents_SessionSwitch;
            SystemEvents.PowerModeChanged += SystemEvents_PowerModeChanged;
            SystemEvents.DisplaySettingsChanged += SystemEvents_DisplaySettingsChanged;

            // 启动时读取一次当前状态，并强制通知上层。
            SyncState();
        }

        public void Stop()
        {
            if (!isWatching)
            {
                return;
            }

            isWatching = false;

            if (hookId != IntPtr.Zero)
            {
                UnhookWindowsHookEx(hookId);
                hookId = IntPtr.Zero;
            }

            hookProc = null;

            SystemEvents.SessionSwitch -= SystemEvents_SessionSwitch;
            SystemEvents.PowerModeChanged -= SystemEvents_PowerModeChanged;
            SystemEvents.DisplaySettingsChanged -= SystemEvents_DisplaySettingsChanged;
        }

        public void Dispose()
        {
            if (isDisposed)
            {
                return;
            }

            isDisposed = true;
            Stop();

            if (dispatcher != null)
            {
                dispatcher.Dispose();
                dispatcher = null;
            }
        }

        private void EnsureDispatcher()
        {
            if (dispatcher == null)
            {
                dispatcher = new Control();
            }

            if (!dispatcher.IsHandleCreated && !dispatcher.IsDisposed)
            {
                dispatcher.CreateControl();
            }
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (nCode >= 0 && (wParam == (IntPtr)WM_KEYUP || wParam == (IntPtr)WM_SYSKEYUP))
                {
                    int vkCode = Marshal.ReadInt32(lParam);
                    if (vkCode == VK_CAPITAL)
                    {
                        // 不在钩子回调里查询状态，抛到 UI 线程后再读取。
                        PostSync();
                    }
                }
            }
            catch
            {
                // 钩子回调中不要抛出异常。
            }

            return CallNextHookEx(hookId, nCode, wParam, lParam);
        }

        private void PostSync()
        {
            if (isDisposed)
            {
                return;
            }

            EnsureDispatcher();

            if (dispatcher == null || dispatcher.IsDisposed)
            {
                return;
            }

            try
            {
                dispatcher.BeginInvoke((Action)(() => SyncState()));
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }

        private void PostDisplaySettingsChanged()
        {
            if (isDisposed)
            {
                return;
            }

            EnsureDispatcher();

            if (dispatcher == null || dispatcher.IsDisposed)
            {
                return;
            }

            try
            {
                dispatcher.BeginInvoke(
                    (Action)(
                        () =>
                        {
                            var handler = DisplaySettingsChanged;
                            if (handler != null)
                            {
                                handler(this, EventArgs.Empty);
                            }
                        }
                    )
                );
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }

        private void SyncState()
        {
            if (!isWatching)
            {
                return;
            }

            bool caps = GetCapsLockState();
            var handler = StateChanged;
            if (handler != null)
            {
                handler(this, new CapsLockStateChangedEventArgs(caps));
            }
        }

        private static bool GetCapsLockState()
        {
            return (GetKeyState(VK_CAPITAL) & 0x0001) != 0;
        }

        private void SystemEvents_SessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            PostSync();
        }

        private void SystemEvents_PowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            PostSync();
        }

        private void SystemEvents_DisplaySettingsChanged(object sender, EventArgs e)
        {
            PostDisplaySettingsChanged();
        }
    }
}
