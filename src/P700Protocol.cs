// Copyright (c) 2026 proelio57. License: CC BY-NC-SA 4.0 (noncommercial, share alike), see LICENSE.
// Messages for the P700 pedal haptics behind the base, and when to send them. No SimHub or USB code
// in here, so tests/P700Tests.cs can check it without either. See docs/PROTOCOL.md.
using System;
using System.Collections.Generic;

namespace NeoXOverBase
{
    public static class P700Protocol
    {
        public const int PedalPid = 0x0905;
        public const int MotorCount = 3;
        public const int MinFrequency = 10, MaxFrequency = 50;   // same limits as SimHub's USB driver

        private const int ReportLength = 64;
        // The pedals ignore commands until SimPro or this plugin has given them a session. 4 is the one SimPro uses.
        private const int SessionId = 4, NoSession = 0xff;
        private const int ProductId = 0x3060000;   // Simagic's own id of the P700, not the USB one

        /// <summary>Feature report that starts one motor. It stops by itself after durationMs.</summary>
        public static byte[] Start(int motor, int strength, int frequency, int durationMs)
        {
            var fields = new List<byte>();
            AddField(fields, 1, MotorId(motor));
            AddField(fields, 2, Clamp(strength, 0, 100));
            AddField(fields, 3, Clamp(frequency, MinFrequency, MaxFrequency));
            AddField(fields, 4, durationMs);
            AddField(fields, 6, SessionId);
            return Haptics(fields);
        }

        public static byte[] Stop(int motor)
        {
            var fields = new List<byte>();
            AddField(fields, 1, MotorId(motor));
            AddField(fields, 6, SessionId);
            return Haptics(fields);
        }

        /// <summary>True if this input report of the base says that a P700 is connected to it.</summary>
        public static bool IsPedalHeartbeat(byte[] r, int length)
        {
            return length >= 10 && r[0] == 0x02 && r[1] == 0x1f && r[2] == 0x88 && r[3] == 0x00
                && r[4] == 0x01 && r[5] == 0x06                          // 05 = wheel, 06 = pedals
                && (r[6] | r[7] << 8) == PedalPid && (r[8] | r[9] << 8) == 0x3670;
        }

        /// <summary>
        /// The report that gives the pedals their session, if this input report is a P700 asking for one.
        /// Otherwise null, also for other pedal models and for pedals that already have a session.
        /// </summary>
        public static byte[] SessionReply(byte[] r, int length)
        {
            if (length < 10 || r[0] != 0x02 || r[1] != 0x1e || r[2] != 0x88 || r[3] != NoSession || r[4] != 0x01 || r[5] != 0x04
                || r[8] != 1 || r[9] != 1) return null;
            int end = 10 + (r[6] << 8 | r[7]);
            if (end > length) return null;

            byte[] chipId = null;
            long product = 0;
            for (int pos = 10; pos < end; )
            {
                long tag, value;
                if (!ReadVarint(r, end, ref pos, out tag) || !ReadVarint(r, end, ref pos, out value)) return null;
                if ((tag & 7) == 2)
                {
                    if (value < 0 || value > end - pos) return null;
                    if (tag >> 3 == 2) { chipId = new byte[value]; Array.Copy(r, pos, chipId, 0, (int)value); }
                    pos += (int)value;
                }
                else if ((tag & 7) != 0) return null;
                else if (tag >> 3 == 6) product = value;
            }
            if (product != ProductId || chipId == null || chipId.Length == 0) return null;

            var body = new List<byte>();
            AddField(body, 1, SessionId);
            body.Add(0x12);
            body.Add((byte)chipId.Length);
            body.AddRange(chipId);
            return Report(0x04, body);
        }

        private static bool ReadVarint(byte[] r, int end, ref int pos, out long value)
        {
            value = 0;
            for (int shift = 0; pos < end && shift < 64; shift += 7)
            {
                byte b = r[pos++];
                value |= (long)(b & 0x7f) << shift;
                if (b < 0x80) return true;
            }
            return false;
        }

        // SimHub counts clutch, brake, throttle from 0, the pedals count from 1.
        private static int MotorId(int motor)
        {
            if (motor < 0 || motor >= MotorCount) throw new ArgumentOutOfRangeException("motor");
            return motor + 1;
        }

        private static byte[] Haptics(List<byte> haptics)
        {
            // protobuf message { 1: 1, 3: haptics }
            var body = new List<byte> { 0x08, 0x01, 0x1a, (byte)haptics.Count };
            body.AddRange(haptics);
            return Report(0x03, body);
        }

        private static byte[] Report(byte command, List<byte> body)
        {
            var report = new byte[ReportLength];
            new byte[] { 0x80, 0x1e, 0x89, SessionId, 0x02, command, 0x00, (byte)body.Count, 0x01, 0x01 }.CopyTo(report, 0);
            body.CopyTo(report, 10);
            return report;
        }

        private static void AddField(List<byte> to, int field, int value)
        {
            to.Add((byte)(field << 3));   // protobuf varint field
            for (; value > 0x7f; value >>= 7) to.Add((byte)(value & 0x7f | 0x80));
            to.Add((byte)value);
        }

        private static int Clamp(int value, int min, int max) { return Math.Max(min, Math.Min(max, value)); }
    }

    /// <summary>
    /// Decides when to answer pedals that ask for a session. They ask about once a second. SimPro gets
    /// the first chance to answer, in case it is running.
    /// </summary>
    public class P700SessionResponder
    {
        public const int WaitMs = 3000;

        private long asking, lastRequest = long.MinValue / 2;

        /// <summary>The report to send in response to this input report, or null.</summary>
        public byte[] Next(byte[] report, int length, long now)
        {
            byte[] reply = P700Protocol.SessionReply(report, length);
            if (reply == null) return null;
            if (now - lastRequest > WaitMs) asking = now;
            lastRequest = now;
            if (now - asking < WaitMs) return null;
            asking = now;   // wait again before a retry
            return reply;
        }
    }

    /// <summary>
    /// Turns the motor states SimHub wants into as few commands as possible: only changes and renewals,
    /// limited in rate, stops first. Not thread safe. Times are milliseconds of any steady clock.
    /// </summary>
    public class P700Scheduler
    {
        public const int CommandIntervalMs = 25;   // shared by all motors, leaves room for LEDs and SimPro
        public const int DurationMs = 1000;        // a motor stops by itself if SimHub crashes
        public const int RenewAfterMs = 500;
        public const int StaleAfterMs = 1000;      // stop everything if SimHub sends no more updates

        private struct Motor { public int Strength, Frequency, SentStrength, SentFrequency; public long SentAt; }

        private readonly Motor[] motors = new Motor[P700Protocol.MotorCount];
        private long lastUpdate, lastCommand = long.MinValue / 2;
        private int next;

        public void Update(int motor, int strength, int frequency, long now)
        {
            motors[motor].Strength = Math.Max(0, Math.Min(100, strength));
            motors[motor].Frequency = Math.Max(P700Protocol.MinFrequency, Math.Min(P700Protocol.MaxFrequency, frequency));
            lastUpdate = now;
        }

        public void StopAll()
        {
            for (int i = 0; i < motors.Length; i++) motors[i].Strength = 0;
        }

        /// <summary>True if every motor has been told to stop.</summary>
        public bool IsIdle { get { return Array.TrueForAll(motors, m => m.SentStrength == 0); } }

        /// <summary>The report to send now, or null.</summary>
        public byte[] Next(long now)
        {
            if (now - lastUpdate > StaleAfterMs) StopAll();
            if (now - lastCommand < CommandIntervalMs) return null;

            for (int i = 0; i < motors.Length; i++)
            {
                if (motors[i].Strength > 0 || motors[i].SentStrength == 0) continue;
                motors[i].SentStrength = 0;
                lastCommand = now;
                return P700Protocol.Stop(i);
            }
            for (int n = 0; n < motors.Length; n++)
            {
                int i = (next + n) % motors.Length;
                Motor m = motors[i];
                if (m.Strength == 0) continue;
                if (m.Strength == m.SentStrength && m.Frequency == m.SentFrequency && now - m.SentAt < RenewAfterMs) continue;
                motors[i].SentStrength = m.Strength;
                motors[i].SentFrequency = m.Frequency;
                motors[i].SentAt = lastCommand = now;
                next = i + 1;
                return P700Protocol.Start(i, m.Strength, m.Frequency, DurationMs);
            }
            return null;
        }
    }
}
