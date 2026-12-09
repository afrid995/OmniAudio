# Security Policy

## Supported Versions

OmniAudio is currently distributed as unsigned validation builds (`v0.2.0`–`v0.5.0`). Security fixes target the latest development branch (`main`).

## Security Model

- **Local Processing Only:** Core audio capture, DSP, profiles, and diagnostics run entirely offline on the user's machine.
- **Process Isolation:** Audio capture and rendering execute in an isolated `--engine` worker communicated over a same-user `NamedPipeServerStream`.
- **Update Verification:** The optional GitHub Releases update checker is disabled for automatic checks by default, enforces HTTPS to `github.com` / `*.githubusercontent.com`, and verifies downloaded installers against `SHA256SUMS.txt` before prompting the user to launch Setup.
- **No Silent Elevation or Drivers:** OmniAudio installs per-user under `%LocalAppData%\Programs\OmniAudio` and does not install kernel drivers or modify system-wide audio policy.

## Reporting a Vulnerability

Please report suspected security vulnerabilities privately to the repository maintainer via [GitHub Security Advisories](https://github.com/afrid995/OmniAudio/security/advisories) rather than opening a public issue. Include reproduction steps, affected version, and impact assessment.
