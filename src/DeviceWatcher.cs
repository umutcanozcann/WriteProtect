using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace WriteProtect
{
    public sealed class DeviceWatcher : IDisposable
    {
        private IntPtr handle;
        private readonly Callback callback;
        private readonly Action<string> removed;
        private readonly Action changed;
        public DeviceWatcher(Action<string> removed, Action changed)
        {
            this.removed = removed; this.changed = changed; callback = OnNotification;
            // CM_NOTIFY_FILTER: 16-byte header + union (WCHAR InstanceId[200]).
            byte[] filter = new byte[416];
            Buffer.BlockCopy(BitConverter.GetBytes((uint)filter.Length), 0, filter, 0, 4);
            Buffer.BlockCopy(new Guid("53f56307-b6bf-11d0-94f2-00a0c91efb8b").ToByteArray(), 0, filter, 16, 16);
            uint result = CM_Register_Notification(filter, IntPtr.Zero, callback, out handle);
            if (result != 0) throw new InvalidOperationException("USB bağlantı olaylarına kayıt başarısız. CONFIGRET=" + result);
        }
        private uint OnNotification(IntPtr notification, IntPtr context, int action, IntPtr eventData, uint size)
        {
            // Do not block a PnP callback on disk enumeration, logging or service locks.
            try
            {
                if ((action == 0 || action == 1) && size >= 26 && Marshal.ReadInt32(eventData) == 0)
                {
                    string path = Marshal.PtrToStringUni(IntPtr.Add(eventData, 24), checked((int)(size - 24) / 2)).TrimEnd('\0');
                    if (action == 1) removed(path);
                    changed();
                }
            }
            catch { /* Native callback must not unwind into the operating system. Polling remains active. */ }
            return 0;
        }
        public void Dispose()
        {
            if (handle != IntPtr.Zero) { CM_Unregister_Notification(handle); handle = IntPtr.Zero; }
            GC.KeepAlive(callback);
        }
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate uint Callback(IntPtr notification, IntPtr context, int action, IntPtr eventData, uint size);
        [DllImport("cfgmgr32.dll", CallingConvention = CallingConvention.Winapi)]
        private static extern uint CM_Register_Notification(byte[] filter, IntPtr context, Callback callback, out IntPtr handle);
        [DllImport("cfgmgr32.dll", CallingConvention = CallingConvention.Winapi)]
        private static extern uint CM_Unregister_Notification(IntPtr handle);
    }
}
