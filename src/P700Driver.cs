// Copyright (c) 2026 proelio57. License: CC BY-NC-SA 4.0 (noncommercial, share alike), see LICENSE.
// Talks to the P700 pedals through the controller interface of the base.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using BA63Driver;
using BA63Driver.Interfaces;
using HidSharp;
using SimHub;

namespace NeoXOverBase
{
    public class P700Driver : IUSBDriver
    {
        private const int HeartbeatTimeoutMs = 5000;   // the pedals report every 1.5 seconds
        private const int IdleMs = 10;

        private static readonly int[] BasePids =
            { SimagicUsbIds.AlphaEvoProductId, SimagicUsbIds.AlphaEvo2ProductId, SimagicUsbIds.AlphaEvo3ProductId };

        private readonly HidStream input, output;      // separate, so a waiting read never delays a command
        private readonly object sync = new object();   // guards scheduler
        private readonly P700Scheduler scheduler = new P700Scheduler();
        private readonly P700SessionResponder session = new P700SessionResponder();   // heartbeat thread only
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly Thread sender;
        private volatile bool connected = true, exit;
        private byte[] sessionReply;                   // from the heartbeat thread to the sender

        private P700Driver(HidStream input, HidStream output)
        {
            this.input = input;
            this.output = output;
            sender = new Thread(Send) { IsBackground = true, Name = "P700 haptics" };
            sender.Start();
            new Thread(WatchHeartbeat) { IsBackground = true, Name = "P700 heartbeat" }.Start();
        }

        public bool IsConnected { get { return connected; } }
        public string SerialNumber { get { return null; } }
        public string FirmwareVersion { get { return null; } }

        /// <summary>Looks for a base with a P700 behind it. Only listens. Takes up to timeoutMs per base.</summary>
        public static HidDevice FindBase(int timeoutMs)
        {
            foreach (HidDevice device in BasePids.SelectMany(ControllerInterfaces))
            {
                HidStream stream;
                if (!device.TryOpen(out stream)) continue;
                using (stream)
                {
                    try { if (WaitForHeartbeat(stream, timeoutMs, () => false, null)) return device; }
                    catch (Exception e) { Logging.Current.Debug("P700 (via base): listening failed. " + e.Message); }
                }
            }
            return null;
        }

        public static P700Driver Open(HidDevice device)
        {
            HidStream input, output;
            if (!device.TryOpen(out input)) return null;
            if (!device.TryOpen(out output)) { input.Dispose(); return null; }
            return new P700Driver(input, output);
        }

        public void SetMotors(MotorState[] states)
        {
            lock (sync)
                for (int i = 0; i < P700Protocol.MotorCount && i < states.Length; i++)
                    scheduler.Update(i, (int)Math.Round(states[i].Gain * 100), states[i].Frequency, clock.ElapsedMilliseconds);
        }

        public void Clear() { lock (sync) scheduler.StopAll(); }

        public void Dispose()
        {
            exit = true;
            sender.Join(500);   // sends the remaining stops
            connected = false;
            output.Dispose();
            input.Dispose();
        }

        // The controller interface is the only one with feature reports.
        private static IEnumerable<HidDevice> ControllerInterfaces(int basePid)
        {
            return DeviceList.Local.GetHidDevices(SimagicUsbIds.VendorId, basePid).Where(d => d.GetMaxFeatureReportLength() >= 64);
        }

        private static bool WaitForHeartbeat(HidStream stream, int timeoutMs, Func<bool> cancelled, Action<byte[], int> onReport)
        {
            var buffer = new byte[64];
            var waited = Stopwatch.StartNew();
            stream.ReadTimeout = 500;
            while (waited.ElapsedMilliseconds < timeoutMs && !cancelled())
            {
                int length;
                try { length = stream.Read(buffer, 0, buffer.Length); }
                catch (TimeoutException) { continue; }
                if (onReport != null) onReport(buffer, length);
                if (P700Protocol.IsPedalHeartbeat(buffer, length)) return true;
            }
            return false;
        }

        private void WatchHeartbeat()
        {
            try { while (!exit && WaitForHeartbeat(input, HeartbeatTimeoutMs, () => exit, FollowSession)) { } }
            catch (Exception e) { if (!exit) Logging.Current.Info("P700 (via base): connection lost. " + e.Message); }
            connected = false;
        }

        private void FollowSession(byte[] report, int length)
        {
            int current;
            byte[] chipId;
            if (!P700Protocol.ReadConnection(report, length, out current, out chipId)) return;
            bool changed;
            lock (sync)
            {
                changed = scheduler.Session != current;
                scheduler.Session = current;
            }
            if (changed) Logging.Current.Info("P700 (via base): " + (current == P700Protocol.NoSession ? "no session" : "session " + current));

            byte[] reply = session.Next(report, length, clock.ElapsedMilliseconds);
            if (reply != null) Interlocked.Exchange(ref sessionReply, reply);
        }

        private void Send()
        {
            try
            {
                while (connected)
                {
                    byte[] reply = Interlocked.Exchange(ref sessionReply, null);
                    if (reply != null && !exit)
                    {
                        output.SetFeature(reply);
                        Logging.Current.Info("P700 (via base): gave the pedals a session.");
                    }

                    bool last = exit;   // read before Next, so the final round still sees every stop
                    byte[] report;
                    lock (sync)
                    {
                        if (last) scheduler.StopAll();
                        report = scheduler.Next(clock.ElapsedMilliseconds);
                        if (last && report == null && scheduler.IsIdle) return;
                    }
                    if (report != null) output.SetFeature(report);
                    else Thread.Sleep(IdleMs);
                }
            }
            catch (Exception e)
            {
                Logging.Current.Error("P700 (via base): sending failed. " + e.Message);
                connected = false;
            }
        }
    }
}
