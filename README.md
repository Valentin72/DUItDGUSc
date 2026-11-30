<div align="center">

# 🎨 DUItDGUSc

**Dream User Interface Toolkit → DWIN DGUS II HMI Project Converter**

[![License: MIT](https://shields.io)](LICENSE)
[![.NET](https://shields.io)](https://microsoft.com)
[![UI Framework](https://shields.io)](https://avaloniaui.net)
[![Target](https://shields.io)](https://dwin-global.com)

[English](#-overview) • [Русский](#-обзор-проекта)

</div>

---

## 🌐 Overview & 🇷🇺 Обзор проекта

**DUItDGUSc** accelerates UI development for **DWIN (T5L / DGUS II)** displays / ускоряет разработку интерфейсов для дисплеев DWIN:

- **Visual Menu Designer / Визуальный конструктор меню** — streamlined configuration of screens and navigation without stock *DGUS Tool* routine.
- **Export to `DWprj.hmi` & `DWIN_SET` / Экспорт в формат `DWprj.hmi` и сборка `DWIN_SET`** — open directly in official *DGUS II* or flash via SD card.
- **Text-to-Menu & Transition Graph / Генерация из текста** — import screen hierarchies from DSL, Mermaid, or Markdown.
- **Flexible Screen Grid / Гибкая сетка** — custom grid layout (`Rows × Columns`) with `RowSpan` and `ColSpan` support.
- **Bilingual Interface (`🌐 EN / RU`) / Двуязычный интерфейс** — instant switching between English and Russian.
- **`1024×600` Demo Project / Готовый демо-проект** — sample 5-tab interface for **DMG10600K070_03WN** (*Splash / Voltmeter / Ammeter / Ohmmeter / Settings*).
- **Live Mirror / Живое зеркало** — real-time streaming of page switches (`0x0084`) and `VP` register values over **RS-485 (`115200`)** without reflashing.


## 📸 Hardware Preview / Фото на реальном дисплее

<div align="center">

![DWIN DMG10600K070_03WN Real Hardware](docs/images/real_display.jpg)

*`DMG10600K070_03WN` (`1024×600`, T5L / DGUS II) running exported `DWIN_SET` project*

</div>
### Quick Start

```bash
git clone https://github.com/Valentin72/DUItDGUSc.git
cd DUItDGUSc
dotnet run --project Duit.Studio/Duit.Studio.csproj
```

## 📄 License
Distributed under the **MIT License** — see [LICENSE](LICENSE).
