using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace DeskVolt
{
    /// <summary>
    /// Ensures a single UI instance per Windows session while letting
    /// diagnostic flags (--selftest, --dump) run independently.
    /// </summary>
    public static class SingleInstance
    {
        private const string MutexName = @"Local\DeskVolt.SingleInstance.1";
        private const string EventName = @"Local\DeskVolt.Activate.1";

        private static Mutex instanceMutex;
        private static bool ownsMutex;
        private static EventWaitHandle activateEvent;
        private static RegisteredWaitHandle waitHandle;

        public static bool Acquire()
        {
            try
            {
                instanceMutex = new Mutex(false, MutexName);
                try
                {
                    ownsMutex = instanceMutex.WaitOne(0);
                    return ownsMutex;
                }
                catch (AbandonedMutexException)
                {
                    ownsMutex = true;
                    return true;
                }
            }
            catch (UnauthorizedAccessException ex)
            {
                Log.Debug("Single-instance mutex access denied: " + ex.Message);
                return false;
            }
            catch (Exception ex)
            {
                Log.Debug("Single-instance mutex unavailable: " + ex.Message);
                return true;
            }
        }

        public static void Listen(Action activate)
        {
            if (activate == null) return;
            try
            {
                activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
                waitHandle = ThreadPool.RegisterWaitForSingleObject(
                    activateEvent,
                    (state, timedOut) =>
                    {
                        if (timedOut) return;
                        try
                        {
                            activate();
                        }
                        catch
                        {
                        }
                    },
                    null,
                    Timeout.Infinite,
                    false);
            }
            catch (Exception ex)
            {
                Log.Debug("Single-instance activation listener unavailable: " + ex.Message);
            }
        }

        public static void SignalExisting()
        {
            try
            {
                using (EventWaitHandle ev = EventWaitHandle.OpenExisting(EventName))
                {
                    ev.Set();
                }
            }
            catch
            {
            }

            IntPtr hwnd = FindWindow(null, Program.AppName);
            if (hwnd != IntPtr.Zero)
            {
                ShowWindow(hwnd, 9);
                SetForegroundWindow(hwnd);
            }
        }

        public static bool ReleaseForRestart()
        {
            if (instanceMutex == null || !ownsMutex) return false;
            try
            {
                instanceMutex.ReleaseMutex();
                ownsMutex = false;
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static void ReacquireAfterFailedRestart()
        {
            if (instanceMutex == null) return;
            try
            {
                ownsMutex = instanceMutex.WaitOne(0);
            }
            catch (AbandonedMutexException)
            {
                ownsMutex = true;
            }
            catch
            {
            }
        }

        public static void Dispose()
        {
            if (waitHandle != null)
            {
                try { waitHandle.Unregister(null); } catch { }
                waitHandle = null;
            }
            if (activateEvent != null)
            {
                try { activateEvent.Close(); } catch { }
                activateEvent = null;
            }
            if (instanceMutex != null)
            {
                if (ownsMutex)
                {
                    try { instanceMutex.ReleaseMutex(); } catch { }
                    ownsMutex = false;
                }
                try { instanceMutex.Close(); } catch { }
                instanceMutex = null;
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);
    }
}
