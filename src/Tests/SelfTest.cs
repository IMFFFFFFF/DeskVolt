using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace DeskVolt
{
    public static class SelfTest
    {
        public static bool Run()
        {
            var lines = new List<string>();
            int passed = 0;
            int failed = 0;

            Action<string, bool> check = (name, condition) =>
            {
                if (condition) { passed++; lines.Add("PASS  " + name); }
                else { failed++; lines.Add("FAIL  " + name); }
            };

            L10n.SuppressCustomNamesForTest = true;
            try
            {
                CheckChargeHistory(check);
                CheckBatteryUsage(check);
                CheckNordicRecovery(check);
                CheckExpandedProtocols(check);

                var monitor = new System.Drawing.Rectangle(0, 0, 1920, 1080);
                check("borderless fullscreen hides taskbar widget", TaskbarGeometry.CoversScreen(monitor, monitor));
                check("maximized work area keeps taskbar widget", !TaskbarGeometry.CoversScreen(
                    new System.Drawing.Rectangle(-8, -8, 1936, 1056), monitor));
                check("windowed app keeps taskbar widget", !TaskbarGeometry.CoversScreen(
                    new System.Drawing.Rectangle(100, 100, 1280, 720), monitor));
                check("fullscreen on negative-coordinate monitor", TaskbarGeometry.CoversScreen(
                    new System.Drawing.Rectangle(-2560, -360, 2560, 1440),
                    new System.Drawing.Rectangle(-2560, -360, 2560, 1440)));
                check("fullscreen tolerance", TaskbarGeometry.CoversScreen(
                    new System.Drawing.Rectangle(2, 2, 1916, 1076), monitor));
                check("empty window is not fullscreen", !TaskbarGeometry.CoversScreen(
                    System.Drawing.Rectangle.Empty, monitor));

                byte[] descriptor =
                {
                    0x05, 0x06, 0x09, 0x01, 0x15, 0x00, 0x25, 0x64, 0x75, 0x08, 0x95, 0x01, 0x85, 0x03, 0xB1, 0x02,
                    0x05, 0x06, 0x09, 0x20, 0x15, 0x00, 0x25, 0x64, 0x75, 0x08, 0x95, 0x01, 0x85, 0x03, 0xB1, 0x02
                };
                HidReportDescriptor parsed = HidReportDescriptor.Parse(descriptor);
                HidReportField battery = parsed.FindBattery();
                check("descriptor parses battery field", battery != null);
                check("battery field bit offset is 8", battery != null && battery.BitOffset == 8);
                check("battery field is a feature report", battery != null && battery.Type == HidReportType.Feature);
                check("descriptor uses report ids", parsed.UsesReportIds);

                byte[] featureBuffer = { 0x03, 0x05, 0x57 };
                check("feature battery extraction = 87", HidReportDescriptor.ExtractBits(featureBuffer, 1, 8, 8, 100) == 87);
                byte[] unnumbered = { 0x05, 0x57 };
                check("unnumbered battery extraction = 87", HidReportDescriptor.ExtractBits(unnumbered, 0, 8, 8, 100) == 87);

                byte[] razer = RazerProtocol.BuildRequest(91, 0x1F);
                check("razer request length 91", razer.Length == 91);
                check("razer request header", razer[6] == 0x02 && razer[7] == 0x07 && razer[8] == 0x80);
                check("razer checksum 0x85", razer[89] == 0x85);
                byte[] razerReply = new byte[91];
                razerReply[1] = 0x02; razerReply[10] = 128;
                check("razer battery = 50%", RazerProtocol.ParseBattery(razerReply) == 50);
                check("razer rejects empty reply", RazerProtocol.ParseBattery(new byte[3]) == null);

                byte[] razerHeadsetRequest = RazerHeadsetProtocol.BuildRequest(64);
                check("razer headset request header", razerHeadsetRequest.Length == 64 &&
                    razerHeadsetRequest[0] == 0x02 && razerHeadsetRequest[1] == 0x80 && razerHeadsetRequest[10] == 0x21);
                byte[] razerHeadsetReply = new byte[64];
                razerHeadsetReply[0] = 0x02; razerHeadsetReply[15] = 77;
                check("razer headset battery = 77%", RazerHeadsetProtocol.ParseBattery(razerHeadsetReply) == 77);
                razerHeadsetReply[15] = 0;
                check("razer headset rejects zero", RazerHeadsetProtocol.ParseBattery(razerHeadsetReply) == null);

                byte[] blackSharkBatteryReply = {
                    0x02, 0x0E, 0x50, 0x49, 0x08, 0xC9, 0x3B, 0x63,
                    0x0F, 0x00, 0x04, 0x00, 0x21, 0x01, 0x01, 0x64
                };
                check("blackshark accepts acknowledged battery reply",
                    RazerHeadsetProtocol.ParseBlackSharkBattery(blackSharkBatteryReply) == 100);
                blackSharkBatteryReply[12] = 0x20; blackSharkBatteryReply[15] = 1;
                check("blackshark link reports are not battery readings",
                    !RazerHeadsetProtocol.ParseBlackSharkBattery(blackSharkBatteryReply).HasValue);

                byte[] nordic = Nordic52Protocol.BuildRequest();
                check("nordic52 packet", nordic.Length == 17 && nordic[0] == 0x08 && nordic[1] == 0x04 && nordic[16] == 0x49);
                byte[] nordicReply = new byte[17];
                nordicReply[0] = 0x08; nordicReply[1] = 0x04; nordicReply[6] = 35;
                bool wired;
                int? nordicPercent = Nordic52Protocol.ParseBattery(nordicReply, out wired);
                check("nordic52 battery = 35%", nordicPercent == 35 && !wired);

                byte[] nordic54 = Nordic54Protocol.BuildRequest(1);
                check("nordic54 packet", nordic54.Length == 64 && nordic54[2] == 0x72 && nordic54[6] == 0x07);
                byte[] nordic54Reply = new byte[64];
                nordic54Reply[1] = 0x72; nordic54Reply[5] = 0x07; nordic54Reply[7] = 100;
                bool answered;
                check("nordic54 battery = 100%", Nordic54Protocol.ParseBattery(nordic54Reply, out answered) == 100 && answered);

                byte[] mchoseRequest = MchoseProtocol.BuildBatteryRequest(21);
                check("mchose request header", mchoseRequest.Length == 21 && mchoseRequest[0] == 0x11 && mchoseRequest[1] == 0xF4 && mchoseRequest[2] == 0x55);
                check("mchose caps 0x12 output to 0x11 size", MchoseProtocol.BuildBatteryRequest(64).Length == 21);
                byte[] mchosePayload = new byte[20];
                mchosePayload[0] = 0xE2; mchosePayload[1] = 0x01; mchosePayload[2] = 0x01; mchosePayload[4] = 76; mchosePayload[6] = 0x02;
                byte[] mchoseName = Encoding.ASCII.GetBytes("K7 Ultra");
                Buffer.BlockCopy(mchoseName, 0, mchosePayload, 9, mchoseName.Length);
                byte[] mchosePacket = new byte[21];
                mchosePacket[0] = 0x13;
                for (int i = 0; i < 20; i++) mchosePacket[i + 1] = (byte)(mchosePayload[i] ^ 0xFF);
                ProbeResult mchose = MchoseProtocol.ParseStatus(mchosePacket, null);
                check("mchose battery = 76%", mchose != null && mchose.Percent == 76 && !mchose.Charging);
                check("mchose device name", mchose != null && mchose.ModelName == "K7 Ultra");

                // MCHOSE wireless keyboard protocols (Report 0x13 & GLW 0x55 0x05)
                byte[] kbReq13 = MchoseKeyboardProtocol.BuildReport13Request(20);
                check("mchose kb report13 request frame and checksum",
                    kbReq13.Length == 20 && kbReq13[0] == 0x13 && kbReq13[1] == 0x4A && kbReq13[2] == 0x01 && kbReq13[19] == 0x5E);

                byte[] kbReply94 = new byte[20];
                kbReply94[0] = 0x13; kbReply94[1] = 0x4A; kbReply94[2] = 0x01; kbReply94[3] = 0x00; kbReply94[4] = 0x02; kbReply94[5] = 94; kbReply94[6] = 0x00;
                int kbSum94 = 0; for (int i = 0; i < 19; i++) kbSum94 += kbReply94[i];
                kbReply94[19] = (byte)(kbSum94 & 0xFF);
                ProbeResult kb94 = MchoseKeyboardProtocol.ParseReport13Reply(kbReply94, null);
                check("mchose kb report13 parses 94% discharging", kb94 != null && kb94.Percent == 94 && !kb94.Charging && !kb94.Full);

                byte[] kbReply50Chg = new byte[20];
                kbReply50Chg[0] = 0x13; kbReply50Chg[1] = 0x4A; kbReply50Chg[2] = 0x01; kbReply50Chg[3] = 0x00; kbReply50Chg[4] = 0x02; kbReply50Chg[5] = 50; kbReply50Chg[6] = 0x10;
                int kbSum50 = 0; for (int i = 0; i < 19; i++) kbSum50 += kbReply50Chg[i];
                kbReply50Chg[19] = (byte)(kbSum50 & 0xFF);
                ProbeResult kb50 = MchoseKeyboardProtocol.ParseReport13Reply(kbReply50Chg, null);
                check("mchose kb report13 parses 50% charging (0x10 nibble)", kb50 != null && kb50.Percent == 50 && kb50.Charging);

                byte[] kbReplyFull = new byte[20];
                kbReplyFull[0] = 0x13; kbReplyFull[1] = 0x4A; kbReplyFull[2] = 0x01; kbReplyFull[3] = 0x00; kbReplyFull[4] = 0x02; kbReplyFull[5] = 100; kbReplyFull[6] = 0x01;
                int kbSumFull = 0; for (int i = 0; i < 19; i++) kbSumFull += kbReplyFull[i];
                kbReplyFull[19] = (byte)(kbSumFull & 0xFF);
                ProbeResult kbFull = MchoseKeyboardProtocol.ParseReport13Reply(kbReplyFull, null);
                check("mchose kb report13 keeps 0x01 full flag non-charging", kbFull != null && kbFull.Percent == 100 && kbFull.Full && !kbFull.Charging);

                byte[] kbReplyShort = new byte[] { 0x13, 0x4A, 0x01, 0x00, 0x02, 68, 0x00 };
                ProbeResult kbShort = MchoseKeyboardProtocol.ParseReport13Reply(kbReplyShort, null);
                check("mchose kb report13 parses 7-byte short reply", kbShort != null && kbShort.Percent == 68 && !kbShort.Charging);

                kbReply94[19] ^= 0x01;
                check("mchose kb report13 rejects bad checksum", MchoseKeyboardProtocol.ParseReport13Reply(kbReply94, null) == null);
                byte[] kbReplyBadPct = new byte[] { 0x13, 0x4A, 0x01, 0x00, 0x02, 120, 0x00 };
                check("mchose kb report13 rejects out-of-range percent", MchoseKeyboardProtocol.ParseReport13Reply(kbReplyBadPct, null) == null);

                byte[] glwReq = MchoseKeyboardProtocol.BuildGlwReadRequest(65);
                check("mchose kb glw 65-byte request frame",
                    glwReq.Length == 65 && glwReq[0] == 0x00 && glwReq[1] == 0x55 && glwReq[2] == 0x05 && glwReq[4] == 0x38 && glwReq[5] == 0x38);

                byte[] glwReply80 = new byte[65];
                glwReply80[0] = 0x00; glwReply80[1] = 0xAA; glwReply80[2] = 0x05; glwReply80[3] = 0x00; glwReply80[5] = 0x38;
                glwReply80[1 + 8 + 32] = 80;
                int glwSum80 = 0; for (int i = 1 + 4; i < 1 + 8 + 0x38; i++) glwSum80 += glwReply80[i];
                glwReply80[4] = (byte)(glwSum80 & 0xFF);
                ProbeResult glw80 = MchoseKeyboardProtocol.ParseGlwReply(glwReply80, null);
                check("mchose kb glw parses 80% discharging", glw80 != null && glw80.Percent == 80 && !glw80.Charging);

                byte[] glwReplyChg = new byte[65];
                glwReplyChg[0] = 0x00; glwReplyChg[1] = 0xAA; glwReplyChg[2] = 0x05; glwReplyChg[3] = 0x00; glwReplyChg[5] = 0x38;
                glwReplyChg[1 + 8 + 32] = (byte)(0x80 | 65);
                int glwSumChg = 0; for (int i = 1 + 4; i < 1 + 8 + 0x38; i++) glwSumChg += glwReplyChg[i];
                glwReplyChg[4] = (byte)(glwSumChg & 0xFF);
                ProbeResult glwChg = MchoseKeyboardProtocol.ParseGlwReply(glwReplyChg, null);
                check("mchose kb glw parses 65% charging (bit 7)", glwChg != null && glwChg.Percent == 65 && glwChg.Charging);

                byte[] glwReplyAsleep = new byte[65];
                glwReplyAsleep[0] = 0x00; glwReplyAsleep[1] = 0xAA; glwReplyAsleep[2] = 0x05; glwReplyAsleep[3] = 0x00; glwReplyAsleep[5] = 0x38;
                glwReplyAsleep[4] = 0x38;
                ProbeResult glwAsleep = MchoseKeyboardProtocol.ParseGlwReply(glwReplyAsleep, null);
                check("mchose kb glw treats 0% non-charging as asleep", glwAsleep != null && glwAsleep.Asleep && !glwAsleep.Percent.HasValue);

                glwReply80[4] ^= 0x01;
                check("mchose kb glw rejects bad checksum", MchoseKeyboardProtocol.ParseGlwReply(glwReply80, null) == null);

                var kbProto = new MchoseKeyboardProtocol();
                var g87Report13Group = new DeviceGroup();
                g87Report13Group.Interfaces.Add(new HidInterfaceInfo { Vid = 0x3837, Pid = 0x201B, UsagePage = 0xFF02, Usage = 0x0002, OutputLength = 20 });
                var g87GlwGroup = new DeviceGroup();
                g87GlwGroup.Interfaces.Add(new HidInterfaceInfo { Vid = 0x3837, Pid = 0x3033, UsagePage = 0xFF31, Usage = 0x0074, OutputLength = 65 });
                var k87V3Group = new DeviceGroup();
                k87V3Group.Interfaces.Add(new HidInterfaceInfo { Vid = 0x3837, Pid = 0x1015, UsagePage = 0xFF80, Usage = 0x0001, InputLength = 64, OutputLength = 64 });
                var k87V3WrongPage = new DeviceGroup();
                k87V3WrongPage.Interfaces.Add(new HidInterfaceInfo { Vid = 0x3837, Pid = 0x1015, UsagePage = 0xFF70, Usage = 0x0071, InputLength = 65, OutputLength = 65 });
                var unknown3837Group = new DeviceGroup();
                unknown3837Group.Interfaces.Add(new HidInterfaceInfo { Vid = 0x3837, Pid = 0x9999, UsagePage = 0xFF02, Usage = 0x0002, OutputLength = 65 });
                check("mchose kb whitelist matches verified targets and rejects unknown 3837 PIDs",
                    kbProto.Matches(g87Report13Group) && kbProto.Matches(g87GlwGroup) &&
                    kbProto.Matches(k87V3Group) && !kbProto.Matches(k87V3WrongPage) && !kbProto.Matches(unknown3837Group));

                // MCHOSE Protocol V2 (0x4D over 0xFF80:0x0001 for 3837:1015 K87 V3 / G87 V3)
                byte[] v2BatReq = MchoseKeyboardProtocol.BuildV2BatteryRequest(64, 5);
                check("mchose kb v2 0904 battery request frame and xor checksum",
                    v2BatReq.Length == 64 && v2BatReq[0] == 0x4D && v2BatReq[1] == 0x01 && v2BatReq[2] == 0x03 &&
                    v2BatReq[4] == 0x04 && v2BatReq[5] == 0x09 && v2BatReq[7] == 0x05 && v2BatReq[8] == 0x0B);

                byte[] v2Bat67 = new byte[64];
                v2Bat67[0] = 0x4D; v2Bat67[1] = 0x01; v2Bat67[2] = 0x03; v2Bat67[3] = 0x02;
                v2Bat67[4] = 0x04; v2Bat67[5] = 0x09; v2Bat67[7] = 0x05; v2Bat67[8] = 0x00; v2Bat67[9] = 67;
                ProbeResult v2Res67 = MchoseKeyboardProtocol.ParseV2BatteryReply(v2Bat67, null);
                check("mchose kb v2 0904 parses 67% discharging", v2Res67 != null && v2Res67.Percent == 67 && !v2Res67.Charging && !v2Res67.Full);

                byte[] v2BatChg = new byte[64];
                v2BatChg[0] = 0x4D; v2BatChg[1] = 0x01; v2BatChg[2] = 0x03; v2BatChg[3] = 0x02;
                v2BatChg[4] = 0x04; v2BatChg[5] = 0x09; v2BatChg[8] = 0x01; v2BatChg[9] = 45;
                ProbeResult v2ResChg = MchoseKeyboardProtocol.ParseV2BatteryReply(v2BatChg, null);
                check("mchose kb v2 0904 parses 45% charging", v2ResChg != null && v2ResChg.Percent == 45 && v2ResChg.Charging && !v2ResChg.Full);

                byte[] v2BatFull = new byte[64];
                v2BatFull[0] = 0x4D; v2BatFull[1] = 0x01; v2BatFull[2] = 0x03; v2BatFull[3] = 0x02;
                v2BatFull[4] = 0x04; v2BatFull[5] = 0x09; v2BatFull[8] = 0x02; v2BatFull[9] = 99;
                ProbeResult v2ResFull = MchoseKeyboardProtocol.ParseV2BatteryReply(v2BatFull, null);
                check("mchose kb v2 0904 parses state 2 as 100% full", v2ResFull != null && v2ResFull.Percent == 100 && v2ResFull.Full && !v2ResFull.Charging);

                byte[] v2BatAsleep = new byte[64];
                v2BatAsleep[0] = 0x4D; v2BatAsleep[1] = 0x01; v2BatAsleep[2] = 0x03; v2BatAsleep[3] = 0x02;
                v2BatAsleep[4] = 0x04; v2BatAsleep[5] = 0x09; v2BatAsleep[8] = 0x00; v2BatAsleep[9] = 0x00;
                ProbeResult v2ResAsleep = MchoseKeyboardProtocol.ParseV2BatteryReply(v2BatAsleep, null);
                check("mchose kb v2 0904 treats 0% non-charging as asleep", v2ResAsleep != null && v2ResAsleep.Asleep);

                byte[] v2BatBad = new byte[64];
                v2BatBad[0] = 0x4D; v2BatBad[1] = 0x01; v2BatBad[2] = 0x03; v2BatBad[3] = 0x02;
                v2BatBad[4] = 0x04; v2BatBad[5] = 0x09; v2BatBad[8] = 0x03; v2BatBad[9] = 50;
                check("mchose kb v2 0904 rejects invalid charge state", MchoseKeyboardProtocol.ParseV2BatteryReply(v2BatBad, null) == null);

                byte[] v2InfoReq = MchoseKeyboardProtocol.BuildV2DeviceInfoRequest(64);
                check("mchose kb v2 0900 device info request frame and xor checksum",
                    v2InfoReq.Length == 64 && v2InfoReq[0] == 0x4D && v2InfoReq[1] == 0x01 &&
                    v2InfoReq[2] == 0x01 && v2InfoReq[3] == 0x10 && v2InfoReq[4] == 0x00 && v2InfoReq[5] == 0x09 && v2InfoReq[24] == 0x18);

                byte[] v2Info93 = new byte[64];
                v2Info93[0] = 0x4D; v2Info93[1] = 0x01; v2Info93[2] = 0x01; v2Info93[3] = 0x14;
                v2Info93[4] = 0x00; v2Info93[5] = 0x09; v2Info93[8] = 0x37; v2Info93[9] = 0x38;
                v2Info93[10] = 0x29; v2Info93[11] = 0x20; v2Info93[18] = 0x02; v2Info93[19] = 0x00; v2Info93[20] = 0x5D;
                ProbeResult v2InfoRes = MchoseKeyboardProtocol.ParseV2DeviceInfoReply(v2Info93, null);
                check("mchose kb v2 0900 parses captured 93% 2.4G reply",
                    v2InfoRes != null && v2InfoRes.Percent == 93 && !v2InfoRes.Charging && !v2InfoRes.Asleep);

                byte[] v2InfoAsleep = (byte[])v2Info93.Clone();
                v2InfoAsleep[18] = 0x00;
                ProbeResult v2InfoAsleepRes = MchoseKeyboardProtocol.ParseV2DeviceInfoReply(v2InfoAsleep, null);
                check("mchose kb v2 0900 treats connection 0 as asleep",
                    v2InfoAsleepRes != null && v2InfoAsleepRes.Asleep && !v2InfoAsleepRes.Percent.HasValue);

                byte[] v2InfoBadVid = (byte[])v2Info93.Clone();
                v2InfoBadVid[8] = 0xFF; v2InfoBadVid[9] = 0xFF;
                check("mchose kb v2 0900 rejects unready/unknown VID", MchoseKeyboardProtocol.ParseV2DeviceInfoReply(v2InfoBadVid, null) == null);

                check("k87 v3 keeps product name and falls back when generic",
                    L10n.DisplayName(0x3837, 0x1015, "MCHOSE K87 V3 2.4G") == "MCHOSE K87 V3 2.4G" &&
                    L10n.DisplayName(0x3837, 0x1015, "USB Receiver") == "MCHOSE K87 / G87 V3");

                // Shared OEM Feature 0x0C 0x01 0x20 0x00 mouse protocol (248D:5B5F M510 / SC580se & 248A:5B2F)
                byte[] f0cReq = Feature0C20MouseProtocol.BuildStatusRequest(33, 7);
                check("feature 0c20 mouse request frame",
                    f0cReq.Length == 33 && f0cReq[0] == 0x0C && f0cReq[1] == 0x01 && f0cReq[2] == 0x20 && f0cReq[3] == 0x00 && f0cReq[4] == 0x07);

                check("feature 0c20 mouse rejects echoed zero-payload request",
                    Feature0C20MouseProtocol.ParseStatusReply(f0cReq, null) == null);

                byte[] f0cM057Awake = new byte[33];
                f0cM057Awake[0] = 0x0C; f0cM057Awake[1] = 0x01; f0cM057Awake[2] = 0x20; f0cM057Awake[3] = 0x00;
                f0cM057Awake[8] = 0x4D; f0cM057Awake[9] = 0x30; f0cM057Awake[10] = 0x35; f0cM057Awake[11] = 0x37;
                f0cM057Awake[0x0F] = 0x25; f0cM057Awake[0x12] = 82; f0cM057Awake[0x13] = 0; f0cM057Awake[0x15] = 1;
                ProbeResult f0cRes82 = Feature0C20MouseProtocol.ParseStatusReply(f0cM057Awake, null);
                check("feature 0c20 mouse parses M057 82% awake",
                    f0cRes82 != null && f0cRes82.Percent == 82 && !f0cRes82.Charging && !f0cRes82.Asleep);

                byte[] f0cM057Asleep = (byte[])f0cM057Awake.Clone();
                f0cM057Asleep[0x15] = 0;
                ProbeResult f0cResAsleep = Feature0C20MouseProtocol.ParseStatusReply(f0cM057Asleep, null);
                check("feature 0c20 mouse treats M057 awake=0 non-charging as asleep",
                    f0cResAsleep != null && f0cResAsleep.Asleep);

                byte[] f0cM510Generic = new byte[33];
                f0cM510Generic[0] = 0x0C; f0cM510Generic[1] = 0x01; f0cM510Generic[2] = 0x20; f0cM510Generic[3] = 0x00;
                f0cM510Generic[8] = 0x4D; f0cM510Generic[9] = 0x35; f0cM510Generic[10] = 0x31; f0cM510Generic[11] = 0x30;
                f0cM510Generic[0x0F] = 0x12; f0cM510Generic[0x12] = 74; f0cM510Generic[0x13] = 0; f0cM510Generic[0x15] = 0;
                ProbeResult f0cResM510 = Feature0C20MouseProtocol.ParseStatusReply(f0cM510Generic, null);
                check("feature 0c20 mouse parses non-M057 sibling firmware (e.g. M510) without sensor hardcoding",
                    f0cResM510 != null && f0cResM510.Percent == 74 && !f0cResM510.Charging && !f0cResM510.Asleep);

                byte[] f0cCharging = (byte[])f0cM510Generic.Clone();
                f0cCharging[0x12] = 60; f0cCharging[0x13] = 1;
                ProbeResult f0cResChg = Feature0C20MouseProtocol.ParseStatusReply(f0cCharging, null);
                check("feature 0c20 mouse parses charging state",
                    f0cResChg != null && f0cResChg.Percent == 60 && f0cResChg.Charging && !f0cResChg.Full);

                byte[] f0cFull = (byte[])f0cM510Generic.Clone();
                f0cFull[0x12] = 98; f0cFull[0x13] = 2;
                ProbeResult f0cResFull = Feature0C20MouseProtocol.ParseStatusReply(f0cFull, null);
                check("feature 0c20 mouse parses full state as 100%",
                    f0cResFull != null && f0cResFull.Percent == 100 && f0cResFull.Full && !f0cResFull.Charging);

                byte[] f0cBad = (byte[])f0cM510Generic.Clone();
                f0cBad[0x12] = 105;
                check("feature 0c20 mouse rejects out-of-range percent",
                    Feature0C20MouseProtocol.ParseStatusReply(f0cBad, null) == null);

                var f0cProto = new Feature0C20MouseProtocol();
                var m510Group = new DeviceGroup();
                m510Group.Interfaces.Add(new HidInterfaceInfo { Vid = 0x248D, Pid = 0x5B5F, UsagePage = 0xFF00, Usage = 0x0001, FeatureLength = 33 });
                var deluxGroup = new DeviceGroup();
                deluxGroup.Interfaces.Add(new HidInterfaceInfo { Vid = 0x248A, Pid = 0x5B2F, UsagePage = 0xFF00, Usage = 0x0001, FeatureLength = 33 });
                var shortFeatGroup = new DeviceGroup();
                shortFeatGroup.Interfaces.Add(new HidInterfaceInfo { Vid = 0x248D, Pid = 0x5B5F, UsagePage = 0xFF00, Usage = 0x0001, FeatureLength = 16 });
                var unknown248dGroup = new DeviceGroup();
                unknown248dGroup.Interfaces.Add(new HidInterfaceInfo { Vid = 0x248D, Pid = 0x9999, UsagePage = 0xFF00, Usage = 0x0001, FeatureLength = 33 });
                check("feature 0c20 mouse whitelist matches 248D:5B5F and 248A:5B2F only",
                    f0cProto.Matches(m510Group) && f0cProto.Matches(deluxGroup) &&
                    !f0cProto.Matches(shortFeatGroup) && !f0cProto.Matches(unknown248dGroup));

                check("hyphenated Wireless-Receiver treated as generic and falls back to 2.4G mouse",
                    L10n.IsGenericName("Wireless-Receiver") &&
                    L10n.DisplayName(0x248D, 0x5B5F, "Wireless-Receiver") == "2.4G 无线鼠标");

                // SONiX / AULA / AJAZZ / candidate Wireless Link 20 01 keyboard protocol
                byte[] s2001Req = Sonix2001KeyboardProtocol.BuildBatteryRequest(33);
                check("sonix 2001 request frame and checksum",
                    s2001Req.Length == 33 && s2001Req[0] == 0x00 && s2001Req[1] == 0x20 && s2001Req[2] == 0x01 && s2001Req[32] == 0x21);

                byte[] s2001WithId = new byte[33];
                s2001WithId[0] = 0x00; s2001WithId[1] = 0x20; s2001WithId[2] = 0x01; s2001WithId[3] = 0x00; s2001WithId[4] = 33;
                ProbeResult s33 = Sonix2001KeyboardProtocol.ParseBatteryReply(s2001WithId, null);
                check("sonix 2001 parses reply with leading report id", s33 != null && s33.Percent == 33 && !s33.Charging);

                byte[] s2001NoId = new byte[] { 0x20, 0x01, 0x00, 88 };
                ProbeResult s88 = Sonix2001KeyboardProtocol.ParseBatteryReply(s2001NoId, null);
                check("sonix 2001 parses reply without leading report id", s88 != null && s88.Percent == 88 && !s88.Charging);

                byte[] s2001Zero = new byte[] { 0x00, 0x20, 0x01, 0x00, 0x00 };
                byte[] s2001Over = new byte[] { 0x20, 0x01, 0x00, 105 };
                byte[] s2001WrongHdr = new byte[] { 0x00, 0x20, 0x02, 0x00, 50 };
                check("sonix 2001 rejects zero, out-of-range, and unrelated replies",
                    Sonix2001KeyboardProtocol.ParseBatteryReply(s2001Zero, null) == null &&
                    Sonix2001KeyboardProtocol.ParseBatteryReply(s2001Over, null) == null &&
                    Sonix2001KeyboardProtocol.ParseBatteryReply(s2001WrongHdr, null) == null);

                var sProto = new Sonix2001KeyboardProtocol();
                var sonixFefe = new DeviceGroup();
                sonixFefe.Interfaces.Add(new HidInterfaceInfo { Vid = 0x0C45, Pid = 0xFEFE, UsagePage = 0xFF60, Usage = 0x0061, InputLength = 33, OutputLength = 33 });
                var wirelessLinkD101 = new DeviceGroup();
                wirelessLinkD101.Interfaces.Add(new HidInterfaceInfo { Vid = 0x362D, Pid = 0xD101, UsagePage = 0xFF60, Usage = 0x0061, InputLength = 33, OutputLength = 33 });
                var aulaF108 = new DeviceGroup { Product = "F108Pro Dongle" };
                aulaF108.Interfaces.Add(new HidInterfaceInfo { Vid = 0x05AC, Pid = 0x024F, UsagePage = 0xFF60, Usage = 0x0061, InputLength = 33, OutputLength = 33 });
                var apple024f = new DeviceGroup { Product = "Apple Magic Keyboard" };
                apple024f.Interfaces.Add(new HidInterfaceInfo { Vid = 0x05AC, Pid = 0x024F, UsagePage = 0xFF60, Usage = 0x0061, InputLength = 33, OutputLength = 33 });
                var unknownFf60 = new DeviceGroup();
                unknownFf60.Interfaces.Add(new HidInterfaceInfo { Vid = 0x1234, Pid = 0x5678, UsagePage = 0xFF60, Usage = 0x0061, InputLength = 33, OutputLength = 33 });
                check("sonix 2001 whitelist matches 0C45:FEFE, 362D:D101, and F108 only",
                    sProto.Matches(sonixFefe) && sProto.Matches(wirelessLinkD101) && sProto.Matches(aulaF108) &&
                    !sProto.Matches(apple024f) && !sProto.Matches(unknownFf60));

                var chargingLow = new DeviceReading { Name = "charging low", Percent = 5, Charging = true };
                var dischargingMid = new DeviceReading { Name = "discharging mid", Percent = 40 };
                var dischargingHigh = new DeviceReading { Name = "discharging high", Percent = 80 };
                var priorityList = new List<DeviceReading> { chargingLow, dischargingHigh, dischargingMid };
                check("priority skips charging low battery", DevicePriority.Primary(priorityList).Name == "discharging mid");
                check("priority sort puts charging last", DevicePriority.Sort(priorityList)[2].Name == "charging low");
                var allCharging = new List<DeviceReading>
                {
                    new DeviceReading { Name = "a", Percent = 30, Charging = true },
                    new DeviceReading { Name = "b", Percent = 5, Charging = true }
                };
                check("priority falls back when all charging", DevicePriority.Primary(allCharging).Name == "b");

                var liveMouse = new DeviceReading { Name = "live mouse", Percent = 55 };
                var cachedHeadset = new DeviceReading { Name = "cached headset", Percent = 51, BatteryUnavailable = true, FromCache = true };
                var liveVsCached = new List<DeviceReading> { cachedHeadset, liveMouse };
                check("priority prefers live online device over lower cached standby device", DevicePriority.Primary(liveVsCached).Name == "live mouse");
                check("priority sort places cached standby after live charging",
                    DevicePriority.Sort(new List<DeviceReading> { cachedHeadset, chargingLow, liveMouse })[2].Name == "cached headset");
                check("priority falls back to cached device when all standby",
                    DevicePriority.Primary(new List<DeviceReading> { cachedHeadset }).Name == "cached headset");

                byte[] lamzu = new byte[9];
                lamzu[1] = 0xA1; lamzu[6] = 0x83; lamzu[7] = 1; lamzu[8] = 87;
                bool lamzuCharging;
                check("lamzu battery = 87% charging", LamzuProtocol.ParseBattery(lamzu, out lamzuCharging) == 87 && lamzuCharging);

                byte[] asus = new byte[12];
                asus[1] = 0x12; asus[2] = 0x07; asus[5] = 76; asus[10] = 1;
                bool asusCharging, asusFull;
                check("asus battery = 76% charging", AsusProtocol.ParseBattery(asus, out asusCharging, out asusFull) == 76 && asusCharging);

                byte[] hyperx = { 0x21, 0xBB, 0x0B, 55 };
                check("hyperx alpha battery = 55%", HyperXProtocol.ParseAlpha(hyperx) == 55);

                int flightPercent; bool flightCharging;
                byte[] flight = { 0x21, 0xFF, 0x05, 0x0E, 0x94 };
                check("hyperx flight battery = 25%", HyperXProtocol.ParseFlight(flight, out flightPercent, out flightCharging) && flightPercent == 25 && !flightCharging);
                byte[] flightChargingPacket = { 0x21, 0xFF, 0x05, 0x10, 0x14 };
                check("hyperx flight charging", HyperXProtocol.ParseFlight(flightChargingPacket, out flightPercent, out flightCharging) && flightCharging);

                int flight20Percent; bool flight20Charging, flight20Full;
                byte[] flight20 = { 0x21, 0xFF, 0x05, 0x0F, 0x50 };
                check("hyperx flight 20-byte gauge = 85%", HyperXProtocol.ParseFlight20(flight20, out flight20Percent, out flight20Charging, out flight20Full) && flight20Percent == 85);
                byte[] flight20Mid = { 0x21, 0xFF, 0x05, 0x0E, 0xCD };
                HyperXProtocol.ParseFlight20(flight20Mid, out flight20Percent, out flight20Charging, out flight20Full);
                check("hyperx flight 20-byte mid = 50%", flight20Percent == 50);
                byte[] flight20ChargingPacket = { 0x21, 0xFF, 0x05, 0x10, 0x05 };
                check("hyperx flight 20-byte charging", HyperXProtocol.ParseFlight20(flight20ChargingPacket, out flight20Percent, out flight20Charging, out flight20Full) && flight20Charging && flight20Percent == -1);

                check("known model name", L10n.DisplayName(0x373B, 0x1031, "USB Receiver") == "ATK F1 Ultimate");
                check("shared atk receiver does not guess model", L10n.DisplayName(0x373B, 0x11D9, "Wireless mouse 8k dongle-L") == "ATK 无线鼠标");
                check("x1 v2 product name", L10n.DisplayName(0x373B, 0x11D9, "ATK X1 V2 8K Dongle") == "ATK X1 V2");
                check("specific product name stays intact", L10n.DisplayName(0x373B, 0x11D9, "ATK A9 Ultimate 8K Dongle") == "ATK A9 Ultimate");
                check("headset kind by name", L10n.KindFromName("HyperX Cloud III Wireless") == DeviceKind.Headset);
                check("steelseries headset kind", L10n.KindFromName("SteelSeries Arctis Nova 7") == DeviceKind.Headset);
                check("corsair headset kind", L10n.KindFromName("Corsair HS80 RGB Wireless") == DeviceKind.Headset);
                check("xbox controller kind", L10n.KindFromName("Xbox Wireless Controller") == DeviceKind.Controller);
                check("generic name detection", L10n.IsGenericName("2.4G Wireless Receiver"));
                check("empty descriptor is safe", HidReportDescriptor.Parse(new byte[0]).Fields.Count == 0);
                check("garbage descriptor is safe", HidReportDescriptor.Parse(new byte[] { 0xFF, 0xFF, 0xFF, 0x00 }).Fields.Count == 0);
            }
            catch (Exception ex)
            {
                failed++;
                lines.Add("EXCEPTION  " + ex);
            }
            finally
            {
                L10n.SuppressCustomNamesForTest = false;
            }

            lines.Add("");
            lines.Add("RESULT  passed=" + passed + " failed=" + failed);
            try
            {
                string dir = Log.LogDirectory;
                if (string.IsNullOrEmpty(dir))
                {
                    string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    dir = string.IsNullOrEmpty(local)
                        ? Path.Combine(Path.GetTempPath(), Program.AppName, "logs")
                        : Path.Combine(local, Program.AppName, "logs");
                }
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, "selftest.log");
                File.WriteAllLines(path, lines, Encoding.UTF8);
            }
            catch { }
            return failed == 0;
        }

        private static void CheckExpandedProtocols(Action<string, bool> check)
        {
            // SteelSeries headsets & mice
            byte[] arctisReply = { 0x06, 0x18, 82, 0x01 };
            ProbeResult arctis = SteelSeriesProtocol.ParseHeadset(arctisReply, 0x1260);
            check("steelseries arctis 7 battery = 82%", arctis != null && arctis.Percent == 82 && !arctis.Charging && !arctis.Asleep);

            byte[] arctisOff = { 0x06, 0x18, 0, 0x00 };
            ProbeResult arctisSleep = SteelSeriesProtocol.ParseHeadset(arctisOff, 0x1260);
            check("steelseries arctis 7 off reports asleep", arctisSleep != null && arctisSleep.Asleep);

            byte[] novaReply = { 0x00, 0xB0, 0x03, 0x03, 0x02 };
            ProbeResult nova = SteelSeriesProtocol.ParseHeadset(novaReply, 0x2202);
            check("steelseries nova 7 coarse 3/4 = 75% charging", nova != null && nova.Percent == 75 && nova.Charging);

            byte[] novaPro = new byte[16];
            novaPro[6] = 6; novaPro[15] = 8;
            ProbeResult pro = SteelSeriesProtocol.ParseHeadset(novaPro, 0x12E0);
            check("steelseries nova pro 6/8 = 75%", pro != null && pro.Percent == 75 && !pro.Charging);

            byte[] aeroxReply = { 0x00, 0xD2, (byte)(0x80 | 15) }; // (15-1)*5 = 70%, charging
            ProbeResult aerox = SteelSeriesProtocol.ParseMouse(aeroxReply, false);
            check("steelseries aerox mouse = 70% charging", aerox != null && aerox.Percent == 70 && aerox.Charging);

            byte[] rivalReply = { 0x00, 0xAA, 64, 0x00, 0x00 };
            ProbeResult rival = SteelSeriesProtocol.ParseMouse(rivalReply, true);
            check("steelseries rival mouse = 64%", rival != null && rival.Percent == 64 && !rival.Charging);

            // Corsair headset & slipstream mouse
            byte[] hs80Reply = { 0x01, 0x00, 0x02, 0x00, 0xE8, 0x03 }; // 1000 -> 100%
            check("corsair headset reply = 1000 (100%)", CorsairProtocol.ParseReply(hs80Reply, false, 8) == 1000);
            byte[] slipstreamReply = { 0x00, 0x01, 0x02, 0x00, 0xEE, 0x02 }; // 750 -> 75%
            check("corsair slipstream mouse reply = 750 (75%)", CorsairProtocol.ParseReply(slipstreamReply, true, 9) == 750);

            // Razer BlackShark 2020 feature parsing
            byte[] bs2020 = new byte[16];
            bs2020[0] = 0xFF; bs2020[1] = 0x0A; bs2020[6] = 0xF1; bs2020[7] = 0x02; bs2020[8] = 0x05; bs2020[10] = 9; bs2020[11] = 68;
            bool bsChg, bsFull;
            check("razer blackshark 2020 = 68% charging", RazerHeadsetProtocol.ParseBlackShark2020(bs2020, out bsChg, out bsFull) == 68 && bsChg && !bsFull);

            // XInput controller battery
            int? xPct; string xNote;
            check("xinput nimh medium = 65%", XInputBattery.Interpret(3, 2, out xPct, out xNote) && xPct == 65);
            check("xinput rejects wired controller", !XInputBattery.Interpret(1, 3, out xPct, out xNote));
            check("xinput rejects disconnected controller", !XInputBattery.Interpret(0, 0, out xPct, out xNote));

            // BLE GATT battery parsing
            byte[] gattOk = { 1, 0, 0, 0, 88 };
            check("ble gatt battery = 88%", BluetoothGatt.ParseGattBatteryValue(gattOk, 5) == 88);
            byte[] gattBad = { 1, 0, 0, 0, 140 };
            check("ble gatt rejects >100%", !BluetoothGatt.ParseGattBatteryValue(gattBad, 5).HasValue);

            // Generic HID 0x85 Battery System scaling & unit exponent
            check("generic hid logical range scaling", GenericHidBatteryProtocol.ScaleToPercent(5, 0, 10) == 50);
            check("generic hid 0x85 capacity ratio with exponents", GenericHidBatteryProtocol.ComputeCapacityPercent(300, 0x0F, 40, 0x00) == 75);
        }

        private static void CheckNordicRecovery(Action<string, bool> check)
        {
            byte[] valid = new byte[17];
            valid[0] = 8; valid[1] = 4; valid[6] = 75;
            int sends = 0, reads = 0, pauses = 0;
            ProbeResult result = Nordic52Protocol.QueryBattery(alternate => { sends++; return true; },
                timeout => { reads++; return valid; }, () => pauses++);
            check("nordic succeeds without extra query", result != null && result.Percent == 75 && sends == 1 && pauses == 0);

            sends = reads = pauses = 0;
            bool alternateUsed = false;
            result = Nordic52Protocol.QueryBattery(alternate => { sends++; alternateUsed = alternate; return true; },
                timeout => { reads++; return reads == 1 ? null : valid; }, () => pauses++);
            check("nordic timeout recovers with one alternate retry", result != null && result.Percent == 75 && sends == 2 && pauses == 1 && alternateUsed);

            sends = reads = pauses = 0;
            result = Nordic52Protocol.QueryBattery(alternate => { sends++; return true; },
                timeout => { reads++; return reads == 1 ? new byte[] { 8, 3, 0 } : valid; }, () => pauses++);
            check("nordic skips unrelated report before valid reply", result != null && result.Percent == 75 && sends == 1 && reads == 2 && pauses == 0);

            sends = reads = pauses = 0;
            result = Nordic52Protocol.QueryBattery(alternate => { sends++; return true; },
                timeout => { reads++; return null; }, () => pauses++);
            check("nordic timeout retries are bounded", result == null && sends == 2 && reads == 2 && pauses == 1);

            sends = reads = 0;
            result = Nordic52Protocol.QueryBattery(alternate => { sends++; return false; },
                timeout => { reads++; return valid; }, () => { });
            check("nordic send failure does not wait for reply", result == null && sends == 2 && reads == 0);

            sends = reads = 0;
            result = Nordic52Protocol.QueryBattery(alternate => { sends++; return true; },
                timeout => { reads++; return new byte[] { 0 }; }, () => { });
            check("nordic unrelated report flood is bounded", result == null && sends == 2 && reads <= 64);

            ProbeResult unavailable = AtkProtocol.UnavailableResult();
            check("atk query failure is not marked asleep", unavailable.BatteryUnavailable && !unavailable.Asleep);

            // Nordic52 v1 CID/MID identity & voltage parsing
            byte[] idReq = Nordic52Protocol.BuildIdentityRequest();
            check("nordic52 identity request checksum = 0x3D", idReq.Length == 17 && idReq[0] == 0x08 && idReq[1] == 0x10 && idReq[16] == 0x3D);
            byte[] idReply = new byte[17];
            idReply[0] = 0x08; idReply[1] = 0x10; idReply[2] = 0x00; idReply[5] = 0x02; idReply[6] = 0x01; idReply[7] = 0x03;
            int idSum = 0; for (int i = 0; i < 16; i++) idSum += idReply[i];
            idReply[16] = (byte)((0x55 - (idSum & 0xFF)) & 0xFF);
            int cid, mid;
            check("nordic52 parses CID/MID 1,3 -> ATK A9 Ultimate",
                Nordic52Protocol.ParseIdentity(idReply, out cid, out mid) && cid == 1 && mid == 3 &&
                NordicModelCatalog.ResolveV1(cid, mid) == "ATK A9 Ultimate");
            byte[] x1V2Reply = new byte[17];
            x1V2Reply[0] = 0x08; x1V2Reply[1] = 0x10; x1V2Reply[5] = 0x03; x1V2Reply[6] = 0x01; x1V2Reply[7] = 0x0A; x1V2Reply[8] = 0x4A;
            int x1Sum = 0; for (int i = 0; i < 16; i++) x1Sum += x1V2Reply[i];
            x1V2Reply[16] = (byte)((0x55 - (x1Sum & 0xFF)) & 0xFF);
            check("nordic52 parses 3-byte CID/MID 1,10 -> ATK X1 V2",
                Nordic52Protocol.ParseIdentity(x1V2Reply, out cid, out mid) && cid == 1 && mid == 10 &&
                NordicModelCatalog.ResolveV1(cid, mid) == "ATK X1 V2");
            idReply[16] ^= 0xFF;
            check("nordic52 rejects bad CID/MID checksum", !Nordic52Protocol.ParseIdentity(idReply, out cid, out mid));

            byte[] voltReply = new byte[17];
            voltReply[0] = 0x08; voltReply[1] = 0x04; voltReply[6] = 62; voltReply[7] = 0; voltReply[8] = 0x0F; voltReply[9] = 0x14; // 3860 mV
            bool vWired; int? vMv;
            check("nordic52 extracts voltage mV",
                Nordic52Protocol.ParseBattery(voltReply, out vWired, out vMv) == 62 && vMv == 3860 && !vWired);

            // Nordic54 v2 CID/MID identity & voltage parsing
            byte[] v2IdReq = Nordic54Protocol.BuildIdentityRequest(1);
            check("nordic54 identity request frame", v2IdReq.Length == 64 && v2IdReq[0] == 0x08 && v2IdReq[2] == 0x72 && v2IdReq[6] == 0x4A && v2IdReq[1] == 0xCB);
            byte[] v2IdReply = new byte[64];
            v2IdReply[0] = 0x08; v2IdReply[1] = 0x72; v2IdReply[2] = 0x00; v2IdReply[5] = 0x4A; v2IdReply[6] = 0x06; v2IdReply[8] = 0x02; v2IdReply[9] = 0x08;
            check("nordic54 parses CID/MID 2,8 -> VXE R1 NK",
                Nordic54Protocol.ParseIdentity(v2IdReply, out cid, out mid) && cid == 2 && mid == 8 &&
                NordicModelCatalog.ResolveV2(cid, mid) == "VXE R1 NK");
            byte[] v2Bat = new byte[64];
            v2Bat[0] = 0x08; v2Bat[1] = 0x72; v2Bat[2] = 0x00; v2Bat[5] = 0x07; v2Bat[6] = 0x03; v2Bat[7] = 82; v2Bat[8] = 0xC6; v2Bat[9] = 0x0F; // 4038 mV LE
            bool v2Ans; int? v2Mv;
            check("nordic54 extracts little-endian voltage mV",
                Nordic54Protocol.ParseBattery(v2Bat, out v2Ans, out v2Mv) == 82 && v2Ans && v2Mv == 4038);
            check("v1 catalog maps ATK X1 Ultimate & VXE R1 Pro Max",
                NordicModelCatalog.ResolveV1(2, 46) == "ATK X1 Ultimate" && NordicModelCatalog.ResolveV1(2, 27) == "VXE R1 Pro Max");
            var group = new DeviceGroup { Key = "selftest-" + Guid.NewGuid().ToString("N"), Name = "ATK X1 V2", Kind = DeviceKind.Mouse };
            DeviceReading reading = Scanner.ToReading(group, unavailable);
            check("atk query failure keeps device card without previous battery", reading != null &&
                reading.BatteryUnavailable && !reading.Percent.HasValue && reading.State == ChargeState.Unknown);
            var fresh = new DeviceReading { Id = group.Key, Percent = 100, Full = true, Updated = DateTime.Now.AddMinutes(-2) };
            BatteryCache.Apply(fresh);
            BatteryCache.Apply(reading);
            check("unavailable battery retains timestamp but not stale full state", reading.Percent == 100 &&
                reading.Updated == fresh.Updated && reading.FromCache && !reading.Asleep && !reading.Full &&
                !reading.Charging && reading.State == ChargeState.Unknown);
        }

        private static void CheckChargeHistory(Action<string, bool> check)
        {
            string directory = Path.Combine(Path.GetTempPath(), "DeskVolt-charge-selftest-" + Guid.NewGuid().ToString("N"));
            string file = Path.Combine(directory, "charge-history.tsv");
            try
            {
                var store = new ChargeHistoryStore(file);
                var now = new DateTime(2026, 10, 25, 1, 0, 0, DateTimeKind.Utc);
                var mouse = new DeviceReading { Id = "test-mouse", Percent = 40, Charging = true };
                store.Observe(new[] { mouse }, now);
                store.Observe(new[] { mouse }, now.AddMinutes(10));
                check("charge start is not reset by refresh", store.Started(mouse.Id) == now);
                store = new ChargeHistoryStore(file);
                check("charge start survives restart", store.Started(mouse.Id) == now);
                mouse.BatteryUnavailable = true; mouse.Charging = false;
                store.Observe(new[] { mouse }, now.AddMinutes(15));
                check("unavailable battery does not cancel charging session", store.Started(mouse.Id) == now);
                mouse.Percent = 100; mouse.Full = true;
                store.Observe(new[] { mouse }, now.AddMinutes(20));
                check("unavailable battery cannot complete charging session", store.Records(mouse.Id).Count == 0);
                mouse.BatteryUnavailable = false;

                mouse.Percent = 100; mouse.Full = true; mouse.Charging = false; mouse.Asleep = true;
                store.Observe(new[] { mouse }, now.AddMinutes(30));
                check("sleeping battery cannot finish a charge", store.Records(mouse.Id).Count == 0);
                mouse.Asleep = false; mouse.FromCache = true;
                store.Observe(new[] { mouse }, now.AddMinutes(35));
                check("cached full battery cannot finish a charge", store.Records(mouse.Id).Count == 0);
                mouse.FromCache = false;
                store.Observe(new[] { mouse }, now.AddSeconds(-1));
                check("clock rollback cannot create negative charge duration", store.Records(mouse.Id).Count == 0);
                store.Observe(new[] { mouse }, now.AddMinutes(90));
                ChargeSession session = store.Records(mouse.Id).Single();
                check("charge completion records time and duration", session.StartedUtc == now &&
                    session.CompletedUtc == now.AddMinutes(90) && !store.Started(mouse.Id).HasValue);
                store.Observe(new[] { mouse }, now.AddMinutes(91));
                check("full battery refresh does not duplicate charge records", store.Records(mouse.Id).Count == 1);
                store = new ChargeHistoryStore(file);
                check("completed charge survives restart", store.Records(mouse.Id).Single().CompletedUtc == now.AddMinutes(90));

                var headset = new DeviceReading { Id = "test-headset", Percent = 100, Full = true };
                store.Observe(new[] { headset }, now);
                check("initial full battery does not invent charging time", store.Records(headset.Id).Count == 0);
                headset.Full = false; headset.Percent = 20; headset.Charging = true;
                store.Observe(new[] { headset }, now);
                headset.Disconnected = true; headset.Full = true;
                store.Observe(new[] { headset }, now.AddMinutes(5));
                check("disconnected device cannot complete charge", store.Records(headset.Id).Count == 0);
                headset.Disconnected = false; headset.Full = false; headset.Charging = false;
                store.Observe(new[] { headset }, now.AddMinutes(10));
                check("unplugging below full cancels incomplete charge", !store.Started(headset.Id).HasValue && store.Records(headset.Id).Count == 0);
                headset.Charging = true;
                store.Observe(new[] { headset }, now.AddHours(2));
                headset.Percent = 100; headset.Charging = false;
                store.Observe(new[] { headset }, now.AddHours(3));
                check("100 percent completes restarted session independently", store.Records(headset.Id).Single().StartedUtc == now.AddHours(2) && store.Records(mouse.Id).Count == 1);
                check("charge duration format", ChargeHistory.Duration(TimeSpan.FromMinutes(90)) == "1 小时 30 分钟");
                File.AppendAllText(file, "\nC\tbroken\t-1\t0\nC\tbroken\t9223372036854775807\t0\n");
                store = new ChargeHistoryStore(file);
                check("invalid charge records do not erase valid history", store.Records(headset.Id).Count == 1 && store.Records("broken").Count == 0);
            }
            finally
            {
                if (File.Exists(file)) File.Delete(file);
                if (File.Exists(file + ".tmp")) File.Delete(file + ".tmp");
                if (Directory.Exists(directory)) Directory.Delete(directory);
            }
        }

        private static void CheckBatteryUsage(Action<string, bool> check)
        {
            string directory = Path.Combine(Path.GetTempPath(), "DeskVolt-usage-selftest-" + Guid.NewGuid().ToString("N"));
            string file = Path.Combine(directory, "battery-usage.tsv");
            try
            {
                var store = new BatteryUsageStore(file);
                var now = new DateTime(2026, 11, 26, 1, 0, 0, DateTimeKind.Utc);
                var mouse = new DeviceReading { Id = "usage-mouse", Name = "ATK X1 V2", Kind = DeviceKind.Mouse, Percent = 80 };

                UsageEstimate baseline = store.Estimate(mouse);
                check("usage provides realistic cold-start baseline immediately",
                    baseline != null && baseline.IsBaseline && Math.Abs(baseline.Remaining.TotalHours - 28.8) < 0.2);

                store.Observe(new[] { mouse }, now);
                for (int step = 1; step <= 9; step++)
                {
                    if (step == 3) mouse.Percent = 79;
                    else if (step == 6) mouse.Percent = 78;
                    else if (step == 9) mouse.Percent = 77;
                    store.Observe(new[] { mouse }, now.AddMinutes(step * 5));
                }
                UsageEstimate est = store.Estimate(mouse);
                check("usage learns discharge rate after valid segment",
                    store.SampleCount(mouse.Id) == 1 && est != null && !est.IsBaseline &&
                    Math.Abs(est.RatePctPerHour - 4.0) < 0.05 && Math.Abs(est.Remaining.TotalHours - 19.25) < 0.25);

                // Brief wireless sleep pause should preserve active segment without counting sleep time
                var sleepy = new DeviceReading { Id = "usage-sleepy", Name = "ATK X1 V2", Kind = DeviceKind.Mouse, Percent = 50 };
                store.Observe(new[] { sleepy }, now);
                store.Observe(new[] { new DeviceReading { Id = sleepy.Id, Kind = DeviceKind.Mouse, Percent = 49 } }, now.AddMinutes(10));
                store.Observe(new[] { new DeviceReading { Id = sleepy.Id, Kind = DeviceKind.Mouse, BatteryUnavailable = true } }, now.AddMinutes(12));
                store.Observe(new[] { new DeviceReading { Id = sleepy.Id, Kind = DeviceKind.Mouse, BatteryUnavailable = true } }, now.AddMinutes(22));
                store.Observe(new[] { new DeviceReading { Id = sleepy.Id, Kind = DeviceKind.Mouse, Percent = 49 } }, now.AddMinutes(24));
                store.Observe(new[] { new DeviceReading { Id = sleepy.Id, Kind = DeviceKind.Mouse, Percent = 48 } }, now.AddMinutes(34));
                store.Observe(new[] { new DeviceReading { Id = sleepy.Id, Kind = DeviceKind.Mouse, Percent = 47 } }, now.AddMinutes(44));
                UsageEstimate sleepyEst = store.Estimate(new DeviceReading { Id = sleepy.Id, Kind = DeviceKind.Mouse, Percent = 47 });
                check("usage pauses across brief mouse sleep without counting sleep duration",
                    store.SampleCount(sleepy.Id) == 1 && sleepyEst != null && Math.Abs(sleepyEst.RatePctPerHour - 6.0) < 0.15);

                // Coarse 5%-stepped device must not explode from a short first-edge drop; edge-to-edge measures accurately
                var coarse = new DeviceReading { Id = "usage-coarse", Name = "ATK X1 V2", Kind = DeviceKind.Mouse, Percent = 35 };
                store.Observe(new[] { coarse }, now);
                coarse.Percent = 30;
                store.Observe(new[] { coarse }, now.AddMinutes(6));
                check("usage rejects short first-edge quantization spike on 5% step", store.SampleCount(coarse.Id) == 0);
                for (int m = 12; m <= 30; m += 6) store.Observe(new[] { coarse }, now.AddMinutes(m));
                coarse.Percent = 25;
                store.Observe(new[] { coarse }, now.AddMinutes(36));
                UsageEstimate coarseEst = store.Estimate(coarse);
                check("usage measures unbiased edge-to-edge rate on 5% step device",
                    store.SampleCount(coarse.Id) == 1 && coarseEst != null && Math.Abs(coarseEst.RatePctPerHour - 10.0) < 0.15);

                // Active segment survives restart and finishes learning cleanly
                var persisted = new DeviceReading { Id = "usage-persist", Kind = DeviceKind.Mouse, Percent = 60 };
                store.Observe(new[] { persisted }, now);
                persisted.Percent = 59;
                store.Observe(new[] { persisted }, now.AddMinutes(10));
                File.AppendAllText(file, "\nM\tbad\tNaN\t1\t1\t1\t1\nM\tbad2\t999\t1\t1\t1\t1\n");
                store = new BatteryUsageStore(file);
                persisted.Percent = 58;
                store.Observe(new[] { persisted }, now.AddMinutes(20));
                persisted.Percent = 57;
                store.Observe(new[] { persisted }, now.AddMinutes(30));
                UsageEstimate persistedEst = store.Estimate(persisted);
                UsageEstimate reloaded = store.Estimate(mouse);
                check("usage model and active segment survive restart and ignore corrupt rows",
                    reloaded != null && Math.Abs(reloaded.RatePctPerHour - 4.0) < 0.05 &&
                    store.SampleCount("bad") == 0 && store.SampleCount("bad2") == 0 &&
                    store.SampleCount(persisted.Id) == 1 && persistedEst != null && Math.Abs(persistedEst.RatePctPerHour - 6.0) < 0.15);

                var gapMouse = new DeviceReading { Id = "usage-gap", Percent = 90 };
                store.Observe(new[] { gapMouse }, now);
                gapMouse.Percent = 85;
                store.Observe(new[] { gapMouse }, now.AddHours(2));
                check("usage breaks segment across long idle gap", store.SampleCount(gapMouse.Id) == 0);

                var chargingMouse = new DeviceReading { Id = mouse.Id, Percent = 50, Charging = true };
                check("usage hides estimate while charging", store.Estimate(chargingMouse) == null);
                var asleepMouse = new DeviceReading { Id = mouse.Id, Percent = 50, Asleep = true };
                check("usage hides estimate while asleep", store.Estimate(asleepMouse) == null);

                var headset = new DeviceReading { Id = "usage-headset", Percent = 60 };
                store.Observe(new[] { headset }, now);
                for (int step = 1; step <= 11; step++) store.Observe(new[] { headset }, now.AddMinutes(step * 5));
                headset.Percent = 55;
                store.Observe(new[] { headset }, now.AddMinutes(60));
                UsageEstimate headsetEst = store.Estimate(headset);
                check("usage handles 5 percent stepped devices",
                    store.SampleCount(headset.Id) == 1 && headsetEst != null &&
                    Math.Abs(headsetEst.RatePctPerHour - 5.0) < 0.05 && Math.Abs(headsetEst.Remaining.TotalHours - 11.0) < 0.2);

                var rollback = new DeviceReading { Id = "usage-rollback", Percent = 70 };
                store.Observe(new[] { rollback }, now);
                rollback.Percent = 60;
                store.Observe(new[] { rollback }, now.AddMinutes(-5));
                check("usage ignores clock rollback", store.SampleCount(rollback.Id) == 0);

                check("usage format minutes", BatteryUsage.FormatRemaining(TimeSpan.FromMinutes(42)) == "42 分钟");
                check("usage format hours and minutes", BatteryUsage.FormatRemaining(TimeSpan.FromMinutes(155)) == "2 小时 35 分");
                check("usage format multi-hour", BatteryUsage.FormatRemaining(TimeSpan.FromHours(30.4)) == "30 小时");
                check("usage format days", BatteryUsage.FormatRemaining(TimeSpan.FromHours(84)) == "3.5 天");
                check("usage format exact days", BatteryUsage.FormatRemaining(TimeSpan.FromHours(96)) == "4 天");
            }
            finally
            {
                if (File.Exists(file)) File.Delete(file);
                if (File.Exists(file + ".tmp")) File.Delete(file + ".tmp");
                if (Directory.Exists(directory)) Directory.Delete(directory);
            }

            CheckTaskbarLayout(check);
        }

        private static void CheckTaskbarLayout(Action<string, bool> check)
        {
            var win11Centered = new TaskbarSnapshot
            {
                Found = true, Visible = true, Centered = true,
                Left = 0, Top = 1032, Right = 1920, Bottom = 1080,
                StartLeft = 640, TrayLeft = 1700, RightBound = 1700
            };
            TaskbarPlacement p1 = TaskbarLayout.Plan(win11Centered, 310);
            check("win11 centered taskbar docks on left", p1.CanShow && p1.ScreenX == 8 && p1.StatusText == "已显示：任务栏左侧");

            var win11Overflow = new TaskbarSnapshot
            {
                Found = true, Visible = true, Centered = true,
                Left = 0, Top = 1032, Right = 1920, Bottom = 1080,
                StartLeft = 220, TrayLeft = 1700, RightBound = 1700
            };
            TaskbarPlacement p2 = TaskbarLayout.Plan(win11Overflow, 310);
            check("win11 centered falls back to right when left is full", p2.CanShow && p2.ScreenX == 1382 && p2.StatusText == "已显示：任务栏右侧");

            var win10 = new TaskbarSnapshot
            {
                Found = true, Visible = true, Centered = false,
                Left = 0, Top = 1040, Right = 1920, Bottom = 1080,
                StartLeft = 0, TrayLeft = 1680, RightBound = 1540
            };
            TaskbarPlacement p3 = TaskbarLayout.Plan(win10, 310);
            check("win10 horizontal taskbar docks right next to tray/weather", p3.CanShow && p3.ScreenX == 1222 && p3.StatusText == "已显示：任务栏右侧");

            var win11Left = new TaskbarSnapshot
            {
                Found = true, Visible = true, Centered = false,
                Left = 0, Top = 1032, Right = 1920, Bottom = 1080,
                StartLeft = 0, TrayLeft = 1700, RightBound = 1700
            };
            TaskbarPlacement p4 = TaskbarLayout.Plan(win11Left, 310);
            check("win11 left-aligned taskbar docks on right", p4.CanShow && p4.ScreenX == 1382 && p4.StatusText == "已显示：任务栏右侧");

            var vertical = new TaskbarSnapshot
            {
                Found = true, Visible = true, Centered = false,
                Left = 0, Top = 0, Right = 62, Bottom = 1080,
                StartLeft = 0, TrayLeft = 0, RightBound = 62
            };
            TaskbarPlacement p5 = TaskbarLayout.Plan(vertical, 310);
            check("vertical win10 taskbar hides widget cleanly", !p5.CanShow && p5.HideReason == "竖向任务栏，已隐藏");

            var narrow = new TaskbarSnapshot
            {
                Found = true, Visible = true, Centered = false,
                Left = 0, Top = 728, Right = 1024, Bottom = 768,
                StartLeft = 0, TrayLeft = 760, RightBound = 760
            };
            TaskbarPlacement p6 = TaskbarLayout.Plan(narrow, 310);
            check("narrow left-aligned taskbar hides when right space insufficient", !p6.CanShow && p6.HideReason == "右侧空间不足");

            // Taskbar position preference (Auto / Left / Right)
            var win11CenteredPref = new TaskbarSnapshot
            {
                Found = true, Visible = true, Centered = true,
                Left = 0, Top = 1032, Right = 1920, Bottom = 1080,
                StartLeft = 680, TrayLeft = 1700, RightBound = 1700
            };
            TaskbarPlacement pRight = TaskbarLayout.Plan(win11CenteredPref, 310, TaskbarLayout.PositionRight);
            check("win11 centered docks right when user chooses right", pRight.CanShow && pRight.ScreenX == 1382 && pRight.StatusText == "已显示：任务栏右侧");
            TaskbarPlacement pLeft = TaskbarLayout.Plan(win11CenteredPref, 310, TaskbarLayout.PositionLeft);
            check("win11 centered docks left when user chooses left", pLeft.CanShow && pLeft.ScreenX == 8 && pLeft.StatusText == "已显示：任务栏左侧");

            var win11RightFull = new TaskbarSnapshot
            {
                Found = true, Visible = true, Centered = true,
                Left = 0, Top = 1032, Right = 1920, Bottom = 1080,
                StartLeft = 680, TrayLeft = 1700, RightBound = 1200
            };
            TaskbarPlacement pRightFallback = TaskbarLayout.Plan(win11RightFull, 310, TaskbarLayout.PositionRight);
            check("win11 centered falls back to left when right is full", pRightFallback.CanShow && pRightFallback.ScreenX == 8 && pRightFallback.StatusText == "已显示：任务栏左侧");

            TaskbarPlacement pLeftFallback = TaskbarLayout.Plan(win10, 310, TaskbarLayout.PositionLeft);
            check("win10 left-aligned safely falls back to right when user chooses left", pLeftFallback.CanShow && pLeftFallback.ScreenX == 1222 && pLeftFallback.StatusText == "已显示：任务栏右侧");

            // Generic taskbar name shortening
            check("taskbar short name keeps short model intact", TaskbarWidgetController.ShortTaskbarName("ATK X1 V2") == "ATK X1 V2");
            check("taskbar short name trims trailing 2.4 and brand for long Razer headset", TaskbarWidgetController.ShortTaskbarName("Razer BlackShark V2 Pro 2.4") == "BlackShark V2 Pro");
            check("taskbar short name trims Wireless and brand for SteelSeries headset", TaskbarWidgetController.ShortTaskbarName("SteelSeries Arctis Nova Pro Wireless") == "Arctis Nova Pro");
            check("taskbar short name trims Wireless while preserving short brand", TaskbarWidgetController.ShortTaskbarName("HyperX Cloud Alpha Wireless") == "HyperX Cloud Alpha");
            check("taskbar short name trims trailing RGB Wireless for Corsair", TaskbarWidgetController.ShortTaskbarName("Corsair Virtuoso RGB Wireless") == "Corsair Virtuoso");
            check("taskbar short name trims brand prefix for long Razer mouse", TaskbarWidgetController.ShortTaskbarName("Razer DeathAdder V3 Pro") == "DeathAdder V3 Pro");

            // Per-device taskbar visibility filtering (mice, headsets, keyboards)
            var tbMouseMain = new DeviceReading { Id = "selftest:mouse-main", Name = "ATK X1 V2", Kind = DeviceKind.Mouse, Percent = 76 };
            var tbMouseSpare = new DeviceReading { Id = "selftest:mouse-spare", Name = "Razer Viper V3 Pro", Kind = DeviceKind.Mouse, Percent = 52 };
            var tbHeadset = new DeviceReading { Id = "selftest:headset", Name = "Razer BlackShark V2 Pro 2.4", Kind = DeviceKind.Headset, Percent = 34 };
            var tbKeyboard = new DeviceReading { Id = "selftest:keyboard", Name = "ASUS ROG Falchion", Kind = DeviceKind.Keyboard, Percent = 85 };
            var tbAll = new List<DeviceReading> { tbMouseMain, tbMouseSpare, tbHeadset, tbKeyboard };

            try
            {
                check("taskbar visibility shows all online devices by default",
                    TaskbarVisibility.Filter(tbAll).Count == 4 && TaskbarVisibility.HasOnlineCandidates(tbAll));

                TaskbarVisibility.SetHidden(tbMouseSpare.Id, true, false);
                List<DeviceReading> filtered1 = TaskbarVisibility.Filter(tbAll);
                check("hiding spare mouse keeps main mouse, headset, and keyboard",
                    filtered1.Count == 3 && !filtered1.Any(r => r.Id == tbMouseSpare.Id) && filtered1.Any(r => r.Id == tbMouseMain.Id));

                TaskbarVisibility.SetHidden(tbHeadset.Id, true, false);
                TaskbarVisibility.SetHidden(tbKeyboard.Id, true, false);
                List<DeviceReading> filtered2 = TaskbarVisibility.Filter(tbAll);
                check("headset and keyboard can also be hidden independently",
                    filtered2.Count == 1 && filtered2[0].Id == tbMouseMain.Id);

                TaskbarVisibility.SetHidden(tbMouseMain.Id, true, false);
                check("hiding all online devices empties taskbar while preserving candidate detection",
                    TaskbarVisibility.Filter(tbAll).Count == 0 && TaskbarVisibility.HasOnlineCandidates(tbAll));

                TaskbarVisibility.SetHidden(tbMouseMain.Id, false, false);
                TaskbarVisibility.SetHidden(tbHeadset.Id, false, false);
                check("unhiding devices restores them to taskbar list",
                    TaskbarVisibility.Filter(tbAll).Count == 2);
            }
            finally
            {
                TaskbarVisibility.SetHidden(tbMouseMain.Id, false, false);
                TaskbarVisibility.SetHidden(tbMouseSpare.Id, false, false);
                TaskbarVisibility.SetHidden(tbHeadset.Id, false, false);
                TaskbarVisibility.SetHidden(tbKeyboard.Id, false, false);
            }

            // Taskbar ring arc geometry & memory-safe frozen geometries
            System.Windows.Media.Geometry ring0 = TaskbarWidgetController.BuildRingArcGeometry(20.0, 2.2, 0);
            System.Windows.Media.Geometry ring30 = TaskbarWidgetController.BuildRingArcGeometry(20.0, 2.2, 30);
            System.Windows.Media.Geometry ring80 = TaskbarWidgetController.BuildRingArcGeometry(20.0, 2.2, 80);
            System.Windows.Media.Geometry ring100 = TaskbarWidgetController.BuildRingArcGeometry(20.0, 2.2, 100);
            check("ring arc returns null for zero percent", ring0 == null);
            check("ring arc builds frozen partial stream geometry for 30 percent",
                ring30 is System.Windows.Media.StreamGeometry && ring30.IsFrozen && !ring30.Bounds.IsEmpty);
            check("ring arc builds frozen wider large arc for 80 percent",
                ring80 is System.Windows.Media.StreamGeometry && ring80.IsFrozen && ring80.Bounds.Width > ring30.Bounds.Width);
            check("ring arc builds frozen closed circle for 100 percent",
                ring100 is System.Windows.Media.EllipseGeometry && ring100.IsFrozen);

            // Surface-aware state color adaptation (dark vs light taskbar readability)
            var brightAmber = System.Windows.Media.Color.FromRgb(0xFB, 0xBF, 0x24);
            var darkBlue = System.Windows.Media.Color.FromRgb(0x1D, 0x4E, 0xD8);
            System.Windows.Media.Color darkSurfaceAmber = TaskbarWidgetController.AdaptColorForSurface(brightAmber, false);
            System.Windows.Media.Color lightSurfaceAmber = TaskbarWidgetController.AdaptColorForSurface(brightAmber, true);
            System.Windows.Media.Color lightSurfaceDarkBlue = TaskbarWidgetController.AdaptColorForSurface(darkBlue, true);
            double lightAmberLum = (0.299 * lightSurfaceAmber.R + 0.587 * lightSurfaceAmber.G + 0.114 * lightSurfaceAmber.B) / 255.0;
            check("surface color adaptation preserves original color on dark surface", darkSurfaceAmber == brightAmber);
            check("surface color adaptation darkens bright amber on light surface",
                lightSurfaceAmber != brightAmber && lightAmberLum < 0.50);
            check("surface color adaptation keeps already-dark custom colors intact on light surface",
                lightSurfaceDarkBlue == darkBlue);

            // Taskbar background setting migration (HighContrast / Theme / Transparent)
            check("background setting migrates legacy TaskbarHighContrast when TaskbarBackground absent",
                TaskbarLayout.ResolveBackgroundSetting(null, 1) == TaskbarLayout.BackgroundHighContrast &&
                TaskbarLayout.ResolveBackgroundSetting(null, 0) == TaskbarLayout.BackgroundTheme &&
                TaskbarLayout.ResolveBackgroundSetting(null, null) == TaskbarLayout.BackgroundHighContrast);
            check("background setting prefers explicit TaskbarBackground over legacy flag",
                TaskbarLayout.ResolveBackgroundSetting(TaskbarLayout.BackgroundTransparent, 1) == TaskbarLayout.BackgroundTransparent &&
                TaskbarLayout.ResolveBackgroundSetting(TaskbarLayout.BackgroundTheme, 1) == TaskbarLayout.BackgroundTheme);

            // Native OVERLAPPED struct size matches Win32 layout (x64=32, x86=20)
            int expectedOvSize = IntPtr.Size == 8 ? 32 : 20;
            check("native OVERLAPPED struct size matches platform ABI",
                System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.Overlapped)) == expectedOvSize);

            // Bluetooth GATT flags and live-first / cache-fallback policy
            check("bluetooth gatt flags match Windows bthledef.h (0x04 device, 0x08 cache)",
                BluetoothGatt.BluetoothGattFlagForceReadFromDevice == 0x00000004 &&
                BluetoothGatt.BluetoothGattFlagForceReadFromCache == 0x00000008);

            bool gattFromCache;
            bool cacheCalled = false;
            int? gattLive = BluetoothGatt.ResolveGattRead(() => 82, () => { cacheCalled = true; return 50; }, true, true, out gattFromCache);
            check("bluetooth gatt live 0x04 read succeeds without touching cache",
                gattLive == 82 && !gattFromCache && !cacheCalled);

            int? gattFallback = BluetoothGatt.ResolveGattRead(() => null, () => 75, true, true, out gattFromCache);
            check("bluetooth gatt falls back to 0x08 cache and marks FromCache after live failure",
                gattFallback == 75 && gattFromCache);

            bool deviceCalled = false;
            int? gattThrottledFresh = BluetoothGatt.ResolveGattRead(() => { deviceCalled = true; return 90; }, () => 71, false, true, out gattFromCache);
            check("bluetooth gatt keeps live state during background throttle after recent live success",
                gattThrottledFresh == 71 && !gattFromCache && !deviceCalled);

            int? gattBackoffStale = BluetoothGatt.ResolveGattRead(() => { deviceCalled = true; return 90; }, () => 71, false, false, out gattFromCache);
            check("bluetooth gatt marks FromCache during failure backoff",
                gattBackoffStale == 71 && gattFromCache && !deviceCalled);

            DateTime gattNow = new DateTime(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc);
            check("bluetooth gatt live read policy forces on manual refresh and throttles background",
                BluetoothGatt.ShouldAttemptLiveRead(true, gattNow.AddSeconds(-5), true, gattNow) &&
                BluetoothGatt.ShouldAttemptLiveRead(false, null, false, gattNow) &&
                !BluetoothGatt.ShouldAttemptLiveRead(false, gattNow.AddMinutes(-1), true, gattNow) &&
                BluetoothGatt.ShouldAttemptLiveRead(false, gattNow.AddMinutes(-6), true, gattNow) &&
                !BluetoothGatt.ShouldAttemptLiveRead(false, gattNow.AddMinutes(-1), false, gattNow) &&
                BluetoothGatt.ShouldAttemptLiveRead(false, gattNow.AddMinutes(-4), false, gattNow));

            // BatteryCache does not let FromCache readings overwrite real cached samples or timestamps
            string btCacheId = "selftest-bt-cache-" + Guid.NewGuid().ToString("N");
            DateTime realSampleTime = new DateTime(2026, 12, 9, 9, 30, 0, DateTimeKind.Local);
            var btLiveReading = new DeviceReading { Id = btCacheId, Percent = 88, Updated = realSampleTime };
            BatteryCache.Apply(btLiveReading);
            var btCachedReading = new DeviceReading { Id = btCacheId, Percent = 88, FromCache = true, Updated = realSampleTime.AddHours(2) };
            BatteryCache.Apply(btCachedReading);
            check("battery cache preserves real sample timestamp for FromCache readings",
                btCachedReading.FromCache && btCachedReading.Updated == realSampleTime);

            string btFreshCacheId = "selftest-bt-fresh-cache-" + Guid.NewGuid().ToString("N");
            var btOnlyCache = new DeviceReading { Id = btFreshCacheId, Percent = 64, FromCache = true, Updated = realSampleTime };
            BatteryCache.Apply(btOnlyCache);
            var btLaterAsleep = new DeviceReading { Id = btFreshCacheId, Asleep = true };
            BatteryCache.Apply(btLaterAsleep);
            check("battery cache ignores unseen FromCache reading instead of persisting stale cache",
                !btLaterAsleep.Percent.HasValue);

            // AtomicFile write/replace/cleanup tests
            string atomicDir = Path.Combine(Path.GetTempPath(), "DeskVolt-AtomicTest-" + Guid.NewGuid().ToString("N"));
            try
            {
                string target = Path.Combine(atomicDir, "state.tsv");
                AtomicFile.WriteAllLines(target, new string[] { "line-1", "line-2" }, Encoding.UTF8);
                string[] firstRead = File.ReadAllLines(target, Encoding.UTF8);
                check("atomic file creates new file cleanly with no leftover tmp files",
                    firstRead.Length == 2 && firstRead[0] == "line-1" &&
                    Directory.GetFiles(atomicDir, "*.tmp").Length == 0);

                AtomicFile.WriteAllLines(target, new string[] { "v2-only" }, Encoding.UTF8);
                string[] secondRead = File.ReadAllLines(target, Encoding.UTF8);
                check("atomic file replaces existing file cleanly with no leftover tmp files",
                    secondRead.Length == 1 && secondRead[0] == "v2-only" &&
                    Directory.GetFiles(atomicDir, "*.tmp").Length == 0);

                bool lockedThrew = false;
                using (var blocker = new FileStream(target, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    try { AtomicFile.WriteAllLines(target, new string[] { "should-fail" }, Encoding.UTF8); }
                    catch (IOException) { lockedThrew = true; }
                    catch (UnauthorizedAccessException) { lockedThrew = true; }
                }
                string[] afterLocked = File.ReadAllLines(target, Encoding.UTF8);
                check("atomic file preserves original file and cleans tmp when target is locked",
                    lockedThrew && afterLocked.Length == 1 && afterLocked[0] == "v2-only" &&
                    Directory.GetFiles(atomicDir, "*.tmp").Length == 0);
            }
            finally
            {
                try { if (Directory.Exists(atomicDir)) Directory.Delete(atomicDir, true); }
                catch { }
            }

            // Auto-start command line, path matching, StartupApproved parsing, and silent-launch fallback
            string chineseExe = @"E:\反重力项目\My Tools\DeskVolt.exe";
            string builtCmd = StartupManager.BuildCommandLine(chineseExe);
            check("startup manager builds quoted command line with --autostart",
                builtCmd == "\"E:\\反重力项目\\My Tools\\DeskVolt.exe\" --autostart" &&
                StartupManager.BuildCommandLine("   ") == "");

            check("startup manager extracts executable path from quoted and unquoted command lines",
                StartupManager.ExtractExecutablePath(builtCmd) == chineseExe &&
                StartupManager.ExtractExecutablePath("\"C:\\DeskVolt\\DeskVolt.exe\"") == @"C:\DeskVolt\DeskVolt.exe" &&
                StartupManager.ExtractExecutablePath(@"C:\Program Files\DeskVolt\DeskVolt.exe --autostart") == @"C:\Program Files\DeskVolt\DeskVolt.exe" &&
                StartupManager.ExtractExecutablePath(@"C:\DeskVolt\DeskVolt.exe") == @"C:\DeskVolt\DeskVolt.exe" &&
                StartupManager.ExtractExecutablePath("\"C:\\Broken\\DeskVolt.exe") == "");

            check("startup manager matches normalized paths case-insensitively and rejects different dirs",
                StartupManager.IsPathMatch(builtCmd, @"e:\反重力项目\My Tools\sub\..\DeskVolt.exe") &&
                !StartupManager.IsPathMatch(builtCmd, @"E:\OtherDir\DeskVolt.exe") &&
                !StartupManager.IsPathMatch("", chineseExe));

            check("startup manager parses Windows StartupApproved disabled flag correctly",
                !StartupManager.IsApprovedDisabled(null) &&
                !StartupManager.IsApprovedDisabled(new byte[0]) &&
                !StartupManager.IsApprovedDisabled(new byte[] { 0x02, 0x00, 0x00, 0x00 }) &&
                !StartupManager.IsApprovedDisabled(new byte[] { 0x06, 0x00, 0x00, 0x00 }) &&
                StartupManager.IsApprovedDisabled(new byte[] { 0x03, 0x00, 0x00, 0x00 }) &&
                StartupManager.IsApprovedDisabled(new byte[] { 0x01, 0x00, 0x00, 0x00 }));

            string[] mixedArgs = new string[] { "--dark", "--AUTOSTART", "--minimized", "--demo" };
            string[] strippedArgs = StartupManager.StripAutoStartFlags(mixedArgs);
            check("startup manager detects and strips autostart/minimized flags",
                StartupManager.HasAutoStartFlag(new string[] { "--autostart" }) &&
                StartupManager.HasAutoStartFlag(new string[] { "--MINIMIZED" }) &&
                !StartupManager.HasAutoStartFlag(new string[] { "--dark" }) &&
                strippedArgs.Length == 2 && strippedArgs[0] == "--dark" && strippedArgs[1] == "--demo");

            check("silent launch only hides window when requested, non-demo, non-low-integrity, and tray available",
                UiController.ShouldStartHidden(true, false, false, true, true) &&
                !UiController.ShouldStartHidden(false, false, false, true, true) &&
                !UiController.ShouldStartHidden(true, true, false, true, true) &&
                !UiController.ShouldStartHidden(true, false, true, true, true) &&
                !UiController.ShouldStartHidden(true, false, false, false, true) &&
                !UiController.ShouldStartHidden(true, false, false, true, false));

            check("auto-start status hints cover enabled, tray-off, other-path, system-disabled, and low-integrity",
                UiController.BuildAutoStartHint(AutoStartStatus.Enabled, true, false, false).Contains("静默") &&
                UiController.BuildAutoStartHint(AutoStartStatus.Enabled, false, false, false).Contains("主窗口") &&
                UiController.BuildAutoStartHint(AutoStartStatus.OtherPath, true, false, false).Contains("其他位置") &&
                UiController.BuildAutoStartHint(AutoStartStatus.DisabledBySystem, true, false, false).Contains("禁用") &&
                UiController.BuildAutoStartHint(AutoStartStatus.Disabled, true, true, false).Contains("低权限"));
        }
    }
}
