# OrbitGate

**[English](README.md)** · **[Русский](README.ru.md)** · **[简体中文](README.zh-CN.md)**

Изолированный прокси-шлюз и лаунчер для Google Antigravity на Windows (C# / WPF). Проксирует трафик только для Antigravity без включения системного прокси Windows, блокирует утечки DNS/QUIC/WebRTC и поддерживает любые HTTP/SOCKS5 прокси.

![OrbitGate Demo](docs/media/orbitgate_demo.gif)

### Скриншоты
| Тёмная (AMOLED) | Светлая | Настройки |
| :---: | :---: | :---: |
| ![Тёмная](docs/media/og_dark.png) | ![Светлая](docs/media/og_light.png) | ![Настройки](docs/media/og_settings.png) |

## Возможности
- **Изолированный прокси**: трафик идёт через прокси только у Antigravity, системный прокси Windows не включается.
- **Защита от утечек**: автоматическая блокировка утечек DNS, QUIC и WebRTC.
- **Любые прокси**: `IP:PORT`, `IP:PORT:USER:PASS`, `http://`, `socks5://` + автопоиск локальных клиентов (v2rayN / Xray / Happ / Clash).
- **Обновлённый UI**: современный тёмный интерфейс Midnight Cyan/Violet, встроенный тест соединения и работа в трее.

## Сборка из исходников
Требуется Windows 10/11 и .NET SDK / MSBuild:
```powershell
.\build.ps1
```

## Лицензия
MIT — см. [LICENSE](LICENSE).
