# Protocol

Base: USB VID `0x3670`, PID `0x0500`. Commands are 64-byte output reports sent to the vendor interface (usage page `0xFF00`). Feedback arrives on the controller interface. Numbers are little endian unless noted otherwise.

## RGB control (used by the plugin)

| Report | Content |
|---|---|
| `80 58` | control: wheel PID (Neo X `08 08`, GT Neo `05 08`), VID (`70 36`), then `01` to take or `00` to release control |
| `80 54` | LEDs 0–40, R, G, B per LED with 4 bits each, low nibble first |
| `80 55` | LEDs 41–81, only needed for the GT Neo (the Neo X has 41 LEDs) |

Leave 5 ms between two reports.

## Wheel heartbeat

`02 1f 88 00 01 05`, then PID (2), VID (2), version (2), state (2), UUID (8), encoder positions (4). Sent about 1.5 times per second.

Pedals behind the base send the same report with `06` instead of `05` as sixth byte. P700: PID `05 09`.

## P700 pedal haptics (used by the plugin)

Feature report `80` on the controller interface, 64 bytes, padded with zeros. Recorded from SimPro 3.2.7.

| Byte | Content |
|---|---|
| 0–2 | `80 1e 89` |
| 3 | session id of the device, here `04`. The pedals ignore commands with another session |
| 4–5 | message type `02 03` |
| 6–7 | length of the message from byte 10, high byte first |
| 8–9 | number of packets and packet number, `01 01` |
| 10– | protobuf message: field 1 = 1, field 3 = haptics message |

| Haptics field | Meaning |
|---|---|
| 1 | motor: 1 = clutch, 2 = brake, 3 = throttle |
| 2 | amplitude in percent, left out to stop |
| 3 | frequency in Hz, left out to stop |
| 4 | duration in ms (SimPro sends 6000), left out to stop |
| 5 | wave type, not sent |
| 6 | session id, same as byte 3 |

Example, motor 2 with 54 % and 24 Hz: `80 1e 89 04 02 03 00 0f 01 01 08 01 1a 0b 08 02 10 36 18 18 20 f0 2e 30 04`. Stop: `80 1e 89 04 02 03 00 08 01 01 08 01 1a 04 08 02 30 04`.

SimPro keeps the session alive with two messages, each about every 2 seconds: `80 1e 89 04 02 04` (connection acknowledged: session id, chip id of the pedals) and `80 1e 89 04 04 04` (heartbeat acknowledged: session id). The plugin does not repeat them: after a single answer the pedals kept their session for more than 40 minutes, including a game session, and also through a restart of SimHub.

After power-on the pedals have no session. They ask for one about every second with input report `02 1e 88 ff 01 04`, where `ff` means no session. The payload holds the chip id (field 2), firmware version (3), connection mode (4) and product id (6, `0x3060000` for the P700). SimPro answers with the `02 04` message above. SimPro picks the session id each time it connects (3 and 4 seen) and writes it to byte 3 and field 1. If the pedals already have a session, SimPro replaces it when it starts: they report no session (`ff`) and have the new one about 2 seconds later. With a session, the pedals send the request with that id in byte 3, plus a heartbeat `02 1e 88 04 03 04`. The plugin reads the current session from there and sends nothing until it knows it. Sent once by hand without SimPro, the answer made the pedals switch to session 4 within a second, and they vibrated again. The plugin sends it to a P700 that has asked for 3 seconds, so SimPro can answer first.

## SimPro telemetry (observed only)

`91 04`, about 30 times per second:

| Byte | Meaning |
|---|---|
| 3–4 | RPM, big endian |
| 5, high nibble | RPM stage: `a` = none, `0` = highest |
| 5, bit `04` | pit limiter |
| 6, high nibble | gear: 0 = R, 1 = N, 2 = 1st |
| 14 | RPM in percent |

SimPro sends the stored light profile as feature report `0x91` in four parts. It only supports 8 fixed colours.
