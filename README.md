# ClapSlate: digital clapperboard (.NET MAUI, C#)

One C# / XAML codebase for **Android** (primary), **Windows** and **macOS** (Mac Catalyst).

© 2026 TechD Applied Solutions. Source shared under the MIT License with the Commons Clause (free to use,
modify and share with attribution; not to be sold without a separate license; the ClapSlate name
and icon are not licensed). See [LICENSE](LICENSE).
Created by Derek Alfonso.

- Android package name: `app.techd.clapslate` (permanent; never change it after the first Play upload)
- Privacy policy: https://techdsolutions.net/privacy-policy/clapslate/

## Features
- **Landscape-first layout**: board on the left, countdown and CLAP in a right-hand column. On landscape phones
  the tab bar hides for more board space (Log / Settings buttons sit in the column). Portrait works too:
  the controls move under the board. All text scales to the real board size.
- **Screen orientation** (Android): rotate freely, or lock to landscape / portrait (locked modes still allow the 180° flip).
- **Clapper size** (Settings → Layout):
  - *Standard* (default): board plus CLAP button.
  - *Expand after clap*: pressing CLAP widens the clapper over the button area; the next tap shrinks it back.
  - *Always full screen*: no CLAP button. Tap the top clapper stick to clap (tap again during the countdown to cancel).
    The tab bar hides; Log/Settings buttons sit above the sticks. On Android the status and navigation bars hide too
    (swipe from an edge to show them).
- **Show title** row on the board. It and all other slate fields are saved instantly and restored on restart.
- Striped clapper sticks that slam shut with a synthesized clap sound, a full-screen color flash and a haptic buzz.
- Adjustable countdown (0–60 s) with beeps. The overlay goes red → amber → green over the last three seconds. Tap to cancel.
- Live date `YYYY.MM.DD` and time `HH:mm:ss.fff` (24-hour, or 12-hour `hh:mm:ss.fff AM/PM` from Settings),
  plus time-of-day timecode at the chosen frame rate. Tap the TIME box to swap which is shown large (remembered).
- Scene, Shot, Take, FPS (common rates from 23.976 to 120) and Notes fields.
- Every clap is logged with show, date, time (ms), timecode, scene, shot, take, FPS and notes.
- **Remote clap** (Settings → Remote trigger): phone volume buttons / Bluetooth shutter remotes, and
  Bluetooth play/pause (headphones, media remotes, keyboard media keys). One press claps; during the
  countdown it cancels; after a clap it advances to the next take and claps again.
- After a clap the numbers stay on screen (clock frozen at the clap moment) until you tap:
  - **anywhere** → take + 1
  - **SHOT box** → shot + 1, take = 1
  - **SCENE box** → scene + 1, shot = 1, take = 1
  - Numbering is smart: `12` → `13`, `12A` → `12B`, `A` → `B`. Lettered shots reset to `A`.
- **Log** tab: table of takes; tap a row to edit its notes or delete it.
  **Share CSV** opens the system share sheet (Gmail, Drive, Slack, Messages, AirDrop…).
  **Save CSV** opens a Save dialog (download on Windows/Mac, file picker on Android).
- **Settings**: countdown, beeps, clap sound, *audio lead* (compensates device audio latency for sync),
  stripe colors (classic, color bars, red/white, yellow/black), flash color, time format (24h/12h),
  keep screen on (off / while on the slate / always), remote triggers, clear-notes-per-take.
- Log and current slate values persist between launches.

## Project layout
```
ClapSlate.sln
src/ClapSlate/
  Views/SlatePage.xaml        ← the clapboard screen (layout)
  Views/SlatePage.xaml.cs     ← countdown, clap animation/sound timing, tap handling
  Views/SlateViewModel.cs     ← fields, numbering rules, logging
  Views/LogPage.xaml(.cs)     ← take table, share/save/clear
  Views/SettingsPage.xaml     ← preferences
  Resources/Styles/*.xaml     ← all colors, fonts and sizes
  Controls/StripeDrawable.cs  ← draws the striped sticks
  Core/                       ← platform-independent logic (formatting, CSV, sound synthesis)
  Services/                   ← settings, take log storage, sound, export, remote triggers
  Platforms/*/RemoteTriggerService.*.cs ← per-platform volume / media-button handling
tests/ClapSlate.Tests/        ← unit tests for the core logic
```

## Building in Visual Studio
1. Visual Studio 2026 (or 2022 17.14+) with the **.NET Multi-platform App UI development** workload.
2. Open `ClapSlate.sln`.
3. Choose the target from the run dropdown: **Android Emulator / device**, **Windows Machine**, or (on a Mac) **Mac Catalyst**.
4. Edit any `.xaml` file while the app runs: **XAML Hot Reload** and **XAML Live Preview** show changes immediately.
   (MAUI has no drag-and-drop designer; layout is done in XAML with live preview.)

Command line:
```
dotnet build src/ClapSlate -f net10.0-android                       # Android
dotnet publish src/ClapSlate -f net10.0-android -c Release -p:AndroidPackageFormats=apk
dotnet build src/ClapSlate -f net10.0-windows10.0.19041.0           # on Windows
dotnet build src/ClapSlate -f net10.0-maccatalyst                   # on a Mac with Xcode
dotnet test --project tests/ClapSlate.Tests
```

For Google Play, publish an `.aab` signed with your own upload key (see "Publish a .NET MAUI app for Android" in the Microsoft docs).

## Store listing assets
`store-assets/play-listing.md` has the app name, short description and full description (within Play's limits).
`store-assets/icon-512.png` is the 512×512 Play Store icon, rendered from the same artwork as the launcher icon.
`store-assets/feature-graphic-1024x500.png` is the Play feature graphic (24-bit PNG).

## Store screenshots
`store-assets/screenshots/` holds Google Play-ready images (24-bit PNG; 16:9 except foldable):
phone 1920×1080, 7-inch tablet 1920×1080, 10-inch tablet 2560×1440, and 8 foldable shots in `foldable/`
(upload in numbered order) covering the ratios Play requires: unfolded 4:3 (2048×1536), unfolded 1:1
(2208×2208) and folded portrait 10:16 (1080×1728). They were rendered from an HTML replica of the
app's layout; replace them with captures from a real device once you have them.

## License
Copyright © 2026 TechD Applied Solutions. ClapSlate's source is shared under the **MIT License with the
Commons Clause** ([LICENSE](LICENSE)):

- **You may** use, copy, modify and share the source and builds of it, free of charge, including inside
  your own commercial work.
- **You must** keep the copyright notice and the full LICENSE text (attribution to TechD Applied Solutions)
  in every copy or substantial portion.
- **You may not** sell it: charge third parties for the software, or for a product or service whose value
  comes entirely or substantially from it (including paid hosting or support), unless TechD Applied Solutions
  agrees to that under a separate license. Contact https://techdsolutions.net.

- **You may not** use the **ClapSlate name or icon**. If you distribute a modified version or your own build,
  give it a different name and replace the brand files (`Resources/AppIcon/*`, `Resources/Splash/splash.svg`,
  `store-assets/icon-512.png`, `store-assets/feature-graphic-1024x500.png`), which are excluded from the MIT
  grant. Keeping the required attribution notice is fine.

TechD Applied Solutions' own releases (such as the Google Play app) are not limited by this condition.
Because of the no-sale condition this is a *source-available* license rather than an OSI-approved open-source one.

ClapSlate also uses open-source libraries under the MIT License (.NET MAUI, CommunityToolkit.Maui,
Plugin.Maui.Audio, Microsoft.Extensions.Logging); their notices are in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
Ship that notice with the app (for example as an "Open-source licenses" link in Settings).
