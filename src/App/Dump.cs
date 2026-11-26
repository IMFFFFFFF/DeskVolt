using System;
using System.IO;
using System.Text;

namespace DeskVolt
{
    public static class Dump
    {
        public static void Write()
        {
            var sb = new StringBuilder();
            sb.AppendLine("DeskVolt HID dump");
            sb.AppendLine("Time: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("OS: " + Environment.OSVersion.VersionString);
            sb.AppendLine();

            ScanResult result = Scanner.Scan();
            sb.AppendLine("HID interfaces: " + result.HidCount + "  Bluetooth: " + result.BluetoothCount + "  Seconds: " + result.Seconds.ToString("0.00"));
            sb.AppendLine();

            sb.AppendLine("=== READINGS ===");
            foreach (DeviceReading reading in result.Readings)
            {
                sb.AppendLine(reading.Name + " | " + reading.Vendor + " | " + reading.Transport + " | " + reading.Protocol
                    + " | " + (reading.Percent.HasValue ? reading.Percent.Value + "%" : "?")
                    + (reading.Charging ? " charging" : "") + (reading.Asleep ? " asleep" : ""));
            }
            sb.AppendLine();
            sb.AppendLine("=== INTERFACES ===");
            foreach (InventoryRow row in result.Inventory)
            {
                sb.AppendLine(row.Detail);
                sb.AppendLine("----------------------------------------");
            }

            string dir = Log.LogDirectory;
            if (string.IsNullOrEmpty(dir))
            {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                dir = string.IsNullOrEmpty(local)
                    ? Path.Combine(Path.GetTempPath(), Program.AppName, "logs")
                    : Path.Combine(local, Program.AppName, "logs");
            }
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "hid-dump.txt");
            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            Log.Info("Dump written to " + path);
        }
    }
}
