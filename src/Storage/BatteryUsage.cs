using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace DeskVolt
{
    internal sealed class UsageEstimate
    {
        public TimeSpan Remaining;
        public double RatePctPerHour;
        public bool Calibrating;
        public bool IsBaseline;
        public int SampleCount;
    }

    internal sealed class BatteryUsageStore
    {
        private sealed class ActiveSegment
        {
            public int AnchorPercent;
            public DateTime AnchorUtc;
            public int LastPercent;
            public DateTime LastUtc;
            public double ActiveSeconds;
            public bool StartedOnEdge;
            public int EdgeCount;
            public int FirstEdgePercent;
            public double FirstEdgeActiveSeconds;
            public int ObservedStep;
            public bool Paused;
            public DateTime PausedAtUtc;
        }

        private sealed class DeviceModel
        {
            public double RatePctPerHour;
            public double TotalDropPct;
            public double TotalActiveHours;
            public int SampleCount;
            public DateTime UpdatedUtc;
        }

        private static readonly TimeSpan MaxGap = TimeSpan.FromMinutes(20);
        private static readonly TimeSpan MaxPauseGap = TimeSpan.FromMinutes(45);
        private static readonly TimeSpan MaxPauseDropGap = TimeSpan.FromMinutes(10);
        private static readonly TimeSpan SegmentSaveInterval = TimeSpan.FromMinutes(3);
        private const int MinSegmentDrop = 3;
        private const double MinSegmentHours = 0.25;
        private const int FastSegmentDrop = 5;
        private const double FastSegmentHours = 5.0 / 60.0;
        private const double FirstEdgeMinHours = 0.5;
        private const int FirstEdgeLargeDrop = 10;
        private const int MinPreviewDrop = 2;
        private const double MinPreviewHours = 6.0 / 60.0;
        private const double PreviewPriorWeightPct = 4.0;
        private const double MinValidRatePctPerHour = 0.05;
        private const double MaxValidRatePctPerHour = 80.0;

        private readonly string path;
        private readonly object gate = new object();
        private readonly Dictionary<string, ActiveSegment> active =
            new Dictionary<string, ActiveSegment>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, DeviceModel> models =
            new Dictionary<string, DeviceModel>(StringComparer.OrdinalIgnoreCase);
        private DateTime lastSegmentSaveUtc = DateTime.MinValue;
        private bool pendingSave;

        public BatteryUsageStore(string path)
        {
            this.path = path;
            Load();
        }

        public void Observe(IEnumerable<DeviceReading> readings, DateTime nowUtc)
        {
            if (readings == null) return;
            bool dirty = false;
            bool percentDropped = false;
            bool segmentChanged = false;
            lock (gate)
            {
                foreach (DeviceReading reading in readings)
                {
                    if (reading == null || string.IsNullOrEmpty(reading.Id) || reading.IsDemo)
                        continue;

                    // Hard reset on charging or disconnection so charge sessions never pollute discharge tracking.
                    if (reading.Disconnected || reading.Charging)
                    {
                        if (active.Remove(reading.Id)) segmentChanged = true;
                        continue;
                    }

                    // Soft pause on brief wireless sleep / unavailable poll so short idle breaks do not wipe progress.
                    if (reading.Asleep || reading.BatteryUnavailable || reading.FromCache || !reading.Percent.HasValue)
                    {
                        ActiveSegment pausedSeg;
                        if (active.TryGetValue(reading.Id, out pausedSeg))
                        {
                            if (!pausedSeg.Paused)
                            {
                                pausedSeg.Paused = true;
                                pausedSeg.PausedAtUtc = nowUtc;
                                segmentChanged = true;
                            }
                            else if (nowUtc - pausedSeg.PausedAtUtc > MaxPauseGap)
                            {
                                active.Remove(reading.Id);
                                segmentChanged = true;
                            }
                        }
                        continue;
                    }

                    int percent = Math.Max(0, Math.Min(100, reading.Percent.Value));
                    ActiveSegment seg;
                    if (!active.TryGetValue(reading.Id, out seg))
                    {
                        active[reading.Id] = NewSegment(percent, nowUtc, false);
                        segmentChanged = true;
                        continue;
                    }

                    if (nowUtc < seg.LastUtc)
                    {
                        active[reading.Id] = NewSegment(percent, nowUtc, false);
                        segmentChanged = true;
                        continue;
                    }

                    if (seg.Paused)
                    {
                        TimeSpan pauseSpan = nowUtc - seg.PausedAtUtc;
                        if (pauseSpan < TimeSpan.Zero || pauseSpan > MaxPauseGap || percent > seg.LastPercent + 1)
                        {
                            active[reading.Id] = NewSegment(percent, nowUtc, false);
                            segmentChanged = true;
                            continue;
                        }
                        if (percent < seg.LastPercent && pauseSpan > MaxPauseDropGap)
                        {
                            active[reading.Id] = NewSegment(percent, nowUtc, false);
                            segmentChanged = true;
                            continue;
                        }
                        seg.Paused = false;
                        seg.LastUtc = nowUtc;
                        segmentChanged = true;
                        if (percent < seg.LastPercent)
                        {
                            percentDropped = true;
                            if (HandleDropLocked(reading.Id, seg, percent, nowUtc)) dirty = true;
                        }
                        continue;
                    }

                    TimeSpan dt = nowUtc - seg.LastUtc;
                    if (dt > MaxGap)
                    {
                        active[reading.Id] = NewSegment(percent, nowUtc, false);
                        segmentChanged = true;
                        continue;
                    }

                    if (percent > seg.LastPercent)
                    {
                        if (percent > seg.LastPercent + 1)
                        {
                            active[reading.Id] = NewSegment(percent, nowUtc, false);
                            segmentChanged = true;
                        }
                        else
                        {
                            seg.ActiveSeconds += dt.TotalSeconds;
                            seg.LastUtc = nowUtc;
                        }
                        continue;
                    }

                    seg.ActiveSeconds += dt.TotalSeconds;
                    seg.LastUtc = nowUtc;

                    if (percent < seg.LastPercent)
                    {
                        percentDropped = true;
                        segmentChanged = true;
                        if (HandleDropLocked(reading.Id, seg, percent, nowUtc)) dirty = true;
                    }
                }

                if (dirty || percentDropped || segmentChanged) pendingSave = true;
                if (dirty || percentDropped || (pendingSave && (lastSegmentSaveUtc == DateTime.MinValue || Math.Abs((nowUtc - lastSegmentSaveUtc).TotalSeconds) >= SegmentSaveInterval.TotalSeconds)))
                {
                    if (SaveLocked()) lastSegmentSaveUtc = nowUtc;
                }
            }
        }

        public void Flush()
        {
            lock (gate)
            {
                if (pendingSave) SaveLocked();
            }
        }

        private bool HandleDropLocked(string id, ActiveSegment seg, int percent, DateTime nowUtc)
        {
            int step = seg.LastPercent - percent;
            if (step > 0 && (seg.ObservedStep <= 0 || step < seg.ObservedStep))
                seg.ObservedStep = step;

            seg.LastPercent = percent;
            seg.EdgeCount++;
            if (seg.EdgeCount == 1)
            {
                seg.FirstEdgePercent = percent;
                seg.FirstEdgeActiveSeconds = seg.ActiveSeconds;
            }

            double sampleDrop;
            double sampleHours;
            if (!TryExtractSample(seg, out sampleDrop, out sampleHours))
                return false;

            double rate = sampleDrop / sampleHours;
            bool committed = false;
            if (rate >= MinValidRatePctPerHour && rate <= MaxValidRatePctPerHour)
            {
                RecordSampleLocked(id, sampleDrop, sampleHours, rate, nowUtc);
                committed = true;
            }

            // Re-anchor right on a verified drop transition so the next segment starts on a clean edge.
            seg.AnchorPercent = percent;
            seg.AnchorUtc = nowUtc;
            seg.ActiveSeconds = 0;
            seg.StartedOnEdge = true;
            seg.EdgeCount = 0;
            seg.FirstEdgePercent = percent;
            seg.FirstEdgeActiveSeconds = 0;
            return committed;
        }

        private static bool TryExtractSample(ActiveSegment seg, out double sampleDrop, out double sampleHours)
        {
            sampleDrop = 0;
            sampleHours = 0;

            // Prefer unbiased edge-to-edge measurement when the segment started mid-bucket
            // and has observed at least two downward transitions.
            if (!seg.StartedOnEdge && seg.EdgeCount >= 2)
            {
                int edgeDrop = seg.FirstEdgePercent - seg.LastPercent;
                double edgeHours = (seg.ActiveSeconds - seg.FirstEdgeActiveSeconds) / 3600.0;
                bool edgeNormal = edgeDrop >= 2 && edgeHours >= MinSegmentHours;
                bool edgeFast = edgeDrop >= FastSegmentDrop && edgeHours >= FastSegmentHours;
                if (edgeNormal || edgeFast)
                {
                    sampleDrop = edgeDrop;
                    sampleHours = edgeHours;
                    return true;
                }
            }

            int drop = seg.AnchorPercent - seg.LastPercent;
            double hours = seg.ActiveSeconds / 3600.0;

            // If we started at an unknown point inside a coarse step (e.g. 5%-stepped mice)
            // and only saw 1 drop so far, reject short-window samples to avoid start-phase spikes.
            if (!seg.StartedOnEdge && seg.EdgeCount == 1 && hours < FirstEdgeMinHours && drop < FirstEdgeLargeDrop)
                return false;

            bool reachedNormal = drop >= MinSegmentDrop && hours >= MinSegmentHours;
            bool reachedFast = drop >= FastSegmentDrop && hours >= FastSegmentHours;
            if (reachedNormal || reachedFast)
            {
                sampleDrop = drop;
                sampleHours = hours;
                return true;
            }
            return false;
        }

        public UsageEstimate Estimate(DeviceReading reading)
        {
            if (reading == null || string.IsNullOrEmpty(reading.Id)) return null;
            if (reading.Disconnected || reading.Charging || reading.Asleep ||
                reading.BatteryUnavailable || reading.FromCache || !reading.Percent.HasValue)
                return null;

            int percent = Math.Max(0, Math.Min(100, reading.Percent.Value));
            double baselineRate = 100.0 / BaselineFullHours(reading);
            if (reading.IsDemo)
            {
                return BuildEstimate(percent, baselineRate, false, false, 4);
            }

            lock (gate)
            {
                DeviceModel model;
                if (models.TryGetValue(reading.Id, out model) &&
                    model.SampleCount > 0 &&
                    model.RatePctPerHour >= MinValidRatePctPerHour &&
                    model.RatePctPerHour <= MaxValidRatePctPerHour)
                {
                    double rate = model.RatePctPerHour;
                    ActiveSegment liveSeg;
                    double liveRate;
                    double liveDrop;
                    if (active.TryGetValue(reading.Id, out liveSeg) && TryPreviewRate(liveSeg, out liveRate, out liveDrop))
                    {
                        double clampedLive = Math.Max(rate * 0.4, Math.Min(rate * 2.5, liveRate));
                        double liveWeight = Math.Min(0.35, liveDrop / (liveDrop + 10.0));
                        rate = rate * (1.0 - liveWeight) + clampedLive * liveWeight;
                    }
                    bool calibrating = model.SampleCount < 2 && model.TotalDropPct < 8.0;
                    return BuildEstimate(percent, rate, calibrating, false, model.SampleCount);
                }

                ActiveSegment seg;
                double previewRate;
                double previewDrop;
                if (active.TryGetValue(reading.Id, out seg) && TryPreviewRate(seg, out previewRate, out previewDrop))
                {
                    // Bayesian blend with realistic baseline during early preview to prevent sudden spikes.
                    double blendedRate = (baselineRate * PreviewPriorWeightPct + previewRate * previewDrop) /
                        (PreviewPriorWeightPct + previewDrop);
                    return BuildEstimate(percent, blendedRate, true, false, 0);
                }
            }

            return BuildEstimate(percent, baselineRate, false, true, 0);
        }

        private static bool TryPreviewRate(ActiveSegment seg, out double rate, out double weightDrop)
        {
            rate = 0;
            weightDrop = 0;
            if (seg == null) return false;

            if (!seg.StartedOnEdge && seg.EdgeCount >= 2)
            {
                int edgeDrop = seg.FirstEdgePercent - seg.LastPercent;
                double edgeHours = (seg.ActiveSeconds - seg.FirstEdgeActiveSeconds) / 3600.0;
                if (edgeDrop >= 1 && edgeHours >= MinPreviewHours)
                {
                    double candidate = edgeDrop / edgeHours;
                    if (candidate >= MinValidRatePctPerHour && candidate <= MaxValidRatePctPerHour)
                    {
                        rate = candidate;
                        weightDrop = edgeDrop;
                        return true;
                    }
                }
            }

            int drop = seg.AnchorPercent - seg.LastPercent;
            double hours = seg.ActiveSeconds / 3600.0;
            if (!seg.StartedOnEdge && seg.EdgeCount == 1 && hours < 0.25 && drop < FirstEdgeLargeDrop)
                return false;

            if (drop >= MinPreviewDrop && hours >= MinPreviewHours)
            {
                double candidate = drop / hours;
                if (candidate >= MinValidRatePctPerHour && candidate <= MaxValidRatePctPerHour)
                {
                    rate = candidate;
                    weightDrop = drop;
                    return true;
                }
            }
            return false;
        }

        internal static double BaselineFullHours(DeviceReading reading)
        {
            if (reading != null)
            {
                string name = (reading.Name ?? "").ToLowerInvariant();
                if (name.Contains("cloud alpha")) return 200.0;
                if (name.Contains("cloud iii")) return 90.0;
                if (name.Contains("blackshark")) return 30.0;
                if (name.Contains("nova 7") || name.Contains("arctis 7+")) return 30.0;
                if (name.Contains("cloud flight")) return 24.0;

                switch (reading.Kind)
                {
                    case DeviceKind.Mouse: return 36.0;
                    case DeviceKind.Headset: return 24.0;
                    case DeviceKind.Keyboard: return 60.0;
                    case DeviceKind.Controller: return 20.0;
                    case DeviceKind.Speaker: return 12.0;
                }
            }
            return 30.0;
        }

        public int SampleCount(string id)
        {
            if (string.IsNullOrEmpty(id)) return 0;
            lock (gate)
            {
                DeviceModel model;
                return models.TryGetValue(id, out model) ? model.SampleCount : 0;
            }
        }

        public double? Rate(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            lock (gate)
            {
                DeviceModel model;
                if (models.TryGetValue(id, out model) && model.SampleCount > 0)
                    return model.RatePctPerHour;
                return null;
            }
        }

        private static UsageEstimate BuildEstimate(int percent, double ratePctPerHour, bool calibrating, bool isBaseline, int sampleCount)
        {
            var est = new UsageEstimate();
            est.RatePctPerHour = ratePctPerHour;
            est.Calibrating = calibrating;
            est.IsBaseline = isBaseline;
            est.SampleCount = sampleCount;
            if (percent <= 0)
            {
                est.Remaining = TimeSpan.Zero;
            }
            else
            {
                double hours = percent / ratePctPerHour;
                if (hours > 24.0 * 365.0) hours = 24.0 * 365.0;
                est.Remaining = TimeSpan.FromHours(hours);
            }
            return est;
        }

        private static ActiveSegment NewSegment(int percent, DateTime nowUtc, bool startedOnEdge)
        {
            var seg = new ActiveSegment();
            seg.AnchorPercent = percent;
            seg.AnchorUtc = nowUtc;
            seg.LastPercent = percent;
            seg.LastUtc = nowUtc;
            seg.ActiveSeconds = 0;
            seg.StartedOnEdge = startedOnEdge;
            seg.EdgeCount = 0;
            seg.FirstEdgePercent = percent;
            seg.FirstEdgeActiveSeconds = 0;
            seg.ObservedStep = 0;
            seg.Paused = false;
            seg.PausedAtUtc = DateTime.MinValue;
            return seg;
        }

        private void RecordSampleLocked(string id, double drop, double hours, double rate, DateTime nowUtc)
        {
            DeviceModel model;
            if (!models.TryGetValue(id, out model))
            {
                model = new DeviceModel();
                model.RatePctPerHour = rate;
                model.TotalDropPct = drop;
                model.TotalActiveHours = hours;
                model.SampleCount = 1;
                model.UpdatedUtc = nowUtc;
                models[id] = model;
                return;
            }

            double sanitizedRate = rate;
            if (model.SampleCount >= 2)
            {
                double minRate = Math.Max(MinValidRatePctPerHour, model.RatePctPerHour * 0.35);
                double maxRate = Math.Min(MaxValidRatePctPerHour, model.RatePctPerHour * 2.8);
                sanitizedRate = Math.Max(minRate, Math.Min(maxRate, rate));
            }

            double alpha = Math.Min(0.45, Math.Max(0.18, drop / 16.0));
            model.RatePctPerHour = model.RatePctPerHour * (1.0 - alpha) + sanitizedRate * alpha;
            model.TotalDropPct += drop;
            model.TotalActiveHours += hours;
            model.SampleCount++;
            model.UpdatedUtc = nowUtc;
        }

        private bool SaveLocked()
        {
            if (string.IsNullOrEmpty(path)) return false;
            try
            {
                var lines = new List<string>();
                lines.Add("# DeskVolt battery-usage v2");
                foreach (KeyValuePair<string, DeviceModel> pair in models)
                {
                    DeviceModel m = pair.Value;
                    lines.Add("M\t" + Escape(pair.Key) + "\t" +
                        m.RatePctPerHour.ToString("R", CultureInfo.InvariantCulture) + "\t" +
                        m.TotalDropPct.ToString("R", CultureInfo.InvariantCulture) + "\t" +
                        m.TotalActiveHours.ToString("R", CultureInfo.InvariantCulture) + "\t" +
                        m.SampleCount.ToString(CultureInfo.InvariantCulture) + "\t" +
                        m.UpdatedUtc.Ticks.ToString(CultureInfo.InvariantCulture));
                }
                foreach (KeyValuePair<string, ActiveSegment> pair in active)
                {
                    ActiveSegment s = pair.Value;
                    lines.Add("S\t" + Escape(pair.Key) + "\t" +
                        s.AnchorPercent.ToString(CultureInfo.InvariantCulture) + "\t" +
                        s.AnchorUtc.Ticks.ToString(CultureInfo.InvariantCulture) + "\t" +
                        s.LastPercent.ToString(CultureInfo.InvariantCulture) + "\t" +
                        s.LastUtc.Ticks.ToString(CultureInfo.InvariantCulture) + "\t" +
                        s.ActiveSeconds.ToString("R", CultureInfo.InvariantCulture) + "\t" +
                        (s.StartedOnEdge ? "1" : "0") + "\t" +
                        s.EdgeCount.ToString(CultureInfo.InvariantCulture) + "\t" +
                        s.FirstEdgePercent.ToString(CultureInfo.InvariantCulture) + "\t" +
                        s.FirstEdgeActiveSeconds.ToString("R", CultureInfo.InvariantCulture) + "\t" +
                        s.ObservedStep.ToString(CultureInfo.InvariantCulture) + "\t" +
                        (s.Paused ? "1" : "0") + "\t" +
                        s.PausedAtUtc.Ticks.ToString(CultureInfo.InvariantCulture));
                }
                AtomicFile.WriteAllLines(path, lines, Encoding.UTF8);
                pendingSave = false;
                return true;
            }
            catch (Exception ex) { Log.Debug("Battery usage save failed: " + ex.Message); return false; }
        }

        private void Load()
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            try
            {
                foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                {
                    if (string.IsNullOrWhiteSpace(line) || line[0] == '#') continue;
                    string[] parts = line.Split('\t');
                    if (parts.Length >= 7 && parts[0] == "M" && !string.IsNullOrEmpty(parts[1]))
                    {
                        double rate, totalDrop, totalHours;
                        int samples;
                        long ticks;
                        if (!double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out rate)) continue;
                        if (!double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out totalDrop)) continue;
                        if (!double.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out totalHours)) continue;
                        if (!int.TryParse(parts[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out samples)) continue;
                        if (!long.TryParse(parts[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out ticks)) continue;
                        if (double.IsNaN(rate) || double.IsInfinity(rate) ||
                            rate < MinValidRatePctPerHour || rate > MaxValidRatePctPerHour ||
                            samples <= 0 || ticks <= 0 || ticks > DateTime.MaxValue.Ticks)
                            continue;

                        var model = new DeviceModel();
                        model.RatePctPerHour = rate;
                        model.TotalDropPct = Math.Max(0, totalDrop);
                        model.TotalActiveHours = Math.Max(0, totalHours);
                        model.SampleCount = samples;
                        model.UpdatedUtc = new DateTime(ticks, DateTimeKind.Utc);
                        models[parts[1]] = model;
                    }
                    else if (parts.Length >= 14 && parts[0] == "S" && !string.IsNullOrEmpty(parts[1]))
                    {
                        int anchorPct, lastPct, edgeCount, firstEdgePct, observedStep;
                        long anchorTicks, lastTicks, pausedTicks;
                        double activeSec, firstEdgeSec;
                        if (!int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out anchorPct)) continue;
                        if (!long.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out anchorTicks)) continue;
                        if (!int.TryParse(parts[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out lastPct)) continue;
                        if (!long.TryParse(parts[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out lastTicks)) continue;
                        if (!double.TryParse(parts[6], NumberStyles.Float, CultureInfo.InvariantCulture, out activeSec)) continue;
                        if (!int.TryParse(parts[8], NumberStyles.Integer, CultureInfo.InvariantCulture, out edgeCount)) continue;
                        if (!int.TryParse(parts[9], NumberStyles.Integer, CultureInfo.InvariantCulture, out firstEdgePct)) continue;
                        if (!double.TryParse(parts[10], NumberStyles.Float, CultureInfo.InvariantCulture, out firstEdgeSec)) continue;
                        if (!int.TryParse(parts[11], NumberStyles.Integer, CultureInfo.InvariantCulture, out observedStep)) continue;
                        if (!long.TryParse(parts[13], NumberStyles.Integer, CultureInfo.InvariantCulture, out pausedTicks)) continue;
                        if (anchorPct < 0 || anchorPct > 100 || lastPct < 0 || lastPct > 100 ||
                            double.IsNaN(activeSec) || double.IsInfinity(activeSec) || activeSec < 0 ||
                            double.IsNaN(firstEdgeSec) || double.IsInfinity(firstEdgeSec) || firstEdgeSec < 0 ||
                            anchorTicks <= 0 || anchorTicks > DateTime.MaxValue.Ticks ||
                            lastTicks <= 0 || lastTicks > DateTime.MaxValue.Ticks ||
                            pausedTicks < 0 || pausedTicks > DateTime.MaxValue.Ticks)
                            continue;

                        var seg = new ActiveSegment();
                        seg.AnchorPercent = anchorPct;
                        seg.AnchorUtc = new DateTime(anchorTicks, DateTimeKind.Utc);
                        seg.LastPercent = lastPct;
                        seg.LastUtc = new DateTime(lastTicks, DateTimeKind.Utc);
                        seg.ActiveSeconds = activeSec;
                        seg.StartedOnEdge = parts[7] == "1";
                        seg.EdgeCount = Math.Max(0, edgeCount);
                        seg.FirstEdgePercent = Math.Max(0, Math.Min(100, firstEdgePct));
                        seg.FirstEdgeActiveSeconds = firstEdgeSec;
                        seg.ObservedStep = Math.Max(0, observedStep);
                        seg.Paused = parts[12] == "1";
                        seg.PausedAtUtc = pausedTicks > 0 ? new DateTime(pausedTicks, DateTimeKind.Utc) : DateTime.MinValue;
                        active[parts[1]] = seg;
                    }
                }
            }
            catch (Exception ex) { Log.Debug("Battery usage load failed: " + ex.Message); }
        }

        private static string Escape(string value)
        {
            return (value ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
        }
    }

    internal static class BatteryUsage
    {
        internal static readonly BatteryUsageStore Store = new BatteryUsageStore(ResolvePath());

        private static string ResolvePath()
        {
            try
            {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (!string.IsNullOrEmpty(local))
                    return Path.Combine(local, Program.AppName, "battery-usage.tsv");
            }
            catch { }
            return Path.Combine(Path.GetTempPath(), Program.AppName, "battery-usage.tsv");
        }

        internal static bool CanShowEstimate(DeviceReading reading)
        {
            return reading != null &&
                !reading.Disconnected &&
                !reading.Charging &&
                !reading.Asleep &&
                !reading.BatteryUnavailable &&
                !reading.FromCache &&
                reading.Percent.HasValue;
        }

        internal static string FormatRemaining(TimeSpan remaining)
        {
            double totalMinutes = remaining.TotalMinutes;
            if (totalMinutes <= 0) return "不足 1 分钟";
            if (totalMinutes < 60.0)
            {
                int mins = Math.Max(1, (int)Math.Round(totalMinutes));
                return mins + " 分钟";
            }
            if (remaining.TotalHours < 24.0)
            {
                int rounded = ((int)Math.Round(totalMinutes / 5.0)) * 5;
                int hours = rounded / 60;
                int mins = rounded % 60;
                if (hours >= 24) return "24 小时";
                if (mins == 0) return hours + " 小时";
                return hours + " 小时 " + mins + " 分";
            }
            if (remaining.TotalHours < 72.0)
            {
                int hours = (int)Math.Round(remaining.TotalHours);
                return hours + " 小时";
            }
            double days = Math.Round(remaining.TotalHours / 24.0 * 10.0) / 10.0;
            string text = days.ToString("0.0", CultureInfo.InvariantCulture);
            if (text.EndsWith(".0", StringComparison.Ordinal)) text = text.Substring(0, text.Length - 2);
            return text + " 天";
        }

        internal static string CardLineText(DeviceReading reading)
        {
            if (!CanShowEstimate(reading)) return null;
            UsageEstimate est = Store.Estimate(reading);
            if (est == null) return null;
            if (est.IsBaseline) return "参考可用 " + FormatRemaining(est.Remaining);
            if (est.Calibrating) return "预计可用 " + FormatRemaining(est.Remaining) + "（校准中）";
            return "预计可用 " + FormatRemaining(est.Remaining);
        }

        internal static string HoverText(DeviceReading reading)
        {
            if (!CanShowEstimate(reading)) return null;
            UsageEstimate est = Store.Estimate(reading);
            if (est == null) return null;
            return (est.IsBaseline ? "参考约 " : "约 ") + FormatRemaining(est.Remaining);
        }

        internal static string TooltipLine(DeviceReading reading)
        {
            if (!CanShowEstimate(reading)) return null;
            UsageEstimate est = Store.Estimate(reading);
            if (est == null) return null;
            if (est.IsBaseline)
                return "预计可用：参考约 " + FormatRemaining(est.Remaining) + "（按同类参考估算，掉电后自动校准）";
            string rateText = est.RatePctPerHour.ToString("0.0", CultureInfo.InvariantCulture);
            return "预计可用：约 " + FormatRemaining(est.Remaining) +
                "（实测约 " + rateText + "%/小时" + (est.Calibrating ? "，校准中" : "") + "）";
        }
    }
}
