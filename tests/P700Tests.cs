// Checks src/P700Protocol.cs against commands recorded from SimPro. Run with test.ps1, needs no SimHub or pedals.
using System;
using System.Collections.Generic;
using System.Linq;
using NeoXOverBase;

static class P700Tests
{
    static int failed;

    static void Check(string name, bool ok) { Console.WriteLine((ok ? "ok    " : "FAIL  ") + name); if (!ok) failed++; }
    static string Hex(byte[] b) { return b == null ? "null" : BitConverter.ToString(b).Replace("-", "").ToLowerInvariant(); }
    static bool Is(byte[] report, string recorded) { return report != null && report.Length == 64 && Hex(report) == recorded.Replace(" ", "").PadRight(128, '0'); }
    static byte[] Bytes(string hex) { hex = hex.Replace(" ", ""); return Enumerable.Range(0, hex.Length / 2).Select(i => Convert.ToByte(hex.Substring(2 * i, 2), 16)).ToArray(); }

    static int Main()
    {
        // recorded from SimPro 3.2.7 with an Alpha EVO
        Check("start motor 2, 54 %, 24 Hz", Is(P700Protocol.Start(4, 1, 54, 24, 6000), "801e89040203000f0101 08011a0b 0802 1036 1818 20f02e 3004"));
        Check("start motor 2, 50 %, 35 Hz", Is(P700Protocol.Start(4, 1, 50, 35, 6000), "801e89040203000f0101 08011a0b 0802 1032 1823 20f02e 3004"));
        Check("start motor 3, 74 %, 35 Hz", Is(P700Protocol.Start(4, 2, 74, 35, 6000), "801e89040203000f0101 08011a0b 0803 104a 1823 20f02e 3004"));
        Check("start motor 3, 51 %, 50 Hz", Is(P700Protocol.Start(4, 2, 51, 50, 6000), "801e89040203000f0101 08011a0b 0803 1033 1832 20f02e 3004"));
        Check("stop motor 2", Is(P700Protocol.Stop(4, 1), "801e8904020300080101 08011a04 0802 3004"));
        Check("stop motor 3", Is(P700Protocol.Stop(4, 2), "801e8904020300080101 08011a04 0803 3004"));
        Check("limits strength and frequency", Hex(P700Protocol.Start(4, 1, 250, 90, 1000)) == Hex(P700Protocol.Start(4, 1, 100, 50, 1000)));

        byte[] pedals = Bytes("021f88000106 0509 7036 1001"), wheel = Bytes("021f88000105 0508 7036 1001");
        Check("recognises the P700 heartbeat", P700Protocol.IsPedalHeartbeat(pedals, pedals.Length));
        Check("ignores the GT Neo heartbeat", !P700Protocol.IsPedalHeartbeat(wheel, wheel.Length));
        Check("ignores short reports", !P700Protocol.IsPedalHeartbeat(pedals, 5));

        // layout as recorded, with a made-up chip and device id
        string chip = "1210 08d4c3b2a104 10 cd91a2b3c4d5e68716".Replace(" ", "");
        string rest = "18c18204 2004 30 80809818 38 8182838405 40 80809818".Replace(" ", "");
        Func<string, string, byte[]> request = (session, body) =>
            Bytes(("021e88" + session + "0104 00" + (body.Length / 2).ToString("x2") + "0101" + body).Replace(" ", "").PadRight(128, '0'));
        byte[] asks = request("ff", chip + rest);
        string answer = "801e89040204 0014 0101 0804" + chip;
        Check("answers a P700 without a session", Is(P700Protocol.SessionReply(asks, 64), answer));
        Check("leaves pedals with a session alone", P700Protocol.SessionReply(request("04", chip + rest), 64) == null);
        Check("does not answer other models", P700Protocol.SessionReply(request("ff", chip + rest.Replace("80809818", "80808818")), 64) == null);
        Check("does not answer without a chip id", P700Protocol.SessionReply(request("ff", rest), 64) == null);
        Check("does not answer heartbeats", P700Protocol.SessionReply(pedals, pedals.Length) == null);
        bool survives = true;
        for (int n = 0; n < 64; n++) survives &= P700Protocol.SessionReply(asks, n) == null || n >= 10 + asks[7];
        var broken = (byte[])asks.Clone(); broken[11] = 0x7f;
        Check("rejects cut off or broken requests", survives && P700Protocol.SessionReply(broken, 64) == null);

        var responder = new P700SessionResponder();
        var answered = Enumerable.Range(0, 9).Where(i => responder.Next(asks, 64, i * 1020) != null).ToArray();
        Check("lets SimPro answer first, then retries slowly", answered.SequenceEqual(new[] { 3, 6 }));
        responder = new P700SessionResponder();
        responder.Next(asks, 64, 0);
        Check("starts waiting again after a pause", responder.Next(asks, 64, 60000) == null);

        int read; byte[] chipId;
        byte[] connected = request("03", "0803" + rest);
        Check("reads the session SimPro picked", P700Protocol.ReadConnection(connected, 64, out read, out chipId) && read == 3);
        Check("reads a missing session", P700Protocol.ReadConnection(asks, 64, out read, out chipId) && read == P700Protocol.NoSession);
        Check("ignores the session of other models", !P700Protocol.ReadConnection(request("03", "0803" + rest.Replace("80809818", "80808818")), 64, out read, out chipId));
        Check("addresses the session it is given", Is(P700Protocol.Start(3, 1, 54, 24, 6000), "801e89030203000f0101 08011a0b 0802 1036 1818 20f02e 3003"));

        var f = new P700Scheduler();
        f.Update(1, 40, 30, 0);
        Check("sends nothing without a session", f.Next(0) == null && f.IsIdle);
        f.Session = 4;
        Check("starts once there is a session", Hex(f.Next(30)) == Hex(P700Protocol.Start(4, 1, 40, 30, P700Scheduler.DurationMs)));
        f.Session = 3; f.Update(1, 40, 30, 530);
        Check("follows a session change", Hex(f.Next(530)) == Hex(P700Protocol.Start(3, 1, 40, 30, P700Scheduler.DurationMs)));
        f.Update(1, 0, 0, 560);
        Check("stops with the new session", Hex(f.Next(560)) == Hex(P700Protocol.Stop(3, 1)));

        string start = Hex(P700Protocol.Start(4, 1, 40, 30, P700Scheduler.DurationMs)), stop = Hex(P700Protocol.Stop(4, 1));

        var s = new P700Scheduler { Session = 4 };
        s.Update(0, 0, 0, 0); s.Update(1, 0, 0, 0);
        Check("sends nothing while idle", s.Next(0) == null && s.IsIdle);
        s.Update(1, 40, 30, 10);
        Check("starts on a change", Hex(s.Next(10)) == start && !s.IsIdle);
        s.Update(1, 40, 30, 400);
        Check("does not repeat an unchanged state", s.Next(400) == null);
        s.Update(1, 40, 30, 510);
        Check("renews before the motor times out", Hex(s.Next(510)) == start && P700Scheduler.RenewAfterMs < P700Scheduler.DurationMs);
        s.Update(1, 0, 0, 520);
        Check("keeps the command interval", s.Next(520) == null);
        Check("stops once", Hex(s.Next(535)) == stop && s.IsIdle && s.Next(600) == null);

        s = new P700Scheduler { Session = 4 };
        s.Update(1, 40, 30, 0); s.Next(0);
        s.Update(0, 80, 30, 30); s.Update(1, 0, 0, 30); s.Update(2, 80, 30, 30);
        Check("sends stops before starts", Hex(s.Next(30)) == stop);

        s = new P700Scheduler { Session = 4 };
        s.Update(1, 40, 30, 0); s.Next(0);
        Check("stops when SimHub goes silent", Hex(s.Next(P700Scheduler.StaleAfterMs + 1)) == stop);

        // a second of constant changes on all motors
        s = new P700Scheduler { Session = 4 };
        var sent = new List<byte[]>();
        for (int t = 0; t < 1000; t += 5)
        {
            for (int m = 0; m < 3; m++) s.Update(m, 20 + (t / 5 + m) % 60, 30, t);
            var r = s.Next(t); if (r != null) sent.Add(r);
        }
        Check("limits the rate (" + sent.Count + "/s)", sent.Count <= 1000 / P700Scheduler.CommandIntervalMs);
        Check("serves all motors evenly", sent.GroupBy(r => r[15]).Count() == 3 && sent.GroupBy(r => r[15]).All(g => g.Count() >= 13));

        Console.WriteLine(failed == 0 ? "All passed." : failed + " failed.");
        return failed;
    }
}
