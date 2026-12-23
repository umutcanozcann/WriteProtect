using System;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace WriteProtect
{
    public sealed class PipeServer : IDisposable
    {
#if KERNEL_GATE
        public const string Name = "WriteProtectGuard.kernel4";
#else
        public const string Name = "WriteProtectGuard.v2";
#endif
        private readonly Engine engine;
        private readonly bool diagnostic;
        private volatile bool stopping;
        private NamedPipeServerStream pipe;
        private Thread thread;
        public PipeServer(Engine engine, bool diagnostic) { this.engine = engine; this.diagnostic = diagnostic; }
        public void Start() { thread = new Thread(Loop) { IsBackground = true, Name = "WriteProtect IPC" }; thread.Start(); }
        private void Loop()
        {
            while (!stopping)
            {
                try
                {
                    PipeSecurity security = new PipeSecurity();
                    security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
                    security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
                    security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
                    security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow));
                    if (diagnostic) security.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow));
                    using (NamedPipeServerStream current = new NamedPipeServerStream(Name + (diagnostic ? ".Diagnostic" : ""), PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096, 65536, security))
                    {
                        pipe = current;
                        if (stopping) break;
                        current.WaitForConnection();
                        if (stopping) break;
                        using (CancellationTokenSource timeout = new CancellationTokenSource(3000))
                        using (timeout.Token.Register(() => { try { current.Dispose(); } catch { } }))
                        {
                            string command = ReadFrame(current, 128);
                            timeout.CancelAfter(30000);
                            bool admin = false;
                            current.RunAsClient(() => { admin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); });
                            Status result = engine.Command(command, admin);
                            result.Diagnostic = diagnostic;
                            WriteFrame(current, Json.Encode(result));
                        }
                    }
                }
                catch (Exception) { if (!stopping) Thread.Sleep(150); }
                finally { pipe = null; }
            }
        }
        public static void WriteFrame(Stream stream, string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            byte[] size = BitConverter.GetBytes(bytes.Length);
            stream.Write(size, 0, size.Length); stream.Write(bytes, 0, bytes.Length); stream.Flush();
        }
        public static string ReadFrame(Stream stream, int maximum)
        {
            byte[] size = ReadExact(stream, 4);
            int length = BitConverter.ToInt32(size, 0);
            if (length < 1 || length > maximum) throw new IOException("Geçersiz ileti uzunluğu.");
            return Encoding.UTF8.GetString(ReadExact(stream, length));
        }
        private static byte[] ReadExact(Stream stream, int count)
        {
            byte[] bytes = new byte[count]; int total = 0;
            while (total < count) { int n = stream.Read(bytes, total, count - total); if (n == 0) throw new EndOfStreamException(); total += n; }
            return bytes;
        }
        public void Dispose()
        {
            stopping = true; NamedPipeServerStream current = pipe;
            if (current != null) current.Dispose();
            if (thread != null) thread.Join(2000);
        }
    }
    public static class PipeClient
    {
        public static Status Call(string command, bool diagnostic)
        {
            using (NamedPipeClientStream pipe = new NamedPipeClientStream(".", PipeServer.Name + (diagnostic ? ".Diagnostic" : ""), PipeDirection.InOut, PipeOptions.Asynchronous, TokenImpersonationLevel.Impersonation))
            using (CancellationTokenSource timeout = new CancellationTokenSource(35000))
            using (timeout.Token.Register(() => { try { pipe.Dispose(); } catch { } }))
            {
                pipe.Connect(1200);
                if (!diagnostic) VerifyServer(pipe);
                try
                {
                    PipeServer.WriteFrame(pipe, command);
                    return Json.Decode<Status>(PipeServer.ReadFrame(pipe, 1024 * 1024));
                }
                catch (EndOfStreamException) { throw new IOException("Servis zamanında yanıt vermedi; işlemin sonucu bilinmiyor. Durumu yenileyip kontrol edin."); }
            }
        }
        private static void VerifyServer(NamedPipeClientStream pipe)
        {
            uint serverPid;
            if (!GetNamedPipeServerProcessId(pipe.SafePipeHandle, out serverPid)) throw new IOException("Servis iletişim kimliği doğrulanamadı.");
            IntPtr manager = OpenSCManager(null, null, 1);
            if (manager == IntPtr.Zero) throw new IOException("Servis yöneticisine erişilemiyor.");
            try
            {
                IntPtr service = OpenService(manager, GuardService.Id, 4);
                if (service == IntPtr.Zero) throw new IOException("WriteProtect servisi kurulu değil.");
                try
                {
                    byte[] data = new byte[36]; uint needed;
                    if (!QueryServiceStatusEx(service, 0, data, (uint)data.Length, out needed) || BitConverter.ToUInt32(data, 4) != 4 || BitConverter.ToUInt32(data, 28) != serverPid)
                        throw new IOException("İletişim kanalı çalışan WriteProtect servisine ait değil.");
                }
                finally { CloseServiceHandle(service); }
            }
            finally { CloseServiceHandle(manager); }
        }
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetNamedPipeServerProcessId(Microsoft.Win32.SafeHandles.SafePipeHandle pipe, out uint pid);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr OpenSCManager(string machine, string database, uint access);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr OpenService(IntPtr manager, string name, uint access);
        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool QueryServiceStatusEx(IntPtr service, int level, byte[] buffer, uint size, out uint needed);
        [DllImport("advapi32.dll")]
        private static extern bool CloseServiceHandle(IntPtr handle);
    }
}
