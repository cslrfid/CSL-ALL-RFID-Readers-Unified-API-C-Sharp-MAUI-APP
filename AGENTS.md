# AGENTS.md

## What this repo is

- .NET MAUI (C#) UI app for CSL RFID handheld readers (CS108 / CS463 / CS710S / CS203XL families). It is the **MAUI successor** of the two Xamarin.Forms + MvvmCross 7 apps:
  - `C:\Projects\GitHub\CS710S-C-Sharp-APP-for-iOS-ANDROID-UWP`
  - `C:\Projects\GitHub\CS203XL-C-Sharp-APP-for-iOS-ANDROID-UWP`
  Goal: one MAUI app that replaces both Xamarin apps.
- **All files, identifiers, comments and docs must be in English.**
- Targets `net10.0-android;net10.0-ios;net10.0-maccatalyst` (+ `net10.0-windows10.0.26100.0` on Windows). Windows / iOS / Android are the shipping platforms; other OSes compile but are untested.

## Layout

| Path | Meaning |
|---|---|
| `CSLRFIDReader-C-Sharp-MAUIAPP.sln` (repo root) | The solution to open: app project **+** `..\CSLibrary2026\CSLibrary2026.csproj` |
| `CSLRFIDReader-C-Sharp-MAUIAPP\CSLRFIDReader-C-Sharp-MAUIAPP.csproj` | The MAUI single project (the only real project) |
| `CSLRFIDReader-C-Sharp-MAUIAPP\MVVM\` | **The only compiled app code** (pages + view models) |
| `CSLRFIDReader-C-Sharp-MAUIAPP\Xamarin_CrossMVVM\` | Legacy Xamarin.Forms/MvvmCross source, **excluded from compilation** by an ItemGroup in the csproj. It is the porting reference/backlog, not live code. Editing it changes nothing at runtime; do not "fix" the exclusion. |
| `...\Services\` | `GlobalVariable`, `CONFIG` (`SystemConfig.cs`), `MauiDialogService`, `SoundPlayer`, `Tools` (`VersionTools.cs`) |
| `...\Converters\`, `...\Platforms\`, `...\Resources\` | Standard MAUI folders |
| `CSLRFIDReader-C-Sharp-MAUIAPP\CSLHandheldReader-C-Sharp-MAUIAPP.sln` | **Stale leftover** – points at a csproj that does not exist. Ignore it; use the root `.sln`. |
| `NuGet.config` **and** `nuget.config` | The same NuGet config is tracked **twice** under different casing (pre-existing repo mistake). Windows keeps only one physical file, so editing it shows up as *both* paths modified in `git status`. Keep them byte-identical, or delete one of them. |

`MVVM\SpecialFeatures\` holds the Special Functions screens (menu + sub-features). The folder is listed as a `<Folder Include>` in the csproj, the files inside are compiled like every other page of `MVVM\`.

## Build & verify

There is **no test project, no CI workflow, no lint/format config, no `dotnet test` target**. A successful compile is the only automated check.

```powershell
# Fastest full compile on Windows
dotnet build "CSLRFIDReader-C-Sharp-MAUIAPP\CSLRFIDReader-C-Sharp-MAUIAPP.csproj" -f net10.0-windows10.0.26100.0

# Other TFMs (all of them compile on Windows; iOS/MacCatalyst packaging and signing need macOS)
dotnet build "CSLRFIDReader-C-Sharp-MAUIAPP\CSLRFIDReader-C-Sharp-MAUIAPP.csproj" -f net10.0-android
dotnet build "CSLRFIDReader-C-Sharp-MAUIAPP\CSLRFIDReader-C-Sharp-MAUIAPP.csproj" -f net10.0-ios
dotnet build "CSLRFIDReader-C-Sharp-MAUIAPP\CSLRFIDReader-C-Sharp-MAUIAPP.csproj" -f net10.0-maccatalyst
```

Toolchain: .NET 10 SDK with the `android`, `ios`, `maccatalyst` and `maui-windows` workloads installed (`dotnet workload list`).

## Verified blockers (hit these before anything else)

1. **The local NuGet feed is an absolute Windows path.** `nuget.config` sets `local-cslibrary2026` → `C:\Projects\GitHub\CSLibrary2026\nuget\packages` (it holds the published `CSLibrary2026.*.nupkg` files). NuGet resolves a missing local source as a hard error, so if that folder is moved, renamed or absent on another machine/CI agent, restore fails with:
   `error NU1301: The local source '...' doesn't exist.`
   Fix the path in `nuget.config`, or restore with `--configfile` pointing at a config that only lists nuget.org. The app needs no local feed while it uses a ProjectReference to CSLibrary2026.
2. **MAUI Resizetizer rejects non-conforming resource names.** Image file names must be lowercase, start/end with a letter, contain only alphanumerics/underscores, and be globally unique. `Resources\Images\CSL Logo.ico` + `CSL Logo2.ico` broke **every** TFM with `One or more invalid file names were detected`. They have been renamed to `csllogo.ico` / `csllogo2.ico` — note `csl_logo.ico` collides with the existing `csl_logo.jpg`.

## Branding assets (splash screen + app icon)

The app ships **CSL** branding. The artwork is taken from the legacy Xamarin app (`C:\Projects\GitHub\CS203XL-C-Sharp-APP-for-iOS-ANDROID-UWP`):

- `Resources\Splash\splash.png` — the CSL sphere (the legacy Android splash drawable `csl.png`, cropped to the sphere and scaled to 1024×1024) on the legacy `#DFE0E0` background. It is the `MauiSplashScreen` source.
- `Resources\AppIcon\appicon.png` — the legacy "CSL logo for RFID C#" artwork; it is the `MauiIcon` source (iOS/Windows icon and the Android legacy/round icon).
- `Resources\AppIcon\appiconfg.png` — the CSL sphere on transparency, scaled into the Android adaptive-icon safe zone; it is the `ForegroundFile`.

Non-obvious facts about the Resizetizer here:

- **Every platform asset name is derived from the source file name.** `Resources\Splash\splash.png` becomes `splashSplashScreen.scale-*.png` (Windows, referenced by `Platforms\Windows\Package.appxmanifest`), `@drawable/splash` (Android) and `splash_<hash>.png` (iOS). Renaming the source silently renames the platform assets.
- **`MauiSplashScreen` and `MauiIcon` accept PNG as well as SVG.** With a PNG source the `Color` attribute is *not* painted behind the image — it only becomes `maui_splash_color` (Android) and the Android adaptive-icon background — so the PNG has to carry the background itself. That is why `splash.png` is `#DFE0E0` and the csproj says `Color="#DFE0E0"`.
- The Resizetizer also picks `Resources\AppIcon\appicon.*` and `appiconfg.*` up **by convention**. A leftover `appicon.svg` in that folder is picked up as well and silently wins over the PNG — keep exactly one icon pair there.

## Known issues (open, deliberately not fixed yet)

- **None open.** The iOS Bluetooth usage string (`NSBluetoothAlwaysUsageDescription`) and the iOS local network usage string (`NSLocalNetworkUsageDescription`) were added to `Platforms\iOS\Info.plist` together with the reader search scope option — see below.

## Conventions that are not obvious from the folder tree

- **Namespaces do not follow the folders.** Everything lives under `CSLHandheldReader_C_Sharp_MAUIAPP` (the csproj `RootNamespace` says `CSLRFIDReader_C_Sharp_MAUIAPP`, but every file declares its own namespace — trust the files):
  - Pages → `CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views` (files under `MVVM\<Feature>\Page*.xaml`)
  - View models → `CSLHandheldReader_C_Sharp_MAUIAPP.Maui.ViewModels` (files under `MVVM\<Feature>\ViewModel*.cs`)
  - `Services\`, `Converters\` → `CSLHandheldReader_C_Sharp_MAUIAPP.Services` / `.Converters`
  A new XAML page must set `x:Class="CSLHandheldReader_C_Sharp_MAUIAPP.Maui.Views.PageX"` and every `clr-namespace` in XAML must match, or the XAML compiler will not find the code-behind.
- **View models use `CommunityToolkit.Mvvm` 8.4.2.** View models derive from `ObservableObject` and use `[ObservableProperty]` / `[RelayCommand]`. Because the app is a WinUI 3 host, the source generator's field-based form raises `MVVMTK0045` — **always declare the observable members as C# 13 partial properties**:
  ```csharp
  [ObservableProperty]
  public partial string RegionText { get; set; } = "";
  ```
  The generated command name drops a trailing `Async`: `SaveAsync()` → `SaveCommand`.
- **The Settings pages are the reference implementation of MVVM in this app.** `MVVM\Settings\` holds one view model per page (`ViewModelAbout`, `ViewModelSettingOperation`, `ViewModelSettingAdministration`, `ViewModelSettingAntenna`, `ViewModelSettingPowerSequencing`) on top of `SettingsViewModelBase`. The page code-behind only creates the view model, forwards `OnAppearing`/`OnDisappearing` and forwards entry validation callbacks — it holds no business logic.
- **Dialogs go through `IMauiDialogService`, never `Page.DisplayAlert` from a view model.** `ShowAlertAsync`, `ShowConfirmAsync` and `ShowActionSheetAsync` are the only way a view model may talk to the user.
- **View models are created by the page, not by DI.** Each page constructs its VM in the code-behind and assigns `BindingContext`. `IMauiDialogService` is resolved as `Handler?.MauiContext?.Services.GetService<IMauiDialogService>() ?? new MauiDialogService()` (the `Handler` is still null in the constructor, so the fallback is what actually runs).
- **XAML is NOT validated at build time in this project.** A wrong `{Binding Path}` or even a non-existent element property compiles without a warning or error — verify binding paths by hand. `x:DataType` is still set on the Settings pages so the compiler knows the view model type, but it does not turn into a build-time check here.
- **`Entry.Unfocused` / `Completed` / `Switch.PropertyChanged` have no command equivalent in MAUI.** Keep them in the code-behind as thin forwarders to a public view model method (that is how the Settings pages validate their numeric fields).
- **Navigation** goes through `Services\AppNavigation.cs` (`AppNavigation.PushAsync(new PageX())`, `AppNavigation.PopAsync()`, `AppNavigation.CurrentPage`) — never through `Shell` or `NavigationPage` directly. The app root is a `NavigationPage` (`App.xaml.cs`), **not** a `Shell`: MAUI Shell is incompatible with `TabbedPage`, and the Inventory/Settings/RFID Filter/Security screens are tabbed pages. On Android a Shell + TabbedPage app crashes with `No view found for id ... navigationlayout_toptabs`. See README.md for the full rationale and for how to move back to Shell.
- **`GlobalVariable` (static) is the single state holder**: `_reader` (`CSLibrary.HighLevelInterface`), `_config` (`CONFIG`), `_readerID`, plus all cross-page selections/filter masks. `GlobalVariable._config` stays **null until a reader is connected** — always null-guard it. The configuration is created by `Services\ReaderConfiguration.cs` (`ReaderConfiguration.Initialize()`): the connect flow calls it right after a reader is connected, and `ViewModelMainMenu` calls it when `RFState.INITIALIZATION_COMPLETE` fires. The library raises that state **only** for the CS108/CS710S family, so the TCP/IP readers (the CS203X, the CS203XL, the CS463) are configured by the connect flow alone.
- **The antenna ports of a reader are the ports of the reader, not the indexes of the antennas.** `Services\ReaderAntenna.cs` is the single source of truth: the ports come from `CSL_HARDWARE_TABLE.GetHardwareConfiguration(reader.rfid.GetModel())` (the CS203X for example has its antennas on the ports 2 and 3), and the antenna list of the reader / `reader.rfid.GetAntennaPort()` are the fallbacks. `CONFIG` enables the default antenna of the model (the port 3 of the CS203X), so the settings of an antenna are always written to the antenna port of the reader.
- **Configure an antenna with three commands, never with `SetAntennaPortConfiguration`.** `reader.rfid.SetAntennaPortConfiguration(port, config)` compares the power level with `RFIDReader.GetSoftwareMaxPowerLevel()`, which returns **0** for every model except the CS108 and the CS710S — so the call answers `INVALID_PARAMETER` for the CS203X / the CS203XL / the CS463 and the antenna is never configured. Use `reader.rfid.SetPowerLevel(power, port)` + `reader.rfid.SetInventoryDuration(dwell, port)` + `reader.rfid.SetAntennaPortState(port, state)` instead (`ReaderAntenna.Apply()` does exactly that). The value that the user enters is always sent to the reader; the `CSLibrary.Constants.Result` of the commands is only logged.
- **The dwell time is written to every antenna port of the reader.** The reader checks the antenna configuration of **every** antenna port of the reader when an inventory starts, not only the ports of the antennas of the reader model: the CS203X has its antennas on the ports 2 and 3, but the ports 0 and 1 of the reader have to be configured as well, otherwise the reader refuses the inventory with the MAC error 0x0013 / 0x0309 ("the antenna configuration dwell time and inventory round count are both zero - which is illegal and ambiguous"). `ReaderAntenna.ApplyDwellTimes(config)` therefore uses the array overload `reader.rfid.SetInventoryDuration(config.RFID_Antenna_Dwell)`, which writes the dwell time of the configuration to every antenna port of the reader (the legacy application did the same). A dwell time of zero is only legal when the inventory round count of the port is not zero: the CS108 and the CS710S keep their dwell of zero. The power level follows the same rule: `reader.rfid.SetPowerLevel(power)` without a port writes the power to the antenna port that the reader has selected last, so `ReaderAntenna.ApplyPowerLevels(config)` writes the power of the configuration to the antenna ports of the reader.
- **BLE flow**: `CSLibrary.DeviceFinder.Initialize(adapter, bluetoothLe)` → `RFIDReaderFinder.SearchDevice()` → stop the search → `GlobalVariable._reader.ConnectAsync(adapter, device, reader.Protocol)` for BLE, or `ConnectAsync(ip, reader.Protocol)` for TCP/IP. The unified finder returns every reader model over every interface.
- **The reader search has a scope.** `MVVM\ConnectReader\PageDeviceList.xaml` offers **Network / Bluetooth / ALL** in a `Picker`; the choice is `DeviceListViewModel.SelectedSearchScopeIndex`, an index into `SearchScopeLabels` (`"Network"`, `"Bluetooth"`, `"ALL"`) that maps to `ReaderSearchScope` (`MVVM\ConnectReader\ReaderSearchScope.cs`). The scope is passed to the library as `RFIDReaderFinder.SearchDevice(READERINTERFACE…)`, so **no library change is needed** — `SearchDevice()` with no argument is the same as `SearchDevice(NETWORK, BLUETOOTH)`. Changing the scope stops the running search, clears the list and rescans. **Default: Windows and Mac Catalyst → ALL, Android and iOS → Bluetooth** (`GetDefaultSearchScope()`), so the TCP/IP readers are only searched on mobile when the user asks for it. The selection is *not* persisted — every visit to the page starts from the platform default.
- **The reader type shown in the device list is resolved by the library**, not by the app: `DeviceListItemViewModel.ReaderType` is `CSLibrary.Tools.RFIDReaderTypeMap.GetReaderType(reader.Protocol)` and `PageDeviceList.xaml` binds it. It is the reader model when the protocol identifies a single model, the candidate models separated by `" / "` when the protocol is shared (`CS108 / CS463`, `CS710S / CS203XL`), and the command set family (`CSLEx10`, `CSLRx000`, `DIRECTRx000`) when no model is known. The old `Model` member is gone: the reader reports its model only *after* the connection, so the search result showed "unknown" for every TCP/IP reader. **Do not map the protocol in the app** — the library owns the mapping so that every UI app names a reader the same way.
- **One shared reader instance** across all pages: always `ClearEventHandler()` on `rfid`/`notification`/`barcode` in `OnDisappearing` and re-subscribe in `OnAppearing`. Stale handlers cause cross-page misbehaviour.
- **Reader sounds go through `Services\SoundPlayer`.** The three sounds of `Resources\Music` (`beep3s1khz.mp3`, `beephigh.mp3`, `beeplow.mp3`) are packaged as raw assets (`<MauiAsset Include="Resources\Music\**" />`), so they are opened with `FileSystem.OpenAppPackageFileAsync("<file name>")` — the file name has to match the `LogicalName`, which is the file name without the folder. `Plugin.Maui.Audio` is registered in `MauiProgram` with `builder.AddAudio()`; `IAudioManager` is resolved like `IMauiDialogService` (the `Handler` is null in the constructor, so `AudioManager.Current` is the fallback that runs). `SoundPlayer.PlaySound` starts the playback on the UI thread.
- **CSLibrary2026's unified API is the source of truth.** `HighLevelInterface.DisconnectAsync()` returns **void** (the old HAL returned `Task<bool>`). Do not add `_ =` discards or compatibility shims — fix the app. See `C:\Projects\GitHub\CSLibrary2026\AGENTS.md`.

## CSLibrary2026 dependency

- Local development uses a **ProjectReference** to `C:\Projects\GitHub\CSLibrary2026\CSLibrary2026.csproj` (written as `..\..\CSLibrary2026\CSLibrary2026.csproj` from the app project folder). The `main` branch is expected to consume the **NuGet package `CSLibrary2026`** instead — swap the ProjectReference for a `PackageReference` when merging to main.
- The library lives in its own repository (`C:\Projects\GitHub\CSLibrary2026`, with its own `AGENTS.md`). **Never vendor or patch library source from here**; library bugs are fixed upstream.
- This repo's `nuget.config` applies to the **app project only** — `CSLibrary2026` is a sibling directory with no config of its own, so it restores with the user-level `NuGet.Config` (nuget.org + machine-local sources), not with this repo's sources.

## Porting status (what is missing)

Only these screens are ported and live in `MVVM/`: Main Menu, Device List (connect), Inventory (RFID Inventory + Barcode Scan), Read/Write, Register Tag, Geiger Search, Security/Kill (Security + Kill Tag tabs), RFID Filter (PreFilter + RSSI Filter tabs; `PagePostFilter` is ported but not hosted, like the legacy page) and Settings (About, Setting, Administration, Antenna, Operation, Power Sequencing).

Special Functions is ported: `MVVM\SpecialFeatures\PageSpecialFunctionsMenu` + `ViewModelSpecialFunctionsMenu` are reached by the Special Func button of the main menu, and **all seven sub-features of the menu are ported** — Multi Bank (`PageMultiBankInventorySetting` → `PageMultiBankInventory`), Impinj Special Features (`PageImpinjSpecialFeaturesInventory` → `PageImpinjSpecialFeaturesConfig` → `PageImpinjSpecialFeaturesProtectedMode`), Magnus S2 or S3 IC (`PageRFMicroSetting` → `PageRFMicronS2Inventory` / `PageRFMicronS3Inventory`, plus `PageRFMicroNickname`), EL-N2ESL CS6861 (`PageLEDTagWithInventory` → `PageLEDTagWithGeiger`), Kiloway KX2005X-BL (`PageLEDKilowayTagWithInventory` → `PageLEDKilowayTagWithGeiger`), Asygn (`PageAsygnInventory`) and Java Wedge Forwarder (`PageInventorytoWedgeForwarderSetting` → `PageInventorytoWedgeForwarder`, the tags are sent to the forwarder over UDP). The read temperature page that the S2/S3 inventories opened on a row tap is not ported yet, therefore the rows of those pages are not selectable.

Not ported yet — they exist only in `Xamarin_CrossMVVM/` and are the backlog: inventory n-scan, and the Special Functions sub-features RFMicron read temperature, MQTT, temp+GPS, UCODE8, Xerxes/Axzon, Barcode+RFID.

In `MVVM\ViewModelMainMenu.cs` the handlers of the screens that are still missing report "not ported to MAUI yet"; Read/Write, Register Tag, Inventory, Geiger Search, Security, RFID Filter, Special Functions, Settings and Connect navigate today. When porting a screen, copy the Xamarin version from `Xamarin_CrossMVVM\` and replace MvvmCross (`MvxCommand`, `IMvxNavigationService`, `Mvx.IoCProvider`) with plain `ICommand` + `AppNavigation.PushAsync`, and `Acr.UserDialogs` with `IMauiDialogService`.

- The legacy Xamarin apps and this MAUI app both reference **the same `CSLibrary2026.csproj`**, so the reader calls of a ported screen map one to one (`rfid.Options.TagReadPC`, `rfid.StartOperation`, `rfid.OnAccessCompleted`, `CSLibrary.Tools.Hex`, …). Only the UI framework part has to be rewritten.
- `MVVM\Inventory\ViewModelInventory.cs` → `InventorySetting()` applies the pre filter and the RSSI filter that the RFID Filter page stores; the CONFIG-driven part of that method (algorithm, dwell, link profile, tag group) is still commented out.
- `IMauiDialogService` has no prompt in the legacy sense: use `ShowPromptAsync` (it wraps the MAUI `Page.DisplayPromptAsync`). Its parameter order is `title, message, placeholder, initialValue, acceptText, cancelText, numeric`, so pass the arguments by name when you only need some of them.

## Runtime / hardware notes

- **Android** BLE scanning needs location permission even on API 31+ (`Permissions.LocationWhenInUse`); it is requested in `ViewModelMainMenu.GetPermission()` and `PageDeviceList.CheckAndRequestPermissions()`. `Platforms\Android\AndroidManifest.xml` declares `BLUETOOTH_SCAN` with `neverForLocation` plus coarse/fine location.
- **iOS** rejects the BLE scan without `NSBluetoothAlwaysUsageDescription` and the local UDP broadcast of the TCP/IP discovery without `NSLocalNetworkUsageDescription`; both are in `Platforms\iOS\Info.plist`.
- A reader that is paired in the OS Bluetooth list, or that is in HID mode (fast-flashing Bluetooth LED), cannot be connected; the app tells the user to remove the pairing and leave HID mode.
- On Windows the app is packaged as MSIX (`commandName: MsixPackage` in `Properties\launchSettings.json`); per the legacy Xamarin READMEs, an installer built on Windows 11 may not install on Windows 10.
