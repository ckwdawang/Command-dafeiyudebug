---
title: 上位机串口通信 Demo — 从 0 搭建
aliases:
  - 串口Demo
  - SerialDemo
  - 上位机入门项目
tags:
  - 上位机
  - CSharp
  - WinForm
  - 串口通信
  - dotnet8
  - 项目笔记
created: 2026-11-16
updated: 2026-11-16
status: 进行中
current-milestone: M0
---

# 上位机串口通信 Demo — 从 0 搭建

> [!info] 项目定位
> 一个**自学型**上位机入门项目，目标不是做一个功能大而全的串口工具，而是**亲手走完上位机软件的完整链路**：
> 工程搭建 → UI 布局 → 串口通信 → 跨线程数据处理 → 异常与重连 → 协议解析 → 数据落库。
>
> 原则：**代码全部自己写**，文档和架构先想清楚。每一步只解决一个明确问题，能运行、能看到结果，再往下走。

---

## 1. 当前工程状态

| 项目 | 现值 | 说明 |
| --- | --- | --- |
| 工程类型 | `dotnet new console` 控制台 | `OutputType=Exe` |
| 目标框架 | `net8.0` | 纯控制台目标，无 Windows 桌面 API |
| 入口 | `Program.cs` → `Main()` 打印 Hello World | 无 `[STAThread]`、无 WinForms 初始化 |
| 依赖 | 无 | 未引用 `System.IO.Ports` |
| 本机 SDK | 8.0.423 / 9.0.306 / 10.0.103 | 多版本共存，靠 `TargetFramework` 锁定 |

**结论：这是一个裸控制台工程，离"能显示窗体"还差 3 处配置改造 + 1 个入口重写。**

---

## 2. 选型决策（含理由与放弃项）

### 2.1 UI 框架：WinForm ✅

| 维度 | WinForm | WPF | Avalonia |
| --- | --- | --- | --- |
| 上手成本 | ★☆☆☆☆ 拖控件即所得 | ★★★☆☆ XAML + 绑定 + MVVM | ★★★★☆ 同 WPF 且生态较小 |
| 界面表现 | 朴素，工控风 | 现代、可高度定制 | 同 WPF |
| 工业现场存量 | **极高**，绝大多数设备上位机是 WinForm | 中，多见于新项目 | 低 |
| 高 DPI | 需显式配置，一般 | 原生支持好 | 原生支持好 |
| 实时刷新性能 | 中（控件数量多时卡顿） | 较好（虚拟化） | 较好 |
| 调试直观性 | 强，属性即所见 | 弱，布局出错难定位 | 弱 |

**选择理由**：本项目核心矛盾是"**搞懂通信链路**"，不是"打磨界面"。WinForm 把界面成本压到最低，把注意力留给串口、线程、协议这三件真正难的事。且工业现场 90% 的存量代码是 WinForm，学了能直接迁移。

**放弃项记录**：
- WPF —— 数据绑定和 MVVM 会让入门阶段的调试路径变长（一个值不显示，要查 Binding、DataContext、INotifyPropertyChanged 三层）。等通信链路稳了再考虑迁。
- Avalonia —— 只有确定要跑 Linux / 麒麟工控机时才值得。当前是 Windows 单机，属于过度设计。

### 2.2 运行时：.NET 8（`net8.0-windows`）

| 维度 | .NET Framework 4.8 | .NET 8 |
| --- | --- | --- |
| 部署 | **系统自带**，Win10/11 免安装 | 需装运行时，或自包含发布（体积 ~70MB+） |
| 系统支持 | Win7 SP1 起 | **不支持 Win7**，Win10 1809+ |
| 语言特性 | C# 7.3 封顶 | C# 12 |
| 性能 | 一般 | 显著更好 |
| 长期维护 | 只修 bug，不加特性 | LTS，持续演进 |

**选择理由**：开发机已装 SDK 8/9/10，`net8.0` 是 LTS 且当前项目已锁定。C# 12 的可空引用、`async/await`、集合表达式对编写通信代码有明显收益。

> [!warning] 真实约束（务必记住）
> 如果这个 Demo 最终要**交付到产线工控机**，先确认目标机系统版本：
> - 若为 Win7 / Win10 早期版本 → 只能 `.NET Framework 4.8`，代码需回退 C# 7.3 语法。
> - 若为 Win10 1809+ 且不允许联网装运行时 → 用 `dotnet publish -r win-x64 --self-contained` 单文件发布，代价是包体变大、启动稍慢。
>
> 选型不是一锤定音，**部署环境才是最终裁判**。

### 2.3 串口库：`System.IO.Ports` ✅（备选 `SerialPortStream`）

> [!important] 关键认知
> `.NET Core 3.0` 之后，`System.IO.Ports` **已从 BCL 移出**，变成独立 NuGet 包。
> 控制台/WinForm 工程里直接 `using System.IO.Ports;` 会报"找不到类型"，**必须显式引用包**。
> 这是 .NET Framework 转 .NET 8 时最高频的踩坑点之一，与"代码写错了"无关，纯粹是依赖缺失。

| 方案 | 优点 | 缺点 |
| --- | --- | --- |
| `System.IO.Ports`（官方） | 微软维护、`SerialPort` 类与老代码 100% 兼容、API 简单 | `DataReceived` 事件在特定场景丢数据；USB 转串口**热拔插后不自恢复**；大流量下 `BytesToRead` 存在竞态 |
| `SerialPortStream`（第三方） | 独立接收线程 + 环形缓冲，事件更可靠；热插拔处理更好 | 多一个依赖，API 略有差异，社区资料少 |

**决策**：先用官方 `System.IO.Ports` 把链路跑通（学习价值高，能亲眼看到问题），到 M4 稳健性阶段如果确实撞上丢数据/热拔插问题，再评估替换。**不要在第一天就上第三方库** —— 你会不知道问题到底出在库上还是自己代码上。

### 2.4 工程形态：改造现有工程 ✅（而非新建）

已有 `SerialDemo.sln` + `.csproj` + `.vs/` 目录，改造只需改 3 个 csproj 属性 + 重写入口，比 `dotnet new winforms` 新建后搬 sln 更干净，也不会产生两个工程并存。

---

## 3. 分层架构

> [!tip] 一句话原则
> **UI 只管"显示"和"转发用户意图"，永远不直接碰 `SerialPort`。**
> 通信层只管"搬字节"，不关心界面上有几个框。

```mermaid
flowchart TD
    A["UI 层<br/>MainForm / 控件事件"] -->|"Open / Close / Send(byte[])"| B["通信层<br/>SerialPortService"]
    B -->|"RawDataReceived 事件 byte[]"| A
    B -->|"原始字节流"| C["协议层<br/>FrameParser（M5）"]
    C -->|"结构化帧 Frame"| D["存储/展示层<br/>日志、SQL Server（M5+）"]
    B -.->|"异常 / 状态变化"| E["日志层<br/>ILogger / 文件落盘"]
    A -.-> E
```

| 层 | 职责 | 不该做的事 |
| --- | --- | --- |
| **UI 层** `MainForm` | 布局、控件事件、状态显示、HEX/ASCII 切换 | 不写 `SerialPort` 对象，不做协议解析，不做 `Thread.Sleep` |
| **通信层** `SerialPortService` | 端口枚举、打开/关闭、参数校验、发送、接收、重连、异常上报 | 不引用任何 `System.Windows.Forms`（否则无法单元测试） |
| **协议层** `FrameParser` | 粘包/半包处理、帧头长度校验、校验和 | 不做 IO，纯内存计算（输入 `byte[]`，输出 `Frame`） |
| **模型** `SerialSettings` | 端口名、波特率、数据位、停止位、校验、流控 | 不含逻辑 |
| **工具** `HexConverter` | `byte[]` ↔ `"AA BB CC"` 互转 | 无状态，静态方法 |

**为什么要分层，而不是把所有代码塞进 `MainForm.cs`？**
串口助手 Demo 塞一起也能跑，但一旦要加"协议解析""双串口""定时轮询"，`MainForm` 会膨胀到几千行。更现实的原因是：**通信层不依赖 WinForms 就能单独测试** —— 你可以写个控制台工程直接调用 `SerialPortService` 验证收发，不必每次都点界面。

---

## 4. 线程模型（本项目最核心的知识点）

这是上位机新手 90% 的崩溃来源，必须一次讲透。

```mermaid
sequenceDiagram
    participant D as 串口设备
    participant SP as SerialPort(IO线程)
    participant SVC as SerialPortService
    participant Q as 队列 / BeginInvoke
    participant UI as UI线程(MainForm)

    D->>SP: 字节到达硬件缓冲
    SP->>SVC: DataReceived 事件<br/>（线程池线程，非 UI 线程！）
    SVC->>SVC: Read 出 byte[]，抛 RawDataReceived
    SVC->>Q: 投递数据
    Q->>UI: 切回 UI 线程后更新 TextBox
```

### 4.1 三条铁律

1. **`SerialPort.DataReceived` 运行在线程池线程上，不是 UI 线程。**
   在里面直接 `textBox.AppendText()` 会抛 `InvalidOperationException: 线程间操作无效`（Debug 模式必现；Release 下可能"侥幸不崩"但会随机卡死）。**不要依赖侥幸。**

2. **更新控件必须回到 UI 线程。** 两条路：

   | 方案 | 做法 | 适用 | 代价 |
   | --- | --- | --- | --- |
   | A. `Control.BeginInvoke` | 每收到一包就 `BeginInvoke` 一次刷新 | 低频（< 20 帧/秒）、初学者首选 | 高频时消息泵被淹没，界面卡顿甚至假死 |
   | B. **队列 + UI 定时器批量刷** | 接收线程只 `Enqueue`，UI 用 `System.Windows.Forms.Timer`（50~100ms）批量取出拼接一次 | **推荐**，高频/连续流场景 | 多一个定时器，显示有 ≤100ms 延迟 |

   > [!tip] 为什么推荐 B
   > 串口一次可能连续吐几十帧，A 方案会产生同样数量的 UI 消息，而 B 方案无论来多少数据，**每秒只刷 10~20 次界面**。这是"界面卡死"和"流畅"的分水岭。

3. **不要在 `DataReceived` 回调里调用 `Close()`。**
   `Close()` 内部会等待 IO 线程结束，而当前就在 IO 线程里 → **经典死锁，界面永久无响应**。
   正确做法：回调里只标记状态，`Close` 交给 UI 线程执行（或 `BeginInvoke` 延后）。

### 4.2 发送侧的注意事项

- `SerialPort.Write()` 是**同步阻塞**的。发大块数据（> 几 KB）且在 UI 线程调用 → 界面冻结。发送量上去后改用 `BaseStream.WriteAsync` 或放到后台任务。
- 发送前判断 `IsOpen`，且要**捕获 `IOException` / `InvalidOperationException`** —— 设备拔掉瞬间 `IsOpen` 仍可能为 `true`，写操作才抛异常。
- 发送与接收可能并发操作同一个 `SerialPort` 实例，加入 `lock` 保护是必要的（官方文档明确 `SerialPort` 非线程安全）。

---

## 5. 目录结构规划

```
SerialDemo/
├─ SerialDemo.sln
├─ SerialDemo.csproj          # net8.0-windows / WinExe / UseWindowsForms
├─ Program.cs                 # [STAThread] + ApplicationConfiguration.Initialize()
├─ Forms/
│   ├─ MainForm.cs            # 只放"界面行为"，不含通信细节
│   └─ MainForm.Designer.cs   # 设计器生成，禁止手写业务逻辑
├─ Services/
│   ├─ ISerialPortService.cs  # 接口：便于 mock 与替换实现
│   └─ SerialPortService.cs    # SerialPort 封装，唯一持有 SerialPort 的地方
├─ Protocols/                 # M5 再建
│   └─ FrameParser.cs
├─ Models/
│   └─ SerialSettings.cs      # 端口参数值对象
├─ Common/
│   ├─ HexConverter.cs        # HEX 与 byte[] 互转
│   └─ AppLogger.cs           # 简易日志（先内存，后落盘）
├─ docs/
│   └─ 上位机串口Demo-从0搭建.md   # 本文件
├─ AGENTS.md
└─ CLAUDE.md
```

> [!note] 为什么先建 `ISerialPortService` 接口
> 界面早期直接 `new SerialPortService()` 也能跑，但接口把"界面依赖什么"这一契约固定下来。后面换 `SerialPortStream`、或写假数据模拟器（不接硬件也能调界面）时，UI 层一行都不用改。**上位机开发里，能脱离硬件调试是一种核心竞争力。**

---

## 6. 里程碑（每步都可独立验证）

| 阶段 | 目标 | 验收标准 | 状态 |
| --- | --- | --- | --- |
| **M0 工程改造** | 控制台 → WinForm 可运行空窗体 | F5 弹出空白窗体，标题 `SerialDemo` | ✅ 11-16 |
| **M1 界面骨架** | 分区布局完成，**不接任何逻辑** | 拉伸比例正确、无重叠、运行 0 报错 | ✅ 11-16 |
| **M2 端口管理** | 串口枚举 + 打开/关闭 + 状态栏 | 见下方子步骤 | ✅ 11-21 |
| ├ M2.1 参数数据源 | 六个下拉框填选项 + 端口枚举 | 下拉框有值；能列出本机 COM 口；无串口时不崩 | ✅ 11-17 |
| ├ M2.2 值对象 | `SerialSettings`：只读属性 + 构造校验 | 非法参数（空端口名、StopBits.None）构造时即被拒 | ✅ 11-20 |
| ├ M2.3 通信服务 | `ISerialPortService` + `Open/Close` 实现 | 能开关本机端口；失败时异常类型可区分 | ✅ 11-20 |
| ├ M2.4 按钮接线 | `btnOpen` 承担打开/关闭 + 控件状态互斥 | 打开后配置区禁用、按钮变「关闭串口」 | ✅ 11-21 |
| └ M2.5 状态栏联动 | 连接状态与端口参数实时显示 | 状态栏随连接变化；异常时给出明确提示 | ✅ 11-21 |
| **M3 收发闭环** | 发送框 → 设备 → 接收框 | 见下方子步骤 | ✅ 12-07 |
| ├ M3.0 发送接口 | 接口补 `Write(byte[])` + 实现 | 能向已打开端口写入字节，未打开时抛异常 | ✅ 11-25 |
| ├ M3.1 发送接线 | 发送框 → 文本/HEX 转换 → `Write` | 点发送后设备收到正确字节 | ✅ 12-07 |
| ├ M3.2 接收上屏 | `DataReceived` → 队列 → UI Timer → `txtReceive` | 后台线程数据不崩、不丢、可连续追加 | ✅ 12-07 |
| ├ M3.3 显示格式 | ASCII / HEX / 时间戳 / 自动滚动 | 同一包数据在两种模式下显示均正确 | ✅ 12-07 |
| └ M3.4 计数与清空 | 收发字节计数、清空、保存日志 | 状态栏计数与实际收发量一致 | ✅ 12-07 |
| **M4 稳健性** | 异常处理、掉线检测、日志、性能 | 运行中拔掉 USB 转串口，程序不崩、可恢复 | ✅ 12-07 |
| ├ M4.1 掉线检测 | 每秒核对系统端口列表 | 拔线后 1 秒内状态栏提示断线 | ✅ 12-07 |
| ├ M4.2 高频接收优化 | `ConcurrentQueue` + 50ms UI Timer 批量刷新 | 高频数据下界面不卡、消息泵不被淹没 | ✅ 12-07 |
| └ M4.3 日志与配置持久化 | log4net 落盘 + JSON 参数记忆 | 重启后恢复上次的端口与显示选项 | ✅ 12-07 |
| **M5 协议与存储** | 帧解析 + SQL Server 入库 | — | ⏸ 不实施 |

> [!note] M5 为什么不实施
> M5 的"协议帧解析 + 数据库入库"属于**专用数据采集上位机**的能力，不是通用串口调试助手的必要功能。而且它需要两个前置条件才能落地：① 目标设备的协议规格（帧头、长度域、校验方式、字段定义）；② 可用的 SQL Server 实例与表结构。
> 在没有具体设备协议的情况下强行实现，只能编造报文格式——那比不做更糟。等接入真实设备时再单独开一个 `Protocols/` 阶段，届时 `FrameParser` 可以基于 `DataReceived` 抛出的 `byte[]` 直接接入，不需要改动现有架构。

> [!note] 为什么 M2 / M3 被拆成子步骤
> 原计划的"M2 端口管理"一句话跨了 UI、模型、服务、异常四层，实际做下来必然要拆。拆分的判据是：**每个子步骤都能独立跑起来看一眼**。M2.4 的验收物是"点一下按钮界面变了"，M3.2 的验收物是"设备发来的字出现在屏幕上"——都能当场看到，不用等整个阶段做完。

> [!tip] M1 的关键纪律
> **M1 阶段绝对不要写任何通信代码。** 新手最常见的失败模式是"界面和逻辑一起写"，一旦界面出了问题，无法判断是布局错还是线程错。先把静态界面钉死，再逐步接入。

---

## 6.1 成品功能清单

| 功能区 | 已实现的能力 |
| --- | --- |
| **端口管理** | 自动枚举本机串口、按端口号数字排序（COM2 在 COM10 前）、手动刷新、插拔后保持原选中项；无串口时显示占位提示且不崩溃 |
| **参数配置** | 波特率（9600~921600）/ 数据位（5~8）/ 停止位（1、1.5、2）/ 校验位（None/Odd/Even/Mark/Space）/ 流控（None/XOnXOff/RTS-CTS/组合）；`StopBits.None` 已在数据源层过滤 |
| **连接控制** | 单按钮打开/关闭切换；失败按异常类型分别提示（被占用 / 不存在 / 参数非法）；打开后配置区与刷新按钮全部锁定，防止"界面参数与实际不符" |
| **数据发送** | ASCII / HEX 双模式；HEX 容错解析（空格、逗号、分号、短横线分隔，`0x` 前缀，大小写混写）；非法输入给出具体原因而非崩溃；定时发送（10~60000ms，失败自动停）；`Ctrl+Enter` 快捷发送 |
| **数据接收** | 后台 IO 线程只入队，UI 线程 50ms 批量刷新上屏；ASCII / HEX 显示切换；可选时间戳（毫秒精度）；自动滚动开关；接收区超过 60 万字符自动裁剪头部 |
| **统计与日志** | 收发字节计数（B/KB/MB 自适应）；界面运行日志带毫秒时间戳；一键保存接收内容为 txt；log4net 按日期滚动落盘到 `Logs/` |
| **稳健性** | 每秒核对系统端口列表，USB 转串口被拔后 1 秒内提示断开并复位界面；发送遇 `IOException` 自动判定掉线；退出时释放串口句柄并保存配置 |
| **编码选择** | UTF-8 / GBK / ASCII 三选一，同时作用于发送编码与接收解码；选 ASCII 且内容含非英文字符时，发送前会提示确认，避免中文被静默替换成 `?` |
| **发送历史** | 最近 50 条成功发送自动记录（含当时的 HEX/ASCII 模式），独立存放在 `send-history.json`；下拉选中即回填发送框并自动切换模式；相同内容自动去重并置顶 |
| **指令扩展表** | 右侧滑出浮层面板，默认 20 行指令表：每行独立 HEX/文本模式、单独发送、自动顺序编号、独立延时（默认 1000ms）；双击「字符串」写备注并**直接显示为该行发送按钮的文字**（未填则显示「发送」）；支持按设定轮次循环发送非空行；底部 +/− 增删行；左边缘可拖拽调宽 340~900px；配置独立存 `commands.json` |
| **Modbus RTU 调试器** | 独立窗体（共用主界面串口）：03/04 读寄存器、06 写单个寄存器；遍历 1~247 扫描从站地址（可取消，约 25 秒）；请求/响应原始帧 HEX 展示；异常响应翻译成中文。不依赖寄存器点表 |
| **通用数据点表** | 独立窗体：按点位配置（地址/名称/类型/系数/偏移/单位/字节序）显示物理量；支持 6 种数据类型 × 4 种字节序；地址相邻自动合并读请求；点表存 `points.json` 可导入导出；内置模拟模式与解码自检。换设备只换配置不改代码 |
| **配置持久化** | 端口、五组参数、四个显示开关、定时间隔、文本编码全部记忆到 `%AppData%\SerialDemo\config.json`，下次启动自动恢复 |

### 使用要点

1. **先选端口再点「打开串口」**——打开后参数区会锁死，改参数需先关闭
2. **HEX 发送**：勾选「HEX发送」后输入 `AA 55 01`、`aa5501`、`0xAA,0x55` 均可；字符个数必须成对
3. **自发自收验证**：装 com0com 建一对虚拟串口（如 COM9↔COM10），本程序开一端、串口助手开另一端
4. **定时发送**：先填好内容再勾选「定时发送」，间隔从右侧数字框读取，运行中可随时调整
5. **编码选择**：配置区最右侧的「编码」同时影响发送与接收。接国内设备常用 GBK；纯英文指令可用 ASCII（中文会变 `?`，程序会先提示确认）
6. **历史记录**：发送成功的内容自动进「发送历史」下拉，最多 50 条；选中即回填，HEX 项带 `[HEX]` 前缀并自动勾选「HEX发送」
7. **日志位置**：程序目录下 `Logs\SerialAssistant.log{日期}`；配置与历史在 `%AppData%\SerialDemo\`

---

## 7. 关键坑位清单（踩之前先看一遍）

| # | 坑 | 现象 | 正确做法 |
| --- | --- | --- | --- |
| 1 | 只改 `TargetFramework` 没加 `UseWindowsForms` | `using System.Windows.Forms;` 报错 / 找不到 `Form` | csproj 三个属性一起改：`TargetFramework=net8.0-windows`、`UseWindowsForms=true`、`OutputType=WinExe` |
| 2 | .NET 8 找不到 `SerialPort` | CS0246 类型或命名空间不存在 | `dotnet add package System.IO.Ports` |
| 3 | 跨线程改控件 | Debug 下抛"线程间操作无效" | `BeginInvoke` 或队列 + Timer（见 §4） |
| 4 | 在 `DataReceived` 里 `Close()` | 界面永久卡死，进程不退出 | 回调内只置标志，Close 回 UI 线程 |
| 5 | `ReceivedBytesThreshold` 保持默认 1 | 每来 1 字节触发一次事件，CPU 飙高 | 视协议调整（如 >= 帧长），或改用队列累积 |
| 6 | USB 转串口热拔插 | 不重连，`IsOpen` 仍为 true，写入抛 `IOException` | 捕获异常 → `Dispose` 旧对象 → 重建 → 重试打开 |
| 7 | 中文乱码 | 收到的汉字全是问号 | 明确 `Encoding`（GB2312 需注册 `CodePagesEncodingProvider`） |
| 8 | 高 DPI 界面模糊 | 125% 缩放下字体发虚 | 在入口设置 `ApplicationHighDpiMode = PerMonitorV2`，或加 `app.manifest` |
| 9 | 手改 `Designer.cs` | 设计器打不开 / 布局错乱 | 设计器生成的文件只由设计器改，业务代码写另一个 partial 文件 |
| 10 | 波特率非标准值 | 下拉框选不到 256000 等 | `DropDownStyle=DropDown` 允许手输，代码里 `int.TryParse` 校验 |
| 11 | 关闭窗体未释放串口 | 端口被占用，再次打开失败 | `FormClosing` 里 `Close()` + `Dispose()`，并用 `try/finally` |
| 12 | 用 `Thread.Sleep` 轮询接收 | 界面假死 | 用事件驱动或 `async/await` |

---

## 8. 面试/复盘向术语表

| 术语 | 一句话解释 |
| --- | --- |
| **波特率** | 每秒传输的码元数，串口常用 9600 / 115200。收发双方必须一致 |
| **数据位 / 停止位 / 校验位** | 一帧的格式三要素，典型组合 `8-N-1`（8 数据位、无校验、1 停止位） |
| **流控（RTS/CTS、XON/XOFF）** | 防止发送方压垮接收方的握手机制，短距离调试通常关闭 |
| **HEX 显示** | 把字节按十六进制展示（`0x41` → `41`），调试二进制协议必备 |
| **粘包 / 半包** | 一次 `Read` 可能读到半帧，也可能读到多帧，必须由协议层按帧头长度重新切分 |
| **帧头 / 帧尾 / 校验和** | 自定义协议的定界与校验手段，常见 `AA 55` 帧头 + CRC16 |
| **COM 口** | Windows 对串口的逻辑命名，USB 转串口会动态分配（COM3、COM7…），换 USB 口可能变号 |
| **DTR / RTS** | 串口控制线，某些设备（如 Arduino）依赖 DTR 复位 |

---

## 9. 相关笔记

- [[M1-界面布局要点]]（待建）
- [[M2-串口枚举与打开关闭]]（待建）
- [[M3-收发与HEX显示]]（待建）
- [[M4-异常与重连]]（待建）

---

## 10. 变更记录

| 日期 | 内容 |
| --- | --- |
| 2026-11-16 | 建立文档；确定 WinForm + .NET 8 + System.IO.Ports 选型；规划 M0–M5 里程碑 |
| 2026-11-17 | M2.1 完成：六个下拉框数据源 + 端口枚举（含 `StopBits.None` 过滤、端口号数字排序） |
| 2026-11-20 | M2.2 / M2.3 完成：`SerialSettings` 值对象、`SerialPortService` 的 Open/Close；接口改为 `void` + 抛原始异常 |
| 2026-11-21 | M2 阶段完成：按钮互斥、状态栏联动、`FormClosing` 释放串口；实测验证 COM3 开关流程 |
| 2026-11-25 | M3.0 完成：接口补 `Write(byte[])` 并实现（lock 保护、未打开抛异常、四类异常分支） |
| 2026-12-07 | M3 / M4 全部完成：发送（ASCII/HEX/定时/Ctrl+Enter）、接收（队列 + 50ms 批量刷新）、显示格式切换、收发计数、保存日志、掉线检测、配置持久化；新增 `Common/HexConverter`、`Common/AppConfig`；M5 标记为不实施 |
| 2026-12-07 | 补充：新增文本编码选择（UTF-8 / GBK / ASCII）与发送历史（独立 `send-history.json`，最多 50 条，带模式标记与去重） |
| 2026-12-09 | 新增「指令扩展表」：右侧滑出浮层，多行指令（HEX/文本、单发、顺序、延时）+ 轮次循环发送 + 行备注 + 拖拽调宽；配置独立存 `commands.json`；浮层不参与 Dock 布局，接收区不受影响 |
| 2026-12-09 | 调整：行备注改为**直接作为发送按钮文字**（未填时显示「发送」），便于一眼识别每行用途；按钮列 56→118px，面板默认宽度 460→520px |
| 2026-12-09 | **M5 第一步**：新增 Modbus RTU 调试器（独立窗体）+ `Protocols/` 协议层（`ModbusCrc16` / `ModbusFrame` / `ModbusMaster` / `ModbusResponse`）。支持 03/04/06 功能码、从站地址扫描（可取消）、异常码中文解析。实测请求帧 `01 03 00 00 00 01 84 0A` CRC 正确 |
| 2026-12-09 | **M5 第二步**：新增通用数据点表（独立窗体）+ `ModbusValueDecoder` / `ModbusPointTable`。6 种数据类型 × 4 种字节序、系数与偏移换算、地址相邻自动合并读请求、点表 JSON 导入导出、模拟模式、启动自检。**踩坑**：`raw = type switch { uint, int, float }` 会被编译器推断为 `float`，导致 32 位整数超 2^24 丢精度（305419896 → 305419904），改为 `switch` 语句逐分支赋值 |
