using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace WriteProtect
{
    // USB/IP üzerinden USB yığın depolama (Bulk-Only) aygıtı sunar. Windows'un komutu hiçbir zaman gerçek diske iletilmez.
    public static class Scsi
    {
        // Medyayı ya da aygıt durumunu değiştirebilecek bilinen komutlar. Listede olmayan komutlar da ayrıca reddedilir.
        public static readonly HashSet<byte> Writes = new HashSet<byte> { 0x04, 0x07, 0x0A, 0x15, 0x2A, 0x2E, 0x3B, 0x3F, 0x41, 0x42, 0x48, 0x55, 0x83, 0x85, 0x89, 0x8A, 0x8E, 0x93, 0xA1, 0xAA, 0xAE };
        // Gerçek diske gönderilmesine izin verilen komutlar: yalnız okuma ve tanıtma.
        public static readonly HashSet<byte> ReadOnly = new HashSet<byte> { 0x00, 0x03, 0x12, 0x1A, 0x23, 0x25, 0x28, 0x5A, 0x88, 0x9E };
        // Bekleyen yazma olmadığı için etkisiz; gerçek diske gitmeden başarı dönülür.
        public static readonly HashSet<byte> Local = new HashSet<byte> { 0x1B, 0x1E, 0x2F, 0x35, 0x91 };
        public static bool MayForward(byte[] cdb) { return ReadOnly.Contains(cdb[0]) && !Writes.Contains(cdb[0]) && (cdb[0] != 0x9E || (cdb[1] & 31) == 0x10); }
        public static uint Be32(byte[] b, int i) { return (uint)(b[i] << 24 | b[i + 1] << 16 | b[i + 2] << 8 | b[i + 3]); }
        public static byte[] Sense(byte key, byte asc) { byte[] s = new byte[18]; s[0] = 0x70; s[2] = key; s[7] = 10; s[12] = asc; return s; }
        public static byte[] Take(byte[] data, int length) { if (data.Length <= length) return data; byte[] r = new byte[length]; Buffer.BlockCopy(data, 0, r, 0, length); return r; }
    }

    public interface IMscBackend : IDisposable
    {
        // status: 0 başarı, 1 hata. length: Windows'un istediği okuma uzunluğu.
        byte[] Execute(byte[] cdb, byte[] payload, int length, out int status);
    }

    // Kendini sınama diski: içerik bellekte durur, gerçek diske dokunmaz. Yazılabilir kipte gelen yazmalar sayılır.
    public sealed class MemoryDisk : IMscBackend
    {
        private readonly byte[] image; private readonly bool writable; private readonly string serial;
        private byte[] sense = Scsi.Sense(0, 0);
        private int commands, writes, refused;
        public int Commands { get { return Volatile.Read(ref commands); } }
        public int Writes { get { return Volatile.Read(ref writes); } }
        public int Refused { get { return Volatile.Read(ref refused); } }
        public MemoryDisk(byte[] image, bool writable, string serial) { this.image = image; this.writable = writable; this.serial = serial; }
        public void Dispose() { }
        private byte[] Fail(byte key, byte asc, out int status) { sense = Scsi.Sense(key, asc); status = 1; return new byte[0]; }
        public byte[] Execute(byte[] cdb, byte[] payload, int length, out int status)
        {
            Interlocked.Increment(ref commands); status = 0; byte op = cdb[0]; uint blocks = (uint)(image.Length / 512);
            if (op == 0x28 || op == 0x2A)
            {
                long at = (long)Scsi.Be32(cdb, 2) * 512; int size = (cdb[7] << 8 | cdb[8]) * 512;
                if (at + size > image.Length) return Fail(5, 0x21, out status);
                if (op == 0x28) { byte[] data = new byte[size]; Buffer.BlockCopy(image, (int)at, data, 0, size); return data; }
                Interlocked.Increment(ref writes);
                if (!writable || payload.Length != size) { Interlocked.Increment(ref refused); return Fail(7, 0x27, out status); }
                Buffer.BlockCopy(payload, 0, image, (int)at, size); return new byte[0];
            }
            if (Scsi.Writes.Contains(op)) { Interlocked.Increment(ref writes); Interlocked.Increment(ref refused); return Fail(7, 0x27, out status); }
            if (Scsi.Local.Contains(op) || op == 0) return new byte[0];
            if (op == 0x03) { byte[] s = sense; sense = Scsi.Sense(0, 0); return s; }
            if (op == 0x25) { uint last = blocks - 1; return new byte[] { (byte)(last >> 24), (byte)(last >> 16), (byte)(last >> 8), (byte)last, 0, 0, 2, 0 }; }
            if (op == 0x23) return new byte[] { 0, 0, 0, 8, (byte)(blocks >> 24), (byte)(blocks >> 16), (byte)(blocks >> 8), (byte)blocks, 2, 0, 2, 0 };
            if (op == 0x1A && ((cdb[2] & 63) == 63 || (cdb[2] & 63) == 0)) return new byte[] { 3, 0, (byte)(writable ? 0 : 0x80), 0 };
            if (op == 0x12)
            {
                if ((cdb[1] & 1) == 0)
                {
                    byte[] data = new byte[36]; data[2] = 6; data[3] = 2; data[4] = 31;
                    Encoding.ASCII.GetBytes("WPTEST  SELF TEST DISK  0001").CopyTo(data, 8); return data;
                }
                byte[] id = Encoding.ASCII.GetBytes(serial);
                byte[] body = cdb[2] == 0 ? new byte[] { 0, 0x80 } : cdb[2] == 0x80 ? id : null;
                if (body != null) return new byte[] { 0, cdb[2], 0, (byte)body.Length }.Concat(body).ToArray();
            }
            return Fail(5, 0x20, out status);
        }
    }

    // usbipd'nin devraldığı gerçek USB disk. Diske giden tek paket türü, burada kurulan ve MayForward denetiminden geçen CBW'dir.
    public sealed class RemoteDisk : IMscBackend
    {
        private readonly TcpClient tcp; private readonly NetworkStream net;
        private readonly uint device; private uint sequence, tag;
        private byte endpointIn, endpointOut, interfaceNumber, alternate;
        private byte[] localSense;
        public ushort VendorId { get; private set; }
        public ushort ProductId { get; private set; }
        public string Product { get; private set; }
        public long Sent { get; private set; }
        public long Refused { get; private set; }
        // İlk bağlantı anından başlayan sayaç: Windows'tan gelen her komut ve reddedilen her yazma.
        private readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
        private readonly SortedDictionary<byte, int> received = new SortedDictionary<byte, int>();
        private double firstRefusal = -1;
        public string Summary()
        {
            lock (received) return "gelen=" + received.Values.Sum() + " diske_giden=" + Sent + " reddedilen_yazma=" + Refused + (firstRefusal >= 0 ? " ilk_ret=" + firstRefusal.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "ms" : "")
                + " [" + string.Join(" ", received.Select(p => p.Key.ToString("X2") + "x" + p.Value)) + "]";
        }
        public RemoteDisk(string busId, int port)
        {
            tcp = new TcpClient(); tcp.NoDelay = true;
            try
            {
                tcp.Connect(IPAddress.Loopback, port); net = tcp.GetStream(); net.ReadTimeout = 30000; net.WriteTimeout = 15000;
                byte[] request = new byte[40]; request[0] = 1; request[1] = 0x11; request[2] = 0x80; request[3] = 3;
                Encoding.ASCII.GetBytes(busId).CopyTo(request, 8); net.Write(request, 0, request.Length);
                byte[] head = UsbIp.Read(net, 8);
                if (head[3] != 3 || Scsi.Be32(head, 4) != 0) throw new IOException("USB aygıtı devralınamadı.");
                byte[] record = UsbIp.Read(net, 312);
                device = Scsi.Be32(record, 288) << 16 | Scsi.Be32(record, 292);
                byte[] descriptor = ControlIn(0x80, 6, 0x100, 0, 18);
                VendorId = BitConverter.ToUInt16(descriptor, 8); ProductId = BitConverter.ToUInt16(descriptor, 10);
                byte[] config = ControlIn(0x80, 6, 0x200, 0, 9);
                config = ControlIn(0x80, 6, 0x200, 0, BitConverter.ToUInt16(config, 2)); Parse(config);
                ControlOut(0x00, 9, config[5], 0);
                if (alternate != 0) ControlOut(0x01, 11, alternate, interfaceNumber);
                int lun = 0; try { lun = ControlIn(0xA1, 0xFE, 0, interfaceNumber, 1)[0]; } catch (UsbStallException) { }
                if (lun != 0) throw new IOException("Çok yuvalı kart okuyucu salt okunur kalkanda desteklenmiyor.");
                net.ReadTimeout = 60000; Product = Inquire();
            }
            catch { tcp.Close(); throw; }
        }
        public void Dispose() { tcp.Close(); }
        private string Inquire()
        {
            int status; byte[] d = Execute(new byte[] { 0x12, 0, 0, 0, 36, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, new byte[0], 36, out status);
            if (d.Length < 32) return "USB disk";
            string text = Encoding.ASCII.GetString(d, 8, 8).Trim('\0', ' ') + " " + Encoding.ASCII.GetString(d, 16, 16).Trim('\0', ' ');
            text = new string(text.Where(c => c >= ' ' && c < 127).ToArray()).Trim(); return text.Length == 0 ? "USB disk" : text;
        }
        private void Parse(byte[] c)
        {
            bool found = false;
            for (int at = 0; at + 2 <= c.Length && c[at] != 0; at += c[at])
            {
                if (at + c[at] > c.Length) break;
                if (c[at + 1] == 4 && c[at] >= 9)
                {
                    if (endpointIn != 0 && endpointOut != 0) return;
                    found = c[at + 5] == 8 && c[at + 6] == 6 && c[at + 7] == 0x50; // UASP yolu bilerek kullanılmaz
                    if (found) { interfaceNumber = c[at + 2]; alternate = c[at + 3]; endpointIn = endpointOut = 0; }
                }
                else if (c[at + 1] == 5 && c[at] >= 7 && found && (c[at + 3] & 3) == 2) { if ((c[at + 2] & 0x80) != 0) endpointIn = (byte)(c[at + 2] & 15); else endpointOut = c[at + 2]; }
            }
            if (endpointIn == 0 || endpointOut == 0) throw new IOException("Disk Bulk-Only modunu desteklemiyor.");
        }
        private byte[] Urb(int endpoint, bool input, byte[] data, int length, byte[] setup)
        {
            uint seq = ++sequence; int size = input ? length : data.Length;
            byte[] packet = new byte[48 + data.Length];
            UsbIp.Put(packet, 0, 1); UsbIp.Put(packet, 4, seq); UsbIp.Put(packet, 8, device); UsbIp.Put(packet, 12, input ? 1u : 0u); UsbIp.Put(packet, 16, (uint)endpoint); UsbIp.Put(packet, 24, (uint)size);
            if (setup != null) setup.CopyTo(packet, 40);
            data.CopyTo(packet, 48); net.Write(packet, 0, packet.Length);
            byte[] head = UsbIp.Read(net, 48); int status = (int)Scsi.Be32(head, 20), actual = (int)Scsi.Be32(head, 24);
            if (Scsi.Be32(head, 0) != 3 || Scsi.Be32(head, 4) != seq || actual < 0 || actual > size) throw new IOException("Beklenmeyen USB yanıtı.");
            byte[] result = input && actual > 0 ? UsbIp.Read(net, actual) : new byte[0];
            if (status == -32) throw new UsbStallException();
            if (status != 0) throw new IOException("USB aktarım hatası: " + status);
            return result;
        }
        private static byte[] Setup(byte type, byte request, int value, int index, int length) { return new byte[] { type, request, (byte)value, (byte)(value >> 8), (byte)index, (byte)(index >> 8), (byte)length, (byte)(length >> 8) }; }
        private byte[] ControlIn(byte type, byte request, int value, int index, int length) { return Urb(0, true, new byte[0], length, Setup(type, request, value, index, length)); }
        private void ControlOut(byte type, byte request, int value, int index) { Urb(0, false, new byte[0], 0, Setup(type, request, value, index, 0)); }
        private void SendCommand(byte[] cdb, int size, int length)
        {
            if (!Scsi.MayForward(cdb)) throw new InvalidOperationException("İzin listesinde olmayan komut diske gönderilemez.");
            byte[] cbw = new byte[31]; Encoding.ASCII.GetBytes("USBC").CopyTo(cbw, 0); tag++;
            BitConverter.GetBytes(tag).CopyTo(cbw, 4); BitConverter.GetBytes(length).CopyTo(cbw, 8);
            cbw[12] = 0x80; cbw[14] = (byte)size; Buffer.BlockCopy(cdb, 0, cbw, 15, size); // 0x80: veri yalnız diskten okunur
            Urb(endpointOut, false, cbw, 0, null); Sent++;
        }
        private byte[] Input(int length)
        {
            try { return Urb(endpointIn, true, new byte[0], length, null); }
            catch (UsbStallException) { ControlOut(2, 1, 0, 0x80 | endpointIn); return null; }
        }
        public byte[] Execute(byte[] cdb, byte[] payload, int length, out int status)
        {
            byte op = cdb[0]; status = 0;
            if (Product != null) lock (received) { if (!clock.IsRunning) clock.Start(); int n; received.TryGetValue(op, out n); received[op] = n + 1; }
            if (Scsi.Writes.Contains(op) || payload.Length > 0) { Refused++; if (firstRefusal < 0) firstRefusal = clock.Elapsed.TotalMilliseconds; localSense = Scsi.Sense(7, 0x27); status = 1; return new byte[0]; }
            if (op == 0x03 && localSense != null) { byte[] s = Scsi.Take(localSense, length); localSense = null; return s; }
            localSense = null;
            if (Scsi.Local.Contains(op)) return new byte[0];
            if (!Scsi.MayForward(cdb)) { localSense = Scsi.Sense(5, 0x20); status = 1; return new byte[0]; }
            int size = op == 0x88 || op == 0x9E ? 16 : op == 0x23 || op == 0x25 || op == 0x28 || op == 0x5A ? 10 : 6;
            SendCommand(cdb, size, length);
            byte[] data = length > 0 ? Input(length) ?? new byte[0] : new byte[0];
            byte[] csw = Input(13) ?? Input(13);
            if (csw == null || csw.Length != 13 || Encoding.ASCII.GetString(csw, 0, 4) != "USBS" || BitConverter.ToUInt32(csw, 4) != tag || csw[12] > 1) throw new IOException("Geçersiz disk durum paketi.");
            status = csw[12];
            if (op == 0x1A && data.Length > 2) data[2] |= 0x80; // yazma koruması biti her zaman bildirilir
            if (op == 0x5A && data.Length > 3) data[3] |= 0x80;
            return data;
        }
    }
    public class UsbStallException : IOException { }

    public static class UsbIp
    {
        public static void Put(byte[] b, int at, uint v) { b[at] = (byte)(v >> 24); b[at + 1] = (byte)(v >> 16); b[at + 2] = (byte)(v >> 8); b[at + 3] = (byte)v; }
        public static byte[] Read(Stream s, int count)
        {
            byte[] b = new byte[count]; int got = 0;
            while (got < count) { int n = s.Read(b, got, count - got); if (n <= 0) throw new EndOfStreamException(); got += n; }
            return b;
        }
    }

    // Yalnız 127.0.0.1'de, rastgele kapıda, tek bağlantı için bir USB disk sunar.
    public sealed class MscServer : IDisposable
    {
        private const int MaxTransfer = 1024 * 1024;
        private static readonly byte[] Config = { 9, 2, 32, 0, 1, 1, 0, 0x80, 50, 9, 4, 0, 0, 2, 8, 6, 0x50, 0, 7, 5, 0x81, 2, 0, 2, 0, 7, 5, 2, 2, 0, 2, 0 };
        private readonly TcpListener listener; private readonly IMscBackend backend;
        private readonly byte[] descriptor; private readonly byte[][] strings; private readonly byte[] record;
        private volatile bool stopping; private TcpClient active; private bool imported;
        public int Port { get; private set; }
        public string InstanceId { get; private set; }
        public volatile bool Ended;
        public string Error;
        public MscServer(IMscBackend backend, ushort vendor, ushort product, string name, string serial)
        {
            this.backend = backend; InstanceId = string.Format(@"USB\VID_{0:X4}&PID_{1:X4}\{2}", vendor, product, serial);
            descriptor = new byte[] { 18, 1, 0, 2, 0, 0, 0, 64, (byte)vendor, (byte)(vendor >> 8), (byte)product, (byte)(product >> 8), 0, 1, 1, 2, 3, 1 };
            strings = new[] { new byte[] { 4, 3, 9, 4 }, Str("HopeTech"), Str(name), Str(serial) };
            record = new byte[312]; Encoding.ASCII.GetBytes("/writeprotect").CopyTo(record, 0); Encoding.ASCII.GetBytes("1-1").CopyTo(record, 256);
            UsbIp.Put(record, 288, 1); UsbIp.Put(record, 292, 1); UsbIp.Put(record, 296, 3);
            record[300] = (byte)(vendor >> 8); record[301] = (byte)vendor; record[302] = (byte)(product >> 8); record[303] = (byte)product; record[304] = 1; record[309] = 1; record[310] = 1; record[311] = 1;
            listener = new TcpListener(IPAddress.Loopback, 0); listener.ExclusiveAddressUse = true; listener.Start(); Port = ((IPEndPoint)listener.LocalEndpoint).Port;
            new Thread(Accept) { IsBackground = true, Name = "WriteProtect USB gate" }.Start();
        }
        private static byte[] Str(string text) { byte[] t = Encoding.Unicode.GetBytes(text.Length > 100 ? text.Substring(0, 100) : text); return new[] { (byte)(t.Length + 2), (byte)3 }.Concat(t).ToArray(); }
        public void Dispose() { stopping = true; try { listener.Stop(); } catch { } TcpClient c = active; if (c != null) c.Close(); backend.Dispose(); }
        private void Accept()
        {
            while (!stopping && !Ended)
            {
                TcpClient client = null;
                try
                {
                    client = listener.AcceptTcpClient(); client.NoDelay = true; NetworkStream net = client.GetStream(); net.ReadTimeout = 10000;
                    byte[] head = UsbIp.Read(net, 8); int code = head[2] << 8 | head[3];
                    if (code == 0x8005)
                    {
                        byte[] list = new byte[] { 1, 0x11, 0, 5, 0, 0, 0, 0, 0, 0, 0, 1 }.Concat(record).Concat(new byte[] { 8, 6, 0x50, 0 }).ToArray(); net.Write(list, 0, list.Length); client.Close(); continue;
                    }
                    if (code != 0x8003) { client.Close(); continue; }
                    string bus = Encoding.ASCII.GetString(UsbIp.Read(net, 32)).TrimEnd('\0');
                    bool ok = bus == "1-1" && !imported;
                    byte[] reply = new byte[] { 1, 0x11, 0, 3, 0, 0, 0, (byte)(ok ? 0 : 1) }; net.Write(reply, 0, 8);
                    if (!ok) { client.Close(); continue; }
                    imported = true; net.Write(record, 0, record.Length); net.ReadTimeout = Timeout.Infinite; active = client;
                    listener.Stop(); // ikinci bir istemci bağlanamaz
                    Serve(net);
                }
                catch (Exception ex) { if (imported) { if (!stopping && !(ex is EndOfStreamException)) Error = ex.Message; Ended = true; } else if (stopping) return; }
                finally { if (client != null) client.Close(); }
            }
        }
        private static void Reply(Stream net, uint seq, int status, byte[] data, int actual)
        {
            byte[] p = new byte[48 + data.Length]; UsbIp.Put(p, 0, 3); UsbIp.Put(p, 4, seq); UsbIp.Put(p, 20, (uint)status); UsbIp.Put(p, 24, (uint)actual);
            Buffer.BlockCopy(data, 0, p, 48, data.Length); net.Write(p, 0, p.Length);
        }
        private byte[] Control(byte[] h, ref byte config, LinkedList<byte[]> ready)
        {
            byte type = h[40], request = h[41], number = h[42], kind = h[43];
            if (type == 0x80 && request == 6) return kind == 1 ? descriptor : kind == 2 && number == 0 ? Config : kind == 3 && number < strings.Length ? strings[number] : null;
            if (type == 0xA1 && request == 0xFE) return new byte[1];
            if (type == 0x80 && request == 8) return new[] { config };
            if (type >= 0x80 && type <= 0x82 && request == 0) return new byte[2];
            if (type == 0x81 && request == 10) return new byte[1];
            if (type == 0 && request == 9) { config = number; return new byte[0]; }
            if ((type == 0 && request == 5) || (type == 1 && request == 11) || (type == 2 && request == 1)) return new byte[0];
            if (type == 0x21 && request == 0xFF) { ready.Clear(); return new byte[0]; }
            return null;
        }
        private void Serve(NetworkStream net)
        {
            LinkedList<byte[]> ready = new LinkedList<byte[]>(); List<KeyValuePair<uint, int>> pending = new List<KeyValuePair<uint, int>>();
            byte config = 0; byte[] writeCdb = null; uint writeTag = 0; int writeSize = 0; MemoryStream writeData = null;
            while (!stopping)
            {
                byte[] h = UsbIp.Read(net, 48); uint command = Scsi.Be32(h, 0), seq = Scsi.Be32(h, 4); bool input = Scsi.Be32(h, 12) != 0; uint endpoint = Scsi.Be32(h, 16);
                if (command == 2)
                {
                    int at = pending.FindIndex(p => p.Key == Scsi.Be32(h, 20)); if (at >= 0) pending.RemoveAt(at);
                    byte[] r = new byte[48]; UsbIp.Put(r, 0, 4); UsbIp.Put(r, 4, seq); UsbIp.Put(r, 20, at >= 0 ? unchecked((uint)-104) : 0); net.Write(r, 0, 48); continue;
                }
                int length = (int)Scsi.Be32(h, 24);
                if (command != 1 || length < 0 || length > MaxTransfer) throw new IOException("Geçersiz USB isteği.");
                byte[] payload = !input && length > 0 ? UsbIp.Read(net, length) : new byte[0];
                if (endpoint == 0)
                {
                    if (h[40] == 0x21 && h[41] == 0xFF) writeCdb = null;
                    byte[] data = Control(h, ref config, ready);
                    if (data == null) Reply(net, seq, -32, new byte[0], 0);
                    else { data = input ? Scsi.Take(data, Math.Min(length, h[46] | h[47] << 8)) : new byte[0]; Reply(net, seq, 0, data, data.Length); }
                }
                else if (endpoint == 1 && input) pending.Add(new KeyValuePair<uint, int>(seq, length));
                else if (endpoint == 2 && !input && writeCdb != null)
                {
                    writeData.Write(payload, 0, payload.Length);
                    if (writeData.Length >= writeSize) { int status; backend.Execute(writeCdb, writeData.ToArray(), 0, out status); Finish(ready, writeTag, status == 0 ? 0 : writeSize, status); writeCdb = null; }
                    Reply(net, seq, 0, new byte[0], length);
                }
                else if (endpoint == 2 && !input && length == 31 && Encoding.ASCII.GetString(payload, 0, 4) == "USBC")
                {
                    uint tag = BitConverter.ToUInt32(payload, 4); int size = BitConverter.ToInt32(payload, 8); byte[] cdb = new byte[16]; Buffer.BlockCopy(payload, 15, cdb, 0, 16);
                    if (size < 0 || size > 64 * MaxTransfer) throw new IOException("Geçersiz disk komutu.");
                    if (size > 0 && (payload[12] & 0x80) == 0) { writeCdb = cdb; writeTag = tag; writeSize = size; writeData = new MemoryStream(); }
                    else
                    {
                        int status; byte[] data = Scsi.Take(backend.Execute(cdb, new byte[0], size, out status), size);
                        if (size > 0) ready.AddLast(data); Finish(ready, tag, size - data.Length, status);
                    }
                    Reply(net, seq, 0, new byte[0], length);
                }
                else Reply(net, seq, -32, new byte[0], 0);
                while (pending.Count > 0 && ready.Count > 0)
                {
                    KeyValuePair<uint, int> want = pending[0]; pending.RemoveAt(0); byte[] data = ready.First.Value; ready.RemoveFirst();
                    if (data.Length > want.Value) { byte[] rest = new byte[data.Length - want.Value]; Buffer.BlockCopy(data, want.Value, rest, 0, rest.Length); ready.AddFirst(rest); data = Scsi.Take(data, want.Value); }
                    Reply(net, want.Key, 0, data, data.Length);
                }
            }
        }
        private static void Finish(LinkedList<byte[]> ready, uint tag, int residue, int status)
        {
            byte[] csw = new byte[13]; Encoding.ASCII.GetBytes("USBS").CopyTo(csw, 0); BitConverter.GetBytes(tag).CopyTo(csw, 4); BitConverter.GetBytes(residue).CopyTo(csw, 8); csw[12] = (byte)status; ready.AddLast(csw);
        }
    }
}
