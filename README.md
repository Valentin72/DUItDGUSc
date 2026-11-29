<div align="center">

# 🎨 DUItDGUSc

**Dream User Interface Toolkit → DWIN DGUS II HMI Project Converter**

*Design interfaces for DWIN (T5L / DGUS II) displays as code — with a 1:1 PC simulator, live serial mirror over UART/RS-485, bilingual UI (`EN / RU`), and 1-click `DWIN_SET` export.*

[![License: MIT](https://shields.io)](LICENSE)
[![.NET](https://shields.io)](https://microsoft.com)
[![UI Framework](https://shields.io)](https://avaloniaui.net)
[![Target](https://shields.io)](https://dwin-global.com)

[English](#-overview) • [Русский](#-обзор-проекта)

</div>

---

## 🌐 Overview

**DUItDGUSc** provides a fast **UI-as-Code & Visual Grid** workflow for DWIN DGUS II displays:
* **Text & Grid Designer:** Define screens, navigation tabs (`Tab1..Tab5`, `L1..L5`, `R1..R5`), and basic widgets in JSON/YAML or edit them visually on a grid.
* **Bilingual Studio (`🌐 EN / RU`):** Switch both the Workbench UI and the included 5-tab `1024×600` (**DMG10600K070_03WN**) demo project between English and Russian on the fly.
* **Live Serial Mirror:** Sync active pages (`0x0084`), `VP` variables, and control states to a physical DWIN display over UART / RS-485 (`115200 baud`) in real time without reflashing the SD card.
* **1:1 `DWIN_SET` Export:** Automatically generates `32.icl`, `40.icl` state sprites, `13TouchFile.bin`, `14ShowFile.bin`, `22_Config.bin`, and `vp_binding_map.csv`.

## 🇷🇺 Обзор проекта

**DUItDGUSc** ускоряет разработку интерфейсов для дисплеев **DWIN (T5L / DGUS II)** без рутины штатного *DGUS Tool*:
* **Интерфейс из текста и редактор сетки:** описывайте экраны, вкладки и базовые виджеты в JSON/YAML или правками на сетке.
* **Двуязычный интерфейс (`🌐 EN / RU`):** мгновенное переключение языка студии и демонстрационного 5-вкладочного проекта под экран **DMG10600K070_03WN (`1024×600`)** (Заставка / Вольтметр / Амперметр / Омметр / Настройки).
* **Живое зеркало (Live Mirror):** трансляция переключения экранов (`0x0084`) и значений `VP` на физический экран DWIN по UART / RS-485 (`115200`) в реальном времени без перезаписи SD-карты.

## 📄 License

Distributed under the **MIT License** — see [LICENSE](LICENSE).