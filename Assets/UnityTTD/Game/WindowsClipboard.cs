using System;
using System.Runtime.InteropServices;

namespace UnityTTD.Game
{
    /// <summary>Puts a picture on the clipboard. Unity's own clipboard only takes text, so this asks Windows.</summary>
    internal static class WindowsClipboard
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private const uint Dib = 8, Movable = 2;

        [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")] private static extern bool OpenClipboard(IntPtr owner);
        [DllImport("user32.dll")] private static extern bool EmptyClipboard();
        [DllImport("user32.dll")] private static extern IntPtr SetClipboardData(uint format, IntPtr memory);
        [DllImport("user32.dll")] private static extern bool CloseClipboard();
        [DllImport("kernel32.dll")] private static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);
        [DllImport("kernel32.dll")] private static extern IntPtr GlobalLock(IntPtr memory);
        [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(IntPtr memory);
        [DllImport("kernel32.dll")] private static extern IntPtr GlobalFree(IntPtr memory);

        /// <summary>Takes what <see cref="UnityTTD.Core.Markup.Bitmap"/> makes. False if Windows will not have it.</summary>
        public static bool SetBitmap(byte[] bitmap)
        {
            var memory = GlobalAlloc(Movable, (UIntPtr)(uint)bitmap.Length);
            if (memory == IntPtr.Zero) return false;
            var at = GlobalLock(memory);
            if (at != IntPtr.Zero)
            {
                Marshal.Copy(bitmap, 0, at, bitmap.Length);
                GlobalUnlock(memory);
                if (OpenClipboard(GetActiveWindow()))
                {
                    // Once taken, the memory is the clipboard's.
                    bool taken = EmptyClipboard() && SetClipboardData(Dib, memory) != IntPtr.Zero;
                    CloseClipboard();
                    if (taken) return true;
                }
            }
            GlobalFree(memory);
            return false;
        }
#else
        public static bool SetBitmap(byte[] bitmap) => false;
#endif
    }
}
