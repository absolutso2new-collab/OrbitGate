# OrbitGate

**[English](README.md)** · **[Русский](README.ru.md)** · **[简体中文](README.zh-CN.md)**

适用于 Windows 的 Google Antigravity 隔离代理网关与启动器（C# / WPF）。仅代理 Antigravity 流量，不修改 Windows 系统代理，自动拦截 DNS/QUIC/WebRTC 泄漏，并支持任意 HTTP/SOCKS5 代理。

![OrbitGate Demo](docs/media/orbitgate_demo.gif)

### 界面截图
| 深色模式 | 浅色模式 | 设置 |
| :---: | :---: | :---: |
| ![深色](docs/media/og_dark.png) | ![浅色](docs/media/og_light.png) | ![设置](docs/media/og_settings.png) |

## 功能特性
- **隔离代理路由**：仅针对 Antigravity 走代理，不影响系统其他软件。
- **防泄漏保护**：自动阻止 DNS、QUIC 与 WebRTC 泄漏。
- **全格式代理支持**：支持 `IP:PORT`、`IP:PORT:USER:PASS`、`http://`、`socks5://` 及本地代理自动检测。
- **全新深色界面**：Midnight Cyan/Violet 视觉风格、内置网络测速与托盘低占用运行。

## 从源码构建
```powershell
.\build.ps1
```

## 许可证
MIT — 详见 [LICENSE](LICENSE).
