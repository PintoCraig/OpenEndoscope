# OpenEndoscope

A small, offline Android viewer for USB endoscopes, borescopes and microscopes that speak the
standard USB Video Class (UVC). No accounts, no ads, no analytics, and no internet permission.

## Features

- Live view from a USB (OTG) camera
- Photos and video (no audio), saved to `DCIM/OpenEndoscope`
- Rotate, mirror and flip
- Resolution picker
- The camera's own shutter button, if it has one and reports it
- Gallery with open, share and delete

## Status

Early, and **tested with only one camera and one phone**:

| | |
|---|---|
| Camera | USB ID `1902:8301`, reports itself as "HD camera" by "Generic", version 1.00 |
| Sold as | Unbranded "7MM Android Endoscope Camera 3 IN1 Micro USB Type C Borescope" ([AliExpress listing](https://de.aliexpress.com/item/1005006221036657.html)) |
| Resolutions offered | 640 x 480 (maximum), 320 x 240 |
| Phone | LG G6 (LG-H870), Android 9 |

Live view, photo capture, video recording and the camera's shutter button work on that setup. Other
hardware is untested. Reports are welcome; please include your camera's USB ID.

LED brightness is not controlled by the app. On the tested endoscope it is a hardware wheel on the cable.

## Requirements

- Android 8.0 or newer with USB host (OTG) support
- A UVC camera. Cameras that need a proprietary driver won't work.

## Build

Needs the .NET 10 SDK, the MAUI Android workload (`dotnet workload install maui-android`), the
Android SDK and a JDK supported by .NET for Android.

```sh
dotnet test tests/OpenEndoscope.Core.Tests
dotnet publish src/OpenEndoscope.App -c Release -o publish
adb install -r publish/io.github.openendoscope-Signed.apk
```

The APK is signed with your local debug key. Use your own keystore for releases you distribute.

## Debugging while the camera occupies the USB port

Run ADB over Wi-Fi. On Android 8 to 10, with the phone on the same network as your computer and
connected by cable:

```sh
adb tcpip 5555
adb connect <phone-ip>:5555
```

Then unplug the cable and plug in the camera. `adb logcat` and `adb install` keep working until the
phone restarts. Run `adb usb` when you're done, so the phone stops listening on the network.
On Android 11 and newer, use *Developer options > Wireless debugging* instead.

## Layout

| Path | What |
|---|---|
| `src/OpenEndoscope.App` | .NET MAUI Android app: camera screen and gallery |
| `src/OpenEndoscope.Core` | Plain C#: resolution choice, orientation, capture files |
| `src/OpenEndoscope.Uvc` | .NET binding for the UVCAndroid library |
| `tests/OpenEndoscope.Core.Tests` | Unit tests |

## Why it targets Android API 28

Android 10 refuses access to USB video devices to apps that target a newer version. This means the
app is meant to be installed directly (sideloaded), not published on Google Play.

## Licence

Apache-2.0. See [LICENSE](LICENSE) and [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
