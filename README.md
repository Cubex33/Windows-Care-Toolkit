# Windows Care Toolkit

Windows Care Toolkit is a desktop utility for Windows maintenance and diagnostics. It helps you see what is using memory and disk space, review startup entries, and reclaim space from temporary files.

## Features

- See RAM usage, free space on local drives, and per-process memory usage.
- Preview and clean user temporary files, the DirectX cache, and crash dumps. Selected files are permanently deleted only after confirmation.
- Find large files and identify duplicate content with SHA-256. Duplicate results are available for manual review.
- Review startup entries and open built-in Windows diagnostic tools.
- View the current session log and export results to CSV.

## Run on Windows

Download [Windows-Care-Toolkit.zip](https://github.com/Cubex33/Windows-Care-Toolkit/releases/latest/download/Windows-Care-Toolkit.zip), extract all files into the same folder, and run WindowsCareToolkit.exe. The app requires .NET Framework 4.8 or later and has a Russian-language interface. The app runs without administrator privileges. Some Windows tools it opens may request elevation.

## Architecture

| Project | Responsibility |
| --- | --- |
| WindowsCareToolkit.App | WinForms interface, navigation, dialogs, and CSV export |
| WindowsCareToolkit.Core | File scanning, cleanup, duplicate detection, system snapshots, and startup inventory |
| WindowsCareToolkit.Tests | Automated checks for the core services |

The core has no WinForms dependency. Long-running operations run outside the UI thread. Large-file and duplicate scans can be cancelled.

## Build from source

On Windows, install the .NET SDK and the .NET Framework 4.8 developer pack. Open WindowsCareToolkit.sln in Visual Studio or run this from the repository root:

~~~powershell
.\build.ps1
~~~

The script builds the solution, runs the checks, and packages the app as dist/Windows-Care-Toolkit.zip.
