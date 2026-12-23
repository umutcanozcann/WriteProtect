using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace WriteProtect
{
    // Windows çıkarma isteğini reddetti: sürücüde açık dosya/tanıtıcı var. Arayüz bu durumda zorla çıkarmayı önerir.
    public class DriveInUseException : IOException
    {
        public System.Collections.Generic.List<Blocker> Blockers;
        public DriveInUseException(string message) : base(message) { }
    }

    // Diskin bağlı olduğu USB aygıtını bulur ve Windows'tan çıkarılmasını ister (Configuration Manager).
    public static class UsbEject
    {
        private const uint Vetoed = 0x17;

        // Yalnız okur. Aynı USB aygıtında başka disk varsa reddeder: çıkarma o diski de götürürdü.
        public static string ResolveDevice(string diskPath) { return DeviceId(Resolve(diskPath)); }

        // true: çıkarıldı. false: Windows reddetti (veto açıklaması döner).
        public static bool Request(string diskPath, out string veto)
        {
            uint device = Resolve(diskPath);
            int type; byte[] name = new byte[1024];
            uint result = CM_Request_Device_Eject(device, out type, name, (uint)name.Length / 2 - 1, 0);
            veto = result == 0 && type == 0 ? null : "[" + type + "] " + Text(name);
            if (result == 0 && type == 0) return true;
            if (result == 0 || result == Vetoed) return false;
            throw new IOException("USB aygıtı çıkarılamadı. CONFIGRET=" + result);
        }

        public static bool IsPresent(string diskPath)
        {
            uint device;
            string id = InstanceId(diskPath);
            return id != null && CM_Locate_DevNode(out device, id, 0) == 0;
        }

        private static uint Resolve(string diskPath)
        {
            string id = InstanceId(diskPath); uint disk;
            if (id == null || CM_Locate_DevNode(out disk, id, 0) != 0) throw new IOException("Disk bağlantısı değişti.");
            uint node = disk; string nodeId = null;
            for (int level = 0; level < 3; level++)
            {
                uint parent;
                if (CM_Get_Parent(out parent, node, 0) != 0) break;
                node = parent; string current = DeviceId(node);
                if (current.StartsWith(@"USB\VID_", StringComparison.OrdinalIgnoreCase)) { nodeId = current; break; }
            }
            if (nodeId == null) throw new IOException("Diskin USB aygıtı belirlenemedi; çıkarma yapılmadı.");
            // Bileşik aygıt (…&MI_xx): çıkarılabilir olan, arabirim değil üstündeki aygıttır.
            if (nodeId.IndexOf("&MI_", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                uint parent;
                if (CM_Get_Parent(out parent, node, 0) != 0 || !DeviceId(parent).StartsWith(@"USB\VID_", StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Diskin USB aygıtı belirlenemedi; çıkarma yapılmadı.");
                node = parent;
            }
            int disks = CountDisks(node, 0);
            if (disks != 1) throw new IOException("Aynı USB aygıtına bağlı başka disk var; o da çıkacağı için işlem yapılmadı.");
            return node;
        }
        private static int CountDisks(uint node, int depth)
        {
            if (depth > 6) return 0;
            int count = 0; uint child;
            uint result = CM_Get_Child(out child, node, 0);
            while (result == 0)
            {
                if (string.Equals(ClassName(child), "DiskDrive", StringComparison.OrdinalIgnoreCase)) count++;
                count += CountDisks(child, depth + 1);
                uint next; result = CM_Get_Sibling(out next, child, 0); child = next;
            }
            return count;
        }
        private static string Text(byte[] data)
        {
            string text = Encoding.Unicode.GetString(data); int end = text.IndexOf('\0');
            return end < 0 ? text : text.Substring(0, end);
        }
        private static string InstanceId(string diskPath)
        {
            DevPropKey key = new DevPropKey { Id = new Guid("78c34fc8-104a-4aca-9ea4-524d52996e57"), Pid = 256 };
            uint type, size = 1024; byte[] data = new byte[size];
            if (string.IsNullOrEmpty(diskPath) || CM_Get_Device_Interface_Property(diskPath, ref key, out type, data, ref size, 0) != 0 || type != 0x12) return null;
            return Encoding.Unicode.GetString(data, 0, (int)size).TrimEnd('\0');
        }
        private static string DeviceId(uint node)
        {
            StringBuilder id = new StringBuilder(512);
            return CM_Get_Device_ID(node, id, (uint)id.Capacity, 0) == 0 ? id.ToString() : "";
        }
        private static string ClassName(uint node)
        {
            uint size = 256; byte[] data = new byte[size];
            return CM_Get_DevNode_Registry_Property(node, 8, IntPtr.Zero, data, ref size, 0) == 0 ? Encoding.Unicode.GetString(data, 0, (int)size).TrimEnd('\0') : "";
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DevPropKey { public Guid Id; public uint Pid; }
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_Interface_PropertyW")]
        private static extern uint CM_Get_Device_Interface_Property(string path, ref DevPropKey key, out uint type, byte[] buffer, ref uint size, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Locate_DevNodeW")]
        private static extern uint CM_Locate_DevNode(out uint node, string id, uint flags);
        [DllImport("cfgmgr32.dll")]
        private static extern uint CM_Get_Parent(out uint parent, uint node, uint flags);
        [DllImport("cfgmgr32.dll")]
        private static extern uint CM_Get_Child(out uint child, uint node, uint flags);
        [DllImport("cfgmgr32.dll")]
        private static extern uint CM_Get_Sibling(out uint sibling, uint node, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_IDW")]
        private static extern uint CM_Get_Device_ID(uint node, StringBuilder buffer, uint length, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_DevNode_Registry_PropertyW")]
        private static extern uint CM_Get_DevNode_Registry_Property(uint node, uint property, IntPtr type, byte[] buffer, ref uint length, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Request_Device_EjectW")]
        private static extern uint CM_Request_Device_Eject(uint node, out int vetoType, byte[] vetoName, uint nameLength, uint flags);
    }
}
