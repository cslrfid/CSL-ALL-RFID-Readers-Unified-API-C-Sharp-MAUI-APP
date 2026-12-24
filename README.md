# CSL ALL RFID Readers — C# .NET MAUI App


![Platform](https://img.shields.io/badge/Platform-iOS%20%7C%20Android%20%7C%20Windows-blue)
![Language](https://img.shields.io/badge/Language-C%23%20.NET%2010-512BD4)
![MAUI](https://img.shields.io/badge/MAUI-10.0.70-purple)
![CSLibrary](https://img.shields.io/badge/CSLibrary2026-2.0.0--beta.6-orange)
![License](https://img.shields.io/badge/License-MIT-green)


CSL RFID Reader UI application for CS710S / CS108 / CS203XL / CS463 / CS468XJ reader, built with **C# and .NET MAUI**.

This application demonstrates the programming interface made available on the CSL readers for configuring, controlling and accessing the RFID reader. It is built on the unified **CSL callback-based API** ([`CSLibrary2026`](https://www.nuget.org/packages/CSLibrary2026)), which is applicable to Windows, iPhone/iOS and Android environments.

## Status: replaces the Xamarin apps

This repository is the **.NET MAUI successor** of the two legacy Xamarin.Forms + MvvmCross 7 applications, and is intended to supersede both:

| Legacy repository | Reader / transport | Status |
|---|---|---|
| `C:\Projects\GitHub\CS710S-C-Sharp-APP-for-iOS-ANDROID-UWP` | CS710S over Bluetooth LE (plus UWP) | Superseded by this app |
| `C:\Projects\GitHub\CS203XL-C-Sharp-APP-for-iOS-ANDROID-UWP` | CS203XL over TCP/IP (plus UWP) | Superseded by this app |

Just for reference when doing porting, the Xamarin sources are kept in this repository under `CSLRFIDReader-C-Sharp-MAUIAPP\Xamarin_CrossMVVM\` as the **porting reference**. That folder is excluded from compilation; the live application code is under `CSLRFIDReader-C-Sharp-MAUIAPP\MVVM\`.

This Unified CSLibrary API also removes the need for the per-reader, per-transport library variants that the two Xamarin apps had to carry separately.

## Supported readers

| Reader | Connection |
|---|---|
| CS108 | Bluetooth LE |
| CS710S | Bluetooth LE |
| CS203XL | Bluetooth LE / TCP/IP |
| CS463, CS203X, CS468XJ | TCP/IP |

The reader discovery and the protocol selection are handled by the library, so one build covers every model.

## Pre-requisites

### Windows

- Operating system: Microsoft Windows 10 / 11 (English)
- Visual Studio 2026 (or later) with the **.NET MAUI** workload, including the `android`, `ios`, `maccatalyst` and `maui-windows` workloads
- .NET 10 SDK
- Android SDK (for the Android target)

### macOS

- macOS 12 or later
- Visual Studio for Mac with the .NET MAUI workload
- Xcode 14 or later (for the iOS target)

To install the workloads from the command line:

```bash
dotnet workload install android ios maccatalyst maui-windows
```

## Project files

| File | Purpose |
|---|---|
| `CSLRFIDReader-C-Sharp-MAUIAPP.sln` | The solution to open. Contains the MAUI app project and the `CSLibrary2026` library project. |
| `CSLRFIDReader-C-Sharp-MAUIAPP\CSLRFIDReader-C-Sharp-MAUIAPP.csproj` | The .NET MAUI single project (Windows, iOS, Android, Mac Catalyst). |

## Building

```powershell
# Windows (MSIX)
dotnet build "CSLRFIDReader-C-Sharp-MAUIAPP\CSLRFIDReader-C-Sharp-MAUIAPP.csproj" -f net10.0-windows10.0.26100.0

# Android
dotnet build "CSLRFIDReader-C-Sharp-MAUIAPP\CSLRFIDReader-C-Sharp-MAUIAPP.csproj" -f net10.0-android

# iOS (signing and packaging require a Mac)
dotnet build "CSLRFIDReader-C-Sharp-MAUIAPP\CSLRFIDReader-C-Sharp-MAUIAPP.csproj" -f net10.0-ios
```

Run the app from Visual Studio with the `Windows Machine` profile, or deploy to a connected device / emulator.

## The CSLibrary2026 dependency

The app talks to the reader only through `CSLibrary.HighLevelInterface`.

- On the `develop` branch the library is consumed as a **project reference** to `C:\Projects\GitHub\CSLibrary2026\CSLibrary2026.csproj`, so library changes are picked up immediately during development.
- On the `main` branch the library is consumed as the **NuGet package `CSLibrary2026`**:

```xml
<PackageReference Include="CSLibrary2026" Version="..." />
```

The library is maintained in its own repository, [`CSLibrary2026`](https://github.com/), which also documents the reader support matrix, the API and the publishing flow.

### Local NuGet feed

`nuget.config` in this repository registers a local package source next to nuget.org:

```xml
<add key="local-cslibrary2026" value="C:\Projects\GitHub\CSLibrary2026\nuget\packages" />
```

That folder holds the published `CSLibrary2026.*.nupkg` files, so a locally built package can be consumed without waiting for a nuget.org release. NuGet treats a missing local source as a hard error — if the folder is moved or is not present on another machine or CI agent, restore fails with:

```
error NU1301: The local source '...' doesn't exist.
```

Either update the path in `nuget.config` or restore with a `--configfile` that lists nuget.org only. The `develop` branch does not need the feed at all, because it references the library project directly.

## CSL C# API: theory of operation

The CSL C# Application Programming Interface (API) provides a programming interface for controlling a CSL handheld reader. The interface is loaded by the application, which explicitly initializes it. The interface supports enumeration of attached RFID radio modules and returns unique identification information for each currently attached module. The application uses the API to establish a connection and to grant the application exclusive control of the corresponding RFID radio module.

After the application has been granted exclusive control of an RFID radio module, it can configure the module and issue tag-protocol operations. The API allows the application to control low-level functions of the firmware, including but not limited to:

- regulatory configuration of frequencies
- antenna output power
- air protocol parameters, such as the Q value

The API exposes direct access to the following ISO 18000-6C tag-protocol operations:

- Inventory
- Read
- Write
- Kill
- Erase
- Lock

When executing tag-protocol operations, the interface provides the ability to configure tag-selection (ISO 18000-6C Select) criteria and query parameters, to specify a post-singulation Electronic Product Code (EPC) match mask, and to apply the operation to a number of tags. It also supports dense-reader mode and gives fine-grained control over the antenna: a time limit for tag-protocol operations (dwell time), the number of inventory rounds, and RF characteristics such as RF power.

The interface supports a callback model for presenting tag-protocol operation response data. When the application issues a tag-protocol request (inventory, read, etc.), the library invokes a callback. Complete tag-protocol operation response packets are provided, so the application does not have to process raw packets. Tag-protocol operation results include EPC values returned by the Inventory operation, read data returned by the Read operation, and operation status returned by the Write, Kill, Erase and Lock operations. Results can be returned in three formats:

- **Compact** — the minimum amount of data necessary to return the results of tag-protocol operations.
- **Normal** — augments compact mode with status and contextual information, so the application can detect, for example, the start of inventory rounds or a change of antenna.
- **Extended** — augments normal mode with diagnostic and statistical data for radio, inventory, singulation, tag access and tag performance, as well as status packets alerting the application to unexpected errors.

The interface also gives the application access to the configuration data area of the RFID radio module, so configuration data can be stored and retrieved. The API additionally provides access to low-level control of the RFID firmware.

Please refer to the documentation of the library (`C:\Projects\GitHub\CSLibrary2026\README.md` and `Documents\`) for the full list of classes, methods and events.

## Features

The MAUI application provides the following screens:

- Main menu — connect to a reader, battery and reader status
- Device list — unified discovery over Bluetooth LE and TCP/IP, connect and disconnect
- Inventory — tag ranging with live tag population
- Settings — about, administration, antenna, operation and power-sequencing configuration

The remaining screens of the Xamarin applications (Read/Write, Register Tag, Geiger search, Security/Kill, RFID filter, Barcode scan and the Special Functions family) are still being ported; their Xamarin sources are kept in `CSLRFIDReader-C-Sharp-MAUIAPP\Xamarin_CrossMVVM\`.

## Navigation: the legacy `NavigationPage` model instead of MAUI `Shell`

The application deliberately uses the **classic `NavigationPage` model** (the model of the legacy Xamarin.Forms applications) and **not** the newer MAUI `Shell` model.

**Why.** Several screens of this application are tabbed pages (`TabbedPage`): the Inventory screen (RFID Inventory + Barcode Scan), the Settings screen, the RFID Filter screen and the Security/Kill screen. MAUI **does not support `TabbedPage` inside a `Shell` application** — the official documentation states it plainly:

> TabbedPage is incompatible with .NET MAUI Shell apps, and an exception will be thrown if you attempt to use TabbedPage in a Shell app.

On Android this incompatibility is a hard crash. Pushing a tabbed page onto the `Shell` navigation stack throws

```
Java.Lang.IllegalArgumentException: No view found for id 0x7f080150
(com.companyname.cslhandheldreadercsharpmauiapp:id/navigationlayout_toptabs)
for fragment ViewFragment{...}
```

The `navigationlayout_toptabs` view is the tab strip that the `TabbedPage` renderer inflates; inside a `Shell` fragment hierarchy that view cannot be found, so the app dies as soon as the user opens Inventory, Settings, RFID Filter or Security.

**How it is done.**

- `App.xaml.cs` sets `MainPage = new NavigationPage(new PageMainMenu())` — the main menu is the root page of the navigation stack.
- `Services\AppNavigation.cs` is the single place that performs navigation. It exposes `PushAsync`, `PopAsync` and `CurrentPage`, so a view model never touches `Shell` or `NavigationPage` directly. `CurrentPage` also resolves the *selected tab* when the current page is a tabbed page, which is what the dialog service needs to show an alert or a toast on the visible page.
- `MVVM\PageMainMenu.xaml` hides the navigation bar of the root page with `NavigationPage.HasNavigationBar="False"`, because the main menu draws its own blue title band (the legacy Xamarin application used a `NavigationPage.TitleView` for the same purpose).
- The pushed pages keep the navigation bar with their title and the back button, styled in `Resources\Styles\Styles.xaml`.

**This is a deliberate, reversible choice.** The customer can move the application back to `Shell` at any time; the price is that the four tabbed screens have to be reworked first (they would have to become a `ContentPage` with an in-page tab strip, or become `Shell` `TabBar` sections). Nothing else in the application depends on the navigation model.

## Migration notes from the Xamarin applications

- MvvmCross has been replaced by plain MAUI MVVM: `INotifyPropertyChanged` view models, `ICommand`, MAUI `NavigationPage` navigation and `Microsoft.Extensions.DependencyInjection`.
- `Acr.UserDialogs` has been replaced by `IMauiDialogService`.
- `Plugin.BLE` is kept for Bluetooth LE.
- The per-reader library variants have been replaced by the single unified `CSLibrary2026` API.
- The old `Library\CSLibrary` binaries are not used any more; the library is a separate project.

## Windows installer caveat

When the installer (MSIX) is built on **Windows 11**, the resulting installer may **not run on Windows 10**. If Windows 10 deployment is required, build the installer on a Windows 10 machine.

## License

MIT — see [LICENSE](LICENSE). Copyright (c) 2026 Convergence Systems Limited.
