---
name: playstore-release
description: Prepare a ClapSlate release for Google Play - give the build a new version number, build the signed AAB with the PlayStore configuration into build/<version>/, check the signature, and write the release name and en-US release notes to build/<version>/RELEASE.md. Use when the user wants to ship, upload or release a new build to a Play track (internal, closed, open, production).
argument-hint: "[track] [display version], e.g. internal 0.9.1"
---

# ClapSlate Play Store release

Gets a build ready for the user to upload in the Play Console. Claude never uploads, promotes or rolls out a release itself; that stays with the user.

Arguments: `$ARGUMENTS`. The first word is the track (internal, closed, open, production; default internal); an optional second word is the new display version (e.g. `0.9.1`).

## Facts about this repo

- App project: `src/ClapSlate.csproj`. Version code is `<ApplicationVersion>` (an integer Play requires to go up on every upload); version name is `<ApplicationDisplayVersion>`.
- The `PlayStore` configuration builds Android only, signs with the upload key in `src/android-signing.props` (git-ignored, keystore password from the user-level env var `CLAPSLATE_KEYSTORE_PASS`), and writes into `build/<ApplicationDisplayVersion>/`, e.g. `build/0.9/app.techd.clapslate-Signed.aab`. Upload the `-Signed` file, never the unsigned one.
- Each PlayStore build also writes `native-debug-symbols.zip` beside the bundle (the bundle's `.so` libraries as `<abi>/<lib>.so`), for Play Console's *App bundle explorer → (version) → Downloads → Native debug symbols*.
- No ReTrace/deobfuscation mapping file: R8 is deliberately off (it saved only ~330 KB and risks stripping Java classes MAUI loads by name), so nothing is obfuscated and stack traces are already readable. If Play suggests a deobfuscation file, it can be ignored. Don't turn R8 on without the user asking and a device test.
- Every build gets its own folder under `build/`, named by display version, holding the bundle, the symbols zip and a `RELEASE.md` with the release name and notes. `build/` is git-ignored, so these folders are the user's local release archive; never delete or overwrite an existing one.
- Upload-key SHA-256: `CF:F8:D0:68:0D:51:03:4F:04:B2:7A:C7:C0:2B:3E:B4:C5:79:4C:95:12:35:C4:F6:30:77:1F:3E:75:54:61:04`.
- Uploaded commits are tagged `play-v<displayVersion>` (e.g. `play-v0.9`).
- Store listing copy, for tone and feature names: `assets/play-listing.md`.

## Steps

1. **Check the tree.** Run `git status`. If there are uncommitted changes to app code, ask whether they belong in this release before going on.

2. **New version number, every build.** Read `ApplicationVersion` and `ApplicationDisplayVersion`, and list the folders in `build/`.
   - Display version: use the one from the arguments if given. Otherwise, if `build/<current display version>/` already exists, raise the last part (`0.9` → `0.9.1`, `0.9.1` → `0.9.2`); suggest a bigger step (`0.9` → `1.0`) when user-facing features changed, and let the user choose.
   - Version code: if `build/<current display version>/` already exists, add 1 to `ApplicationVersion`. It must end up higher than the code in every existing `build/*/RELEASE.md`.
   - Never lower either number, and stop if `build/<new display version>/` already exists.
   - Edit both values in `src/ClapSlate.csproj`.

3. **Build** with Visual Studio's MSBuild, as the IDE does (PowerShell, run in the background, takes ~3 min):
   ```powershell
   $msb = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -prerelease -requires Microsoft.Component.MSBuild -find "MSBuild\**\Bin\MSBuild.exe" | Select-Object -First 1
   $env:CLAPSLATE_KEYSTORE_PASS = [Environment]::GetEnvironmentVariable('CLAPSLATE_KEYSTORE_PASS','User')
   Remove-Item -Recurse -Force H:\Source\ClapSlate\src\obj\PlayStore -ErrorAction SilentlyContinue
   & $msb H:\Source\ClapSlate\ClapSlate.sln -restore -p:Configuration=PlayStore -p:BuildingInsideVisualStudio=true -nodeReuse:false -v:minimal -nologo
   ```
   If it fails with `Precompiling failed … IndexOutOfRangeException … PrecompileLibraryParallel` (a race in the Mono AOT task, seen once), retry once unchanged; if it fails again, retry with `-p:_DisableParallelAot=true` (slower, single-threaded AOT).
   Never print or echo the keystore password. If `android-signing.props` or the env var is missing, stop and tell the user what to set up; do not create a keystore for them.

4. **Verify the bundle.** `build/<version>/app.techd.clapslate-Signed.aab` must exist and be newer than the build start. Check the signer with the JDK's keytool (`C:\Program Files\Android\openjdk\jdk-*\bin\keytool.exe -printcert -jarfile <aab>`): the SHA-256 must match the upload key above. If it doesn't, stop: Play will reject it. Also check that `native-debug-symbols.zip` is in the same folder and newer than the build start; the zip should hold `arm64-v8a/` and `x86_64/` folders of `.so` files.

5. **Release notes.** Collect what changed: `git log play-v<previous>..HEAD` (or the whole history for the first release). Write user-facing notes, not commit messages:
   - Internal/closed tracks: say what testers should try, and list fixes plainly.
   - Open/production: short "What's new" bullets in the voice of `assets/play-listing.md`.
   - en-US only, wrapped as `<en-US>` … `</en-US>`, at most **500 characters** between the tags (count them with a script).
   - Release name: at most **50 characters**, pattern `<displayVersion> (<versionCode>) <Track> - <short theme>`, e.g. `0.9 (1) Internal - First Slate`.

6. **Write** `build/<version>/RELEASE.md` in the same shape as the earlier ones (e.g. `build/0.9/RELEASE.md`): track, files in the folder, version code, upload-key SHA-256, release name in a code block, release notes in a code block ready to paste.

7. **Hand over.** Tell the user the folder, release name and notes, and the Play Console steps: *Test and release → <track> → Create new release → upload the AAB → paste name and notes → Review → Roll out*; then *App bundle explorer → select the version → Downloads → upload `native-debug-symbols.zip`*. Then ask whether to commit the version bump and tag the commit `play-v<displayVersion>`. Do that only on their yes, and don't push unless they ask.
