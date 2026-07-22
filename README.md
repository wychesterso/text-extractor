# Text Extractor

A Windows tray app for selecting a region of the screen, running local Windows OCR, and copying the result to the clipboard.

## Requirements

- Windows 10 version 19041 or newer
- .NET 8 SDK
- A Windows OCR language installed

## Build and run

From this directory:

```powershell
dotnet restore
dotnet build -c Release
dotnet run -c Release
```

The app runs in the system tray. The default global hotkey is `Win + Shift + T`. The tray menu also provides `Capture Region` and `Exit`.

Press `Escape` to cancel a capture. A capture that receives no input cancels automatically after 30 seconds.

## Publish

Create a self-contained Windows x64 executable:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -o publish\win-x64
```

The published output is in `publish\win-x64`. Run `TextExtractor.exe` from that directory.

## Scope

- OCR uses the native Windows OCR API.
- OCR output supports clean raw text, single-line, and table/code formatting modes in the service.
- History and Settings are currently placeholders in the tray menu.
