# OmniAudio v0.5.0 — Distribution & Community Report

**Date:** 9 December 2026  
**Branch:** `feature/v0.5.0-distribution-community` (branched from `feature/v0.4.0-convenience-stability`, preserving all uncommitted v0.4.0 work; remote `main` remains at `v0.3.0`)  
**Scope:** GitHub Actions CI/CD, SHA-256 verified Update Checker, Official GitHub Pages Static Website, Product Branding, and Repository Professionalization.

---

## 1. Deliverables & Architecture Summary

1. **GitHub Actions CI/CD (`.github/workflows/`):**
   - [`ci.yml`](../.github/workflows/ci.yml): `permissions: contents: read`. Runs on `windows-latest` for `push` (`main`, `feature/**`) and `pull_request` (`main`). Executes `.NET Framework 4.x` offline tests, `.NET 10` `--self-test`, WPF `--self-test` & `--smoke-test` (explicitly excluding hardware-dependent `--play`/`--route`/`--calibrate`), packages `OmniAudio-<version>-win-x64.zip` and `OmniAudio-Setup-<version>.exe` + `SHA256SUMS.txt`, verifies `--test-install` / `--test-uninstall`, and uploads artifacts.
   - [`release.yml`](../.github/workflows/release.yml): `permissions: contents: write`. Triggered strictly on `v*.*.*` tag pushes; enforces tag-to-csproj version match, runs CI-compatible offline tests, packages artifacts, and publishes a GitHub pre-release (unsigned validation build).
   - [`pages.yml`](../.github/workflows/pages.yml): `workflow_dispatch` only (`pages: write`, `id-token: write`) so GitHub Pages is never deployed without explicit authorization.

2. **GitHub Releases Update Checker (`app/UpdateChecker.cs`, `app/Profiles.cs`, `app/MainViewModel.cs`, `app/MainWindow.xaml`):**
   - Integrated into **Settings -> Updates (GitHub Releases)**.
   - Displays installed (`0.5.0`) and available versions, **Check for updates**, **Download & verify**, **Release page**, opt-in **Check automatically on startup** (disabled by default), **Include pre-release validation builds**, configurable **Network timeout (s)** (`2..30 s`), and release notes.
   - Enforces `SemVer` 2.0.0 parsing/precedence, rejects malformed tags/JSON, restricts download URLs to HTTPS `github.com` / `*.githubusercontent.com`, and verifies downloaded Setup EXEs against `SHA256SUMS.txt` before prompting the user to launch Setup. Core audio remains 100% offline.

3. **Product Branding (`assets/`):**
   - Original vector logo (`assets/omniaudio-logo.svg`), multi-resolution Windows icon (`assets/OmniAudio.ico`, 16/24/32/48/64/256 px PNG frames, `10,894` bytes), `256x256` mark (`assets/omniaudio-mark-256.png`), and `1280x640` social preview (`assets/omniaudio-social-preview.png`).
   - Integrated into `OmniAudio.Desktop.csproj`, `Setup.cs` / `Uninstall.exe`, `NotifyIcon`, and website favicons.

4. **Official Static Website (`docs/site/`):**
   - Target URL: `https://afrid995.github.io/OmniAudio/`
   - Zero-dependency semantic HTML/CSS (`index.html`, `styles.css`) following Unslop design principles with `prefers-color-scheme` light/dark support, skip-to-content link, real v0.5.0/v0.4.0 screenshots, downloads, shortcuts, troubleshooting/limitations, and version history.

5. **Repository Professionalization & Licensing Review:**
   - Added `CONTRIBUTING.md`, `SECURITY.md`, `.github/ISSUE_TEMPLATE/bug_report.yml`, `.github/ISSUE_TEMPLATE/feature_request.yml`, and `.github/PULL_REQUEST_TEMPLATE.md`; updated `README.md`, `CHANGELOG.md`, and `docs/USER_GUIDE.md`.
   - **Licensing Recommendation:** No `LICENSE` file exists in the repository; no license was added without maintainer approval. Recommending **MIT** or **Apache-2.0** for permissive distribution alongside the already-bundled `.NET 10` notices (`DOTNET-LICENSE.txt`, `DOTNET-THIRD-PARTY-NOTICES.txt`, `docs/DEPENDENCIES.md`).

---

## 2. Verification Results

| Check | Result |
| --- | --- |
| `scripts/build.ps1` & `scripts/test.ps1` | **PASS** (`972,993` core assertions, `20` DSP checks, `23` endpoint checks) |
| `scripts/build-production.ps1` & `scripts/test.ps1 -Production` | **PASS** |
| `scripts/build-desktop.ps1` & `scripts/package.ps1` | **PASS** (`OmniAudio-0.5.0-win-x64.zip`, `OmniAudio-Setup-0.5.0.exe`, `SHA256SUMS.txt`) |
| `OmniAudio.Desktop.exe --self-test` | **PASS** (`exit=0`, includes `SemVer`, pre-release filter, missing-asset, untrusted-URL, malformed JSON, `SHA256SUMS` Format-List parsing, hotkey & mini-player checks) |
| `OmniAudio.Desktop.exe --smoke-test` | **PASS** (`exit=0`) |
| `OmniAudio-Setup-0.5.0.exe --test-install` / `Uninstall.exe --test-uninstall` | **PASS** (`exit=0`, `existsAfterUninstall=False`) |
| Website asset & link integrity (`docs/site/index.html`) | **PASS** (all local images, favicons, and `styles.css` verified present) |
| Live GitHub Releases API (`https://api.github.com/repos/afrid995/OmniAudio/releases`) | **PASS** (`count=2`, `latest=v0.3.0`, `prerelease=True`) |

---

## 3. Remaining Boundaries & Limitations

- GitHub Actions workflows (`.github/workflows/ci.yml`, `release.yml`, `pages.yml`) are validated structurally and will execute on GitHub once committed and pushed with explicit authorization.
- Binaries and installer remain **unsigned validation builds** (not production-certified).
- Remaining v0.4.0 external gates (`30-minute`/`8-hour` unattended non-silent soaks, code signing, clean-VM install, assistive-technology audit) remain open.
