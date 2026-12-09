using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace DeskVolt
{
    internal sealed class ChargeSession
    {
        public string DeviceId;
        public DateTime StartedUtc;
        public DateTime CompletedUtc;
    }

    internal sealed class ChargeHistoryStore
    {
        private readonly string path;
        private readonly object gate = new object();
        private readonly Dictionary<string, DateTime> active =
            new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private readonly List<ChargeSession> completed = new List<ChargeSession>();
        private bool dirty;

        public ChargeHistoryStore(string path)
        {
            this.path = path;
            Load();
        }

        public DateTime? Started(string id)
        {
            if (id == null) return null;
            lock (gate)
            {
                DateTime start;
                return active.TryGetValue(id, out start) ? (DateTime?)start : null;
            }
        }

        public List<ChargeSession> Records(string id)
        {
            lock (gate)
            {
                return completed.Where(s => string.Equals(s.DeviceId, id, StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(s => s.CompletedUtc).ToList();
            }
        }

        public void Observe(IEnumerable<DeviceReading> readings, DateTime nowUtc)
        {
            if (readings == null) return;
            lock (gate)
            {
                foreach (DeviceReading reading in readings)
                {
                    if (reading == null || string.IsNullOrEmpty(reading.Id) || reading.IsDemo ||
                        reading.Asleep || reading.BatteryUnavailable || reading.FromCache || reading.Disconnected) continue;

                    DateTime startVal;
                    bool hasStart = active.TryGetValue(reading.Id, out startVal);
                    if (reading.Full || reading.Percent == 100)
                    {
                        if (hasStart && nowUtc >= startVal)
                        {
                            completed.Add(new ChargeSession
                            {
                                DeviceId = reading.Id,
                                StartedUtc = startVal,
                                CompletedUtc = nowUtc
                            });
                            active.Remove(reading.Id);
                            dirty = true;
                        }
                    }
                    else if (reading.Charging)
                    {
                        if (!hasStart)
                        {
                            active[reading.Id] = nowUtc;
                            dirty = true;
                        }
                    }
                    else if (reading.Percent.HasValue && hasStart)
                    {
                        active.Remove(reading.Id);
                        dirty = true;
                    }
                }
                if (dirty) SaveLocked();
            }
        }

        public void Flush()
        {
            lock (gate)
            {
                if (dirty) SaveLocked();
            }
        }

        private void SaveLocked()
        {
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                var lines = new List<string> { "# DeskVolt charge-history v1 (UTC ticks)" };
                foreach (var pair in active)
                    lines.Add("S\t" + Escape(pair.Key) + "\t" + pair.Value.Ticks.ToString(CultureInfo.InvariantCulture));
                foreach (ChargeSession session in completed)
                    lines.Add("C\t" + Escape(session.DeviceId) + "\t" +
                        session.StartedUtc.Ticks.ToString(CultureInfo.InvariantCulture) + "\t" +
                        session.CompletedUtc.Ticks.ToString(CultureInfo.InvariantCulture));
                AtomicFile.WriteAllLines(path, lines, Encoding.UTF8);
                dirty = false;
            }
            catch (Exception ex) { Log.Debug("Charge history save failed: " + ex.Message); }
        }

        private void Load()
        {
            try
            {
                if (!File.Exists(path)) return;
                foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string[] parts = line.Split('\t');
                    long startTicks;
                    if (parts.Length < 3 || string.IsNullOrEmpty(parts[1]) ||
                        !long.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out startTicks) ||
                        startTicks <= 0 || startTicks > DateTime.MaxValue.Ticks) continue;
                    DateTime start = new DateTime(startTicks, DateTimeKind.Utc);
                    if (parts[0] == "S") active[parts[1]] = start;
                    else if (parts[0] == "C" && parts.Length >= 4)
                    {
                        long endTicks;
                        if (!long.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out endTicks) ||
                            endTicks < startTicks || endTicks > DateTime.MaxValue.Ticks) continue;
                        completed.Add(new ChargeSession
                        {
                            DeviceId = parts[1],
                            StartedUtc = start,
                            CompletedUtc = new DateTime(endTicks, DateTimeKind.Utc)
                        });
                    }
                }
            }
            catch (Exception ex) { Log.Debug("Charge history load failed: " + ex.Message); }
        }

        private static string Escape(string value)
        {
            return value.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
        }
    }

    internal static class ChargeHistory
    {
        internal static readonly ChargeHistoryStore Store = new ChargeHistoryStore(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Program.AppName, "charge-history.tsv"));

        internal static string Duration(TimeSpan elapsed)
        {
            int minutes = (int)Math.Max(0, elapsed.TotalMinutes);
            if (minutes < 1) return "不足 1 分钟";
            if (minutes < 60) return minutes + " 分钟";
            return (minutes / 60) + " 小时 " + (minutes % 60) + " 分钟";
        }

        internal static string Summary(DeviceReading reading)
        {
            if (reading.IsDemo) return "";
            DateTime? start = Store.Started(reading.Id);
            if (start.HasValue && reading.Charging && !reading.Asleep && !reading.FromCache && !reading.Disconnected)
                return "本次充电已记录约 " + Duration(DateTime.UtcNow - start.Value);
            ChargeSession last = Store.Records(reading.Id).FirstOrDefault();
            if (last == null) return "";
            return "上次充满 " + last.CompletedUtc.ToLocalTime().ToString("MM-dd HH:mm") +
                "\n充电用时约 " + Duration(last.CompletedUtc - last.StartedUtc);
        }

        internal static string Details(DeviceReading reading)
        {
            var text = new StringBuilder();
            text.AppendLine(reading.Name);
            text.AppendLine();
            DateTime? start = reading.IsDemo ? null : Store.Started(reading.Id);
            if (start.HasValue)
            {
                text.AppendLine("本次首次检测到充电：" + start.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"));
                text.AppendLine("尚未检测到充满电。");
                text.AppendLine();
            }
            List<ChargeSession> records = reading.IsDemo ? new List<ChargeSession>() : Store.Records(reading.Id);
            if (records.Count == 0) text.AppendLine("尚无充满记录。软件需先检测到充电，再检测到充满电。");
            foreach (ChargeSession session in records)
            {
                text.AppendLine("充满时间：" + session.CompletedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"));
                text.AppendLine("开始时间：" + session.StartedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"));
                text.AppendLine("充电用时约 " + Duration(session.CompletedUtc - session.StartedUtc));
                text.AppendLine();
            }
            text.AppendLine("时间以软件首次检测到充电和充满（设备报告已满或电量达到 100%）为准。");
            text.AppendLine("中途启动软件、退出、断联或全屏暂停扫描会影响计时；记录的间隔不保证是持续充电时长。");
            return text.ToString().TrimEnd();
        }
    }
}
