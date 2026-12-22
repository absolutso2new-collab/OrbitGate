# OrbitGate

**[English](README.md)** · **[Русский](README.ru.md)** · **[简体中文](README.zh-CN.md)**

Isolated proxy gateway & launcher for Google Antigravity on Windows (C# / WPF). Routes traffic strictly for Antigravity without enabling a system-wide Windows proxy, blocks DNS/QUIC/WebRTC leaks, and supports HTTP/SOCKS5 proxies with auto-detection.

![OrbitGate Demo](docs/media/orbitgate_demo.gif)

### Screenshots
| Dark (AMOLED) | Light | Settings |
| :---: | :---: | :---: |
| ![Dark](docs/media/og_dark.png) | ![Light](docs/media/og_light.png) | ![Settings](docs/media/og_settings.png) |

## Features
- **Isolated Proxy Routing**: proxies only Antigravity traffic without touching your system proxy settings.
- **Leak Protection**: blocks DNS, QUIC, and WebRTC leaks automatically.
- **Any Proxy Format**: supports `IP:PORT`, `IP:PORT:USER:PASS`, `http://`, and `socks5://` (plus local auto-detect for Clash/v2rayN/Xray/Happ).
- **Modern Redesigned UI**: clean Midnight Cyan/Violet interface, live connection tester, and tray mode with minimal CPU/RAM usage.

## Build from Source
Requires Windows 10/11 and .NET SDK / MSBuild:
```powershell
.\build.ps1
```

## License
MIT — see [LICENSE](LICENSE).
