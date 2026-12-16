# 0.2.5 Tools to install (Windows + Linux)

Purpose: tools useful/required for XtermSharp.Net 0.2.5 glyph/reflow/render determinism work (work item `20261213-1206`, qA/qD/qE).

Legend: **required** = needed for planned build/tests/smoke; **recommended** = helpful for diagnosis/evidence; **optional** = only for specific investigations.

## Windows (dev machine)

| Tool | Status | Purpose / notes |
|---|---|---|
| .NET SDK 10.0.x (matching repo) | required | Build/test the solution and test projects. |
| PowerShell 7 (`pwsh`) | optional | Useful for consistent scripts; not required for plain `dotnet` commands. |
| Git | required | Source control / worktrees. |
| OpenSSH client (`ssh`, `scp`) | recommended | Run/check tests on Linux rig (`pwshdotnet@192.168.0.12`) when validating cross-platform glyph behavior. |
| ImageMagick 7 (`magick`) | optional | One-off reference glyph PNG generation/comparison during qA debugging. Local install: `C:\Program Files\ImageMagick-7.1.2-Q16-HDRI\magick.exe`. |
| Font tools (system) | optional | Inspect installed fonts; Windows uses DirectWrite (no `fc-match`). |
| `dotnet-dump` / `dotnet-stack` | optional | Only needed if a hang/crash is reproduced during tests. `dotnet-stack 10.0.750501` installed locally. |

Windows notes:
- XtermSharp tests should not depend on system-installed fonts for deterministic glyph cases; bundle an SIL OFL monospace `.ttf` in test assets where needed.
- Keep `xunit` / `Avalonia.Headless.XUnit` versions compatible (do not upgrade xunit to 4.x without verifying Avalonia discoverer support).

## Linux (Debian rig / validation host)

| Tool / package | Status | Purpose / notes |
|---|---|---|
| .NET SDK 10.0.x | required | Build/test on rig. |
| PowerShell 7 (`pwsh`) | recommended | Matches rig command style used in this workspace. |
| Git | required | Pull/switch repo revisions on rig. |
| `libfontconfig1` | required | Fontconfig used by Skia/Avalonia font resolution. |
| `libfreetype6` | required | FreeType backend for glyph rasterization. |
| `fontconfig` (`fc-match`, `fc-list`) | required | Confirm which font is resolved for monospace/fallback during glyph drift diagnosis. |
| `fonts-dejavu-core` | recommended | Common fallback monospace; useful baseline on minimal Debian. |
| `fonts-noto-core` / `fonts-noto-cjk` | optional | Only for missing-glyph investigations outside deterministic bundled-font tests. |
| `ldd` (glibc/binutils) | recommended | Verify native dependency resolution if Skia/native load fails. |
| `file`, `procps`, `coreutils` | recommended | Basic artifact/process inspection. |
| `xvfb` (`xvfb-run`) | optional | Run non-headless UI smoke on headless machine when needed. |
| `gdb` / `lldb` | optional | Native crash/core inspection. Installed on pwshdotnet rig. |
| `strace` | optional | Syscall-level debugging. Installed on pwshdotnet rig. |
| `tcpdump` / `tshark` | optional | Network/socket diagnosis (careful, no secrets). Installed on pwshdotnet rig. |
| `shellcheck` | optional | Shell script linting. Installed on pwshdotnet rig. |
| ImageMagick (`magick`/`convert`) | optional | Reference PNG generation/comparison. Installed on pwshdotnet rig. |
| `dotnet-dump` / `dotnet-stack` | optional | Hang/crash diagnosis. Installed on pwshdotnet rig. |

Linux install example (Debian/Ubuntu, adjust as needed):

```bash
sudo apt-get update
sudo apt-get install -y \
  libfontconfig1 libfreetype6 fontconfig fonts-dejavu-core \
  binutils file procps coreutils

# optional
sudo apt-get install -y fonts-noto-core fonts-noto-cjk xvfb imagemagick
dotnet tool install -g dotnet-dump
dotnet tool install -g dotnet-stack
```

## Linux rig / environment checks (recommended before 0.2.5 validation)

```bash
dotnet --info
pwsh --version
fc-match monospace
fc-match "DejaVu Sans Mono"
echo "$LANG"
echo "$TERM"
```

## Safety / hygiene
- Do not capture terminal payloads/secrets in diagnostic artifacts.
- Deterministic glyph tests should use seeded fixtures and bundled fonts; do not depend on host MOTD/SSH banners or system font availability.
