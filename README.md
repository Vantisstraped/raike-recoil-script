# Raike Recoil Script

An external recoil-control app for Windows. While it's on and you hold left mouse, it moves the cursor down (and sideways, if set) at a steady rate. It sends normal mouse input and never reads or touches game memory.

![preview](preview.png)

## Download

**[Download RaikeRecoil.exe (v1.1.0)](https://github.com/Vantisstraped/raike-recoil-script/releases/download/v1.1.0/RaikeRecoil.exe)**

All versions are on the [Releases page](https://github.com/Vantisstraped/raike-recoil-script/releases). Needs the [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0). Just download the exe and run it, there's nothing to install.

## Features

- On/off switch, plus a rebindable toggle key (default **F6**, also works with mouse 3/4/5)
- Pull strength and horizontal pull (fractional pixels are carried over, so 0.5 px works)
- Tick interval and start delay
- Vertical and horizontal control switches, and an "only while aiming" mode (right mouse held)
- 4 profiles, one per gun
- Optional beep on toggle and keep-on-top
- Settings save to `%AppData%\RaikeRecoil\settings.json`

## Build

Needs the .NET 10 SDK.

```powershell
dotnet build -c Release
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
```

`tools/make_assets.py` regenerates the logo and icon from `Assets/source.jpg` (needs Pillow).

## Note

Most competitive games don't allow input macros, and anti-cheat can flag them. Use it at your own risk.
