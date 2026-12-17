<p align="center">
  <img src="assets/logo.png" width="96" height="96" alt="DeskVolt Logo"/>
</p>

<h1 align="center">DeskVolt</h1>

<p align="center">
  <strong>极简、超低占用、纯本地的 Windows 无线外设电量控制台</strong><br/>
  单文件免安装 · 零外部依赖 · 零联网 · 托盘后台物理内存 ~2.5 MB
</p>

<p align="center">
  <a href="https://github.com/IMFFFFFFF/DeskVolt/releases/latest"><img src="https://img.shields.io/github/v/release/IMFFFFFFF/DeskVolt?style=flat-square&color=1677FF&label=Release" alt="Latest Release"/></a>
  <img src="https://img.shields.io/badge/Windows-10%20%2F%2011-0078D4?style=flat-square" alt="Windows 10/11"/>
  <img src="https://img.shields.io/badge/.NET%20Framework-4.8%20(Built--in)-512BD4?style=flat-square" alt=".NET Framework 4.8"/>
  <img src="https://img.shields.io/badge/Network-Zero%20Telemetry-1F7A48?style=flat-square" alt="Zero Network"/>
  <img src="https://img.shields.io/badge/License-MIT-blue?style=flat-square" alt="MIT License"/>
</p>

---

## 界面预览

### 完整桌面任务栏实景（Win11 / Win10 全适配 · 名称 / 圆环双样式 · 支持透明融入与左右停靠）

![DeskVolt 桌面任务栏实景](assets/desktop-preview.png)

### 主控制台（深色 / 浅色模式）

| 深色模式 | 浅色模式 |
| :---: | :---: |
| ![DeskVolt Dark](assets/screenshot-dark.png) | ![DeskVolt Light](assets/screenshot-light.png) |

---

## 为什么选择 DeskVolt？

很多无线鼠标、耳机、键盘和手柄需要各自安装臃肿的厂商驱动套件（动辄数百 MB 内存 + 后台常驻服务 + 账号登录），只为了看一眼剩余电量。

**DeskVolt** 用一个约 575 KB 的单文件 `.exe` 解决这件事：

- **跨品牌通用读取**：内置「通用蓝牙 / BLE GATT + 标准 HID + XInput 手柄 + 10+ 主流外设品牌 2.4G 私有协议」双层探测引擎，不绑定单一品牌。
- **极致轻巧低占用**：纯软件渲染（`RenderMode.SoftwareOnly`）、纯 Win32 托盘与颜色选择器（彻底脱离 WinForms）、事件驱动主题监听、隐藏到托盘清空视觉树并裁剪工作集，**后台常驻仅约 2.5 MB 物理内存**。
- **纯本地、零联网**：不会发起任何后台网络请求或遥测上传，所有设置、缓存与记录仅存储在本地。
- **本地实测自学习续航**：基于真实在线掉电段（EWMA 平滑，自动剔除充电/休眠/断联/长断档）独立学习每台设备的活跃耗电率，冷启动即给出保守参考时间，使用后自动校准为实测剩余可用时间。
- **不打扰、不额外费电**：全屏游戏时自动暂停后台轮询，对鼠标/耳机仅按设定间隔发送只读查询包，不强行唤醒休眠设备。
- **现代 Fluent 动效与桌面集成**：
  - 现代 Windows 11 Fluent 风格界面与 WinUI 3 动效曲线，支持 4 套强调色（曜石蓝 / 琥珀橙 / 薄荷绿 / 樱花粉）× 跟随系统 / 深色 / 浅色，同步 DWM 标题栏与圆角配色；
  - 可折叠侧栏、纯矢量图标与去冗余极简布局；
  - 动态系统托盘电池图标 + 圆角悬停电量与续航卡片 + 主题右键快捷菜单；
  - **任务栏电量条**（高度与任务栏图标 1:1 齐平）：
    - 支持 **名称 / 圆环** 双样式：圆环模式在纯矢量进度环内嵌入鼠标、耳机、键盘、手柄等外设图标并显示粗体百分比，两种样式均支持充电闪电标识；
    - 支持 **高对比 / 跟随主题 / 透明无底** 三种背景底板：透明模式直接融入任务栏，并自动感知 Windows 任务栏深浅色自适应高可读配色；
    - 支持 **自动 / 左侧 / 右侧** 自由停靠、仪表盘按单台设备独立切换显隐，以及长设备名通用精简；
  - 实时在线与待机设备区分计数，优先关注未充电的低电量活跃设备，避免关机/待机缓存抢占主焦点；
  - ATK / VXE / VGN 共享接收器 CID/MID 具体型号自动识别与休眠型号保持；
  - 充电用时记录、自定义设备改名、历史断联设备保留与单卡删除；
  - 可选 **开机自启**（默认关闭，无需管理员权限）：登录 Windows 时静默驻留托盘并自动拉起任务栏电量条，智能识别绿色版路径变动与系统「启动应用」禁用状态；
  - 「设备清单」支持按名称/VID:PID 即时筛选，一键复制诊断信息用于适配新设备。

---

## 支持设备与协议矩阵

### 1. 通用标准协议（不限品牌）
| 通道 / 协议 | 覆盖设备类型 | 说明 |
| :--- | :--- | :--- |
| **Windows 蓝牙电量属性** | 蓝牙耳机 / 鼠标 / 键盘 / 手柄 | 覆盖 AirPods、Sony、Bose、漫步者、罗技蓝牙等所有向系统上报电量的经典蓝牙与 BLE 设备 |
| **BLE GATT (`0x180F` / `0x2A19`)** | 蓝牙 LE 外设 | 系统属性未上报时的底层 BLE 电池服务直读兜底 |
| **标准 HID Battery (`0x06/0x20` & `0x85`)** | 标准 HID 无线外设 | 自动解析报告描述符，支持百分比、剩余/满电容量比值与充电标志 |
| **Windows XInput** | Xbox 及兼容无线手柄 | 通过系统原生 `xinput1_4.dll` 读取 4 档无线手柄电量 |

### 2. 主流品牌 2.4G 私有协议
| 品牌 | 协议通道 | 常见适配系列（含同方案衍生型号） |
| :--- | :--- | :--- |
| **Logitech 罗技** | HID++ 1.0 / 2.0 | G PRO X / Superlight / G915 X / MX 系列、Unifying / Bolt / Lightspeed 接收器（支持原生设备类型与固件名称读取、电压曲线及 G HUB 防串包） |
| **Razer 雷蛇** | 90 字节 Feature / 2.4G 中断 | Viper、DeathAdder、Basilisk、Cobra、Naga、BlackShark V2 Pro 2.4G 等 |
| **ASUS ROG / TUF** | `0x12/0x07` Feature / Output | ROG Delta / Cetra / Harpe / Gladius / Keris / Azoth / Falchion 等 |
| **SteelSeries 赛睿** | 2.4G HID | Arctis 1 / 7 / 7+ / 9 / Pro / Nova 3 / 5 / 7 / Pro / Elite、GameBuds、Aerox 3/5/9、Rival 3 / Gen 2 |
| **Corsair 海盗船** | Slipstream / V2 / Void / NXP | HS80 / HS80 Max、Virtuoso / SE / XT / Max、Void Elite / v2、Dark Core / M65 / M75 / SABRE v3、K65 PLUS / K63 |
| **HyperX 极度未知** | 2.4G HID | Cloud II (HP / Kingston)、Cloud II Core、Cloud Core、Cloud Alpha / Alpha 2、Cloud III / III S、Cloud Flight、Pulsefire Haste 2 |
| **Rapoo 雷柏** | `0xFF00` 5 大家族状态上报与只读触发 | VT0–VT9S 全系（含 V2 / Master / Air Max / VT2 RT / VT1·VT7 SE，无需常驻官方驱动）、MT550–MT770L / MT760PRO、M510、V700diy-75/87/98、A83 Air（含未知 `IN 19` 只读兜底） |
| **ATK / VXE / VGN / 达尔优 / Pulsar** | Nordic52 / Nordic54 / NearLink / Evision | ATK X1（含星闪版）/ F1 / A9 / Zero、VXE R1、VGN F1/F2、Zaopin、Scyrox、Dareu A950、Pulsar；ATK V75X / VGN N75·V87·V98Pro·V108 无线键盘 |
| **MCHOSE 迈从** | RealTek `0x11 0x06` / V2 `0x4D` / `0x83` / `AA 30` / `0x55` | L7 / M7 / A5 / A7 / K7 / G3 / G7 全系鼠标；G87 / K87 / G98 / G75 / K99 无线键盘；V9 Pro / V9 Turbo+ / X9 无线耳机 |
| **AULA / AJAZZ / SONiX 2.4G 键盘** | `0xFF60` `20 01` & `0xFF80` `AA 10` 只读协议 | 狼蛛（AULA F87 Pro V2C、F108 Pro 等）、黑爵（AJAZZ）、前行者（EWEADN）等 `0C45:FEFE / FEFC` 接收器 |
| **机械革命 / 狼蛛 / 多彩等公版 2.4G 鼠标** | `0xFF00` Feature `0x0C 01 20` 33 字节只读协议 | 机械革命 耀·M510、狼蛛 SC580se（`248D:5B5F`）、多彩 Delux M800 Pro（`248A:5B2F`）等同方案无线鼠标 |
| **Inphic 英菲克 / OM6239 / HS6209** | `0xFF0F` `0x0E` / `0x000A` 被动广播 / `0xFFB5` | 英菲克 A9 探索版 V2、INX SE、IN10、M1、F1S 及同方案 Acer / Trust / 绿联 2.4G 无线鼠标 |
| **Lamzu 兰族** | `0x83` Feature Report | Maya X、Inca 等 |

> 没有读到你的设备？打开软件左侧 **「清单」** 页，点击对应接口复制诊断信息，提交到 GitHub Issue 即可协助适配。

---

## 快速使用与命令行参数

前往 [Releases 最新版本](https://github.com/IMFFFFFFF/DeskVolt/releases/latest) 下载 `DeskVolt.exe` 双击直接运行（Windows 10/11 均自带 .NET Framework 4.8，无需额外安装任何运行时）。

支持的命令行参数：
- `--autostart` / `--minimized`：静默启动并直接驻留系统托盘（供开机自启使用；托盘关闭或不可用时自动回退显示主窗口）
- `--demo`：启动演示模式（内置跨品牌示例设备，不读写本机配置/缓存）
- `--dark` / `--light`：临时指定深色或浅色主题启动
- `--selftest`：运行全量内置单元测试（日志输出至 `%LOCALAPPDATA%\DeskVolt\logs\selftest.log`）
- `--dump`：导出当前 HID/蓝牙诊断快照到 `%LOCALAPPDATA%\DeskVolt\logs\hid-dump.txt`

---

## 从源码构建

无需 Visual Studio，仅需 Windows 10/11 自带的 PowerShell 与 .NET Framework 4.8 编译器：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

脚本会自动递归编译 `src/` 下全部 C# 5 源码，内嵌 `ui.xaml` 与多尺寸图标，输出单文件 `dist\DeskVolt.exe` 并强制执行 `--selftest`（全部通过才结束）。

---

## 本地数据与隐私

所有本地数据均保存在以下位置，卸载时直接删除即可：
- 配置文件（注册表）：`HKEY_CURRENT_USER\Software\DeskVolt`
- 开机启动项（仅在手动开启「开机自启」后写入）：`HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run`（值名 `DeskVolt`）
- 缓存、日志与记录：`%LOCALAPPDATA%\DeskVolt\`

## 开源协议

本项目基于 [MIT License](LICENSE) 开源；社区公开 HID 协议说明与致谢见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。
