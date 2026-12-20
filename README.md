# Flow

Automate Windows tasks with triggers for apps, files, time and disk space.

## Download

[![Download Flow for Windows x64](download.svg)](https://github.com/Yung1sclan/Flow/releases/latest/download/Flow.exe)

Download `Flow.exe` and run it on Windows 10 (2004 or later) or Windows 11 x64. .NET is included. The executable is unsigned.

Keep companion EXEs in the same dedicated folder with their original download names to enable app shortcuts.

[Release notes and SHA-256](https://github.com/Yung1sclan/Flow/releases/latest)

## Build and run

To reproduce the portable build, run `./publish.ps1` with the .NET 8 SDK in PowerShell 7. The result is `bin/Flow.exe`.

Use Windows 10 (2004 or newer) or Windows 11, the .NET 8 SDK and PowerShell 7. Run `./build.ps1` from the repository root.

To launch companion apps, build their repositories alongside this one using the folder names in the [app directory](https://github.com/Yung1sclan/Apps). You can also place their output folders together under Apps.

Open `Apps\Flow\Flow.exe`. Keep the files in its folder together. To add desktop and Start menu shortcuts run `./install.ps1`. Run `./install.ps1 -Remove` before moving the folder.

## Using Flow

Choose a template or New rule, set the trigger and action, then save. Flow checks enabled rules every three seconds while open or minimised. It can detect an app starting or closing, a daily time, a new file in a folder's top level, or low space on the system drive. Repeated events are grouped for 15 seconds. Actions can show an alert, open a listed app or run a SaveVault backup. Configure save folders first. Pause all suspends rules for the current session.

## Testing

Run `./test.ps1` after building. Generated test files stay under Tests.

[All apps](https://github.com/Yung1sclan/Apps) · [HK Grotesk license](HKGrotesk-OFL.txt) · [Inter license](Inter-LICENSE.txt)
