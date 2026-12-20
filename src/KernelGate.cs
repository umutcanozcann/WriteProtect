#if KERNEL_GATE
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace WriteProtect
{
    internal static class KernelGate
    {
        internal const uint Code = 0x7e404;
        [StructLayout(LayoutKind.Sequential, Pack=8)]
        internal struct Message
        {
            public uint Version, Action;
            public Guid Session;
            public ulong Revision;
            public uint Allowed, Pending;
            public bool Writable { get { return Allowed == 1; } }
        }
        [DllImport("kernel32.dll", SetLastError=true)]
        private static extern bool DeviceIoControl(SafeFileHandle handle, uint code,
            ref Message request, uint length, out Message reply, uint capacity, out uint returned, IntPtr overlapped);
        private static Message Exchange(SafeFileHandle handle, Message request)
        {
            Message reply;
            uint returned;
#if GATE_TEST
            if (!SimDeviceIoControl(handle, Code, ref request, 40, out reply, 40, out returned, IntPtr.Zero))
#else
            if (!DeviceIoControl(handle, Code, ref request, 40, out reply, 40, out returned, IntPtr.Zero))
#endif
                throw new Win32Exception(Marshal.GetLastWin32Error());
            if (returned != 40 || reply.Version != 1 || reply.Session == Guid.Empty ||
                reply.Action != request.Action || reply.Allowed > 1 ||
                (request.Action != 0 && (reply.Session != request.Session ||
                reply.Revision != request.Revision + 1 || reply.Writable != (request.Action == 2))))
                throw new IOException("Geçersiz filtre yanıtı.");
            return reply;
        }
#if GATE_TEST
        [DllImport("GateFixture.dll", SetLastError=true)]
        private static extern bool SimDeviceIoControl(SafeFileHandle handle, uint code,
            ref Message request, uint length, out Message reply, uint capacity, out uint returned, IntPtr overlapped);
#endif
        internal static Message Query(SafeFileHandle handle, string expected)
        {
            Message current = Exchange(handle, new Message { Version = 1 });
            if (expected != null && current.Session.ToString("N") != expected)
                throw new IOException("Disk bağlantısı değişti.");
            return current;
        }
        internal static void Set(SafeFileHandle handle, string expected, bool protect)
        {
            if (string.IsNullOrEmpty(expected)) throw new IOException("Filtre bağlantısı yok.");
            Message current = Query(handle, expected);
            current.Action = protect ? 1U : 2U;
            current.Pending = current.Allowed = 0;
            Message reply = Exchange(handle, current);
            for (int i=0; protect && reply.Pending != 0 && i<100; i++)
            {
                Thread.Sleep(20);
                reply = Query(handle, expected);
                if (reply.Writable || reply.Revision != current.Revision + 1)
                    throw new IOException("Filtre kararı değişti.");
            }
            if (protect && reply.Pending != 0) throw new IOException("Önceki disk işlemleri henüz bitmedi.");
        }
    }
}
#endif
