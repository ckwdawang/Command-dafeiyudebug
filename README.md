# 串口调试大肥鱼

一个用 **C# + WinForm + .NET 8** 编写的 Windows 串口调试助手，覆盖从端口枚举、参数配置，到收发显示、掉线检测、配置持久化的完整链路。

> 项目源于一次"从零手写上位机"的实践，代码分层与文档都按工业上位机的习惯组织，可作为串口类上位机的起步模板。

![界面截图](docs/images/screenshot.png)

## 功能特性

| 模块 | 能力 |
| --- | --- |
| **端口管理** | 自动枚举本机串口、按端口号数字排序（COM2 在 COM10 前）、手动刷新、插拔后保持原选中项 |
| **参数配置** | 波特率 9600~921600 / 数据位 5~8 / 停止位 1、1.5、2 / 校验位 5 种 / 流控 4 种 |
| **文本编码** | UTF-8 / GBK / ASCII，同时作用于发送编码与接收解码 |
| **数据发送** | ASCII 与 HEX 双模式、定时发送（10~60000ms）、`Ctrl+Enter` 快捷发送、发送历史（50 条） |
| **指令扩展表** | 右侧滑出面板承载多行指令表：每行独立 HEX/文本、单独发送、自动顺序编号、独立延时；双击可给行命名，**名称直接显示为该行发送按钮的文字**；支持按设定轮次循环发送，可选**等应答模式**（发一条等响应或超时再发下一条，适配 RS485 半双工）；可拖拽调宽。浮层覆盖式布局，不改变接收区 |
| **Modbus RTU 调试器** | 独立窗体：支持 03/04 读寄存器、06 写单个寄存器；一键扫描 1~247 从站地址（可随时取消）；请求/响应原始帧以 HEX 展示，异常响应自动翻译成中文。**不依赖寄存器点表**，用于设备接入初期摸清地址分布 |
| **通用数据点表** | 独立窗体：按点位配置（地址/名称/类型/系数/偏移/单位/字节序）实时显示物理量。支持 `UInt16`/`Int16`/`UInt32`/`Int32`/`Float32`/`Bit` 六种类型与四种字节序；点表存 `points.json`，**换设备只换配置不改代码**；内置模拟模式与解码自检，无设备也能验证 |
| **数据接收** | ASCII / HEX 显示切换、毫秒时间戳、自动滚动、超长自动裁剪 |
| **统计与日志** | 收发字节计数（B/KB/MB 自适应）、保存接收内容为 txt、log4net 按日滚动落盘 |
| **稳健性** | 掉线检测、异常分类提示、退出释放串口句柄 |
| **持久化** | 界面参数与发送历史分别落盘，下次启动自动恢复 |

## 环境要求

| 用途 | 要求 |
| --- | --- |
| 运行 | Windows 10 1809+ / Windows 11，需 .NET 8 Desktop Runtime |
| 开发 | .NET 8 SDK、Visual Studio 2022（勾选「.NET 桌面开发」工作负载） |

> 不支持 Windows 7。若目标工控机是 Win7，需降级到 .NET Framework 4.8 并调整语法（`record`、`switch` 表达式、可空引用等特性不可用）。

## 快速开始

### 克隆与运行

```bash
git clone git@github.com:ckwdawang/Command-dafeiyudebug.git
cd Command-dafeiyudebug
dotnet run
```

### 发布为单文件

```bash
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

输出位于 `bin/Release/net8.0-windows/win-x64/publish/`，可直接拷贝到未安装运行时的机器上运行。

## 打包分发

### 绿色版（推荐，目标机器无需装运行时）

```bash
dotnet publish -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true ^
  -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true
```

产物为单个 `SerialDemo.exe`（约 70 MB），双击即用。体积来自内嵌的 .NET 运行时，压缩包里再压只能到约 64 MB（exe 内部已是压缩状态）。

> 首次启动约 2~3 秒：单文件需要先把运行时解压到临时目录。自包含单文件也更容易被杀毒软件的启发式引擎误报，可加白名单。

### 框架依赖版（体积小，需装运行时）

```bash
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true
```

约 3 MB，要求目标机器安装 [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)。

### 安装包

`installer/setup.iss` 是 Inno Setup 脚本，编译后生成带开始菜单、卸载项的安装程序：

1. 先执行上面的自包含发布命令
2. 安装 [Inno Setup 6](https://jrsoftware.org/isdl.php)
3. 用 Inno Setup Compiler 打开 `installer/setup.iss`，点 Build → Compile
4. 产物在 `dist\SerialDebugFish_Setup_v1.0.0.exe`

脚本里 `PrivilegesRequired=lowest`，普通用户即可安装到自己的目录，不需要管理员权限。

### 配置与日志位置

发布版把日志写到 `%AppData%\SerialDemo\Logs\`，**不依赖程序目录的写权限**，因此装到 `C:\Program Files` 也能正常记录。详见 [docs/发布说明.md](docs/发布说明.md)。

> 完整发版流程（版本号规则、发布前检查、打包参数、上传与验证、踩坑清单）见 [docs/发布流程.md](docs/发布流程.md)。

## 使用说明

1. 选择端口与参数，点击「打开串口」
2. 在发送区输入内容，点「发送」或按 `Ctrl+Enter`
3. 勾选「HEX发送」时，`AA 55 01`、`aa5501`、`0xAA,0x55` 等写法都能正确解析
4. 勾选「定时发送」后按设定间隔重复发送，发送失败会自动停止并取消勾选
5. 「发送历史」下拉可回填历史指令，HEX 项带 `[HEX]` 前缀并自动切换模式
6. 点「指令扩展表」打开右侧面板，逐行填入指令后可勾选「循环发送」按顺序批量执行；双击「字符串」单元格给该行命名，名称会显示在发送按钮上

### 指令扩展表

点击发送区右侧的「指令扩展表」按钮，从右侧滑出一个多行指令面板（再次点击变「隐藏」并收起）。

| 列 | 说明 |
| --- | --- |
| HEX发送 | 该行按十六进制解析（如 `AA 55 01`），不勾选则按当前编码发文本 |
| 字符串 | 指令正文；**双击可写行备注，备注会直接显示为该行发送按钮的文字**（如「握手」），未填时按钮显示「发送」 |
| 发送 | 单独发送这一行，不受循环影响 |
| 顺序 | 自动编号，指示发送先后 |
| 延时(ms) | 该行发送完成后等待多久再发下一行，默认 1000 |

- 勾选「循环发送」并设定轮次后，按顺序执行所有非空行，发满指定轮次自动停止
- **「等应答」模式**：勾选后每条指令发出后先等从站回应，收到数据立即推进，超时（默认 500ms，可调）则记一笔并继续下一条。**RS485 半双工总线务必开启**——不开时若设备响应慢于行延时，双方会同时驱动总线导致数据互相破坏
- 串口断开或某行发送失败会自动终止循环，并在接收区留下记录
- 面板左边缘可拖拽调宽（340~900px）；浮层覆盖在数据区右侧，配置区与状态栏保持完整可见
- 底部 `+` / `−` 增删配置行，初始 20 行，改动退出时自动保存

### Modbus RTU 调试器

点击发送区的「Modbus」按钮打开独立窗体（与主界面共用同一个串口，需先打开串口）。

| 功能 | 说明 |
| --- | --- |
| 手动请求 | 填从站地址、功能码（03 读保持 / 04 读输入 / 06 写单个）、起始地址、数量或写入值 |
| 地址扫描 | 遍历 1~247 逐个试探，收到任意合法响应即判定该地址存在；RS485 半双工只能串行扫，约 25 秒，可随时取消 |
| 原始帧显示 | 请求帧与响应帧按 HEX 展示，便于与设备手册对照 |
| 异常解析 | 设备返回 `0x8x` 异常响应时，自动翻译（如「非法数据地址 (02)」） |

请求帧示例：从站 1、读 1 个保持寄存器 → `01 03 00 00 00 01 84 0A`

### 通用数据点表

点击发送区的「点表」按钮打开。这是把工具从"调试器"升级为"通用采集工具"的关键——**点位含义靠配置，不靠改代码**。

| 列 | 说明 |
| --- | --- |
| 地址 | 寄存器起始地址 |
| 类型 | `UInt16` / `Int16` / `UInt32` / `Int32` / `Float32` / `Bit` |
| 系数 / 偏移 | 物理量 = 原始值 × 系数 + 偏移 |
| 字节序 | `ABCD`（大端，最常见）/ `BADC` / `CDAB` / `DCBA`，仅 32 位类型有效 |
| 位号 | `Bit` 类型取第几位（0~15） |
| 当前值 / 原始值 | 运行结果，原始值用于对照 |

- 地址相邻的点位会自动合并成一次读请求，减少总线往返
- 点表存 `%AppData%\SerialDemo\points.json`，支持导入/导出，换设备只换文件
- **模拟模式**：勾选后不读串口，用程序生成的波动数据演示，无设备也能验证解析逻辑
- **解码自检**：启动时用已知向量验证六种类型 × 四种字节序，结果显示在底部状态栏

### 自发自收验证

开发机只有一个串口时，可安装 [com0com](https://sourceforge.net/projects/com0com/) 创建一对虚拟串口（如 COM9 ↔ COM10），本程序开一端、任意串口助手开另一端互发数据。

## 项目结构

```
SerialDemo/
├─ Program.cs                 入口，含 log4net 初始化
├─ Forms/                     界面层：MainForm.cs（行为） + MainForm.Designer.cs（布局）
├─ Services/                  通信层：ISerialPortService / SerialPortService
├─ Protocols/                 协议层：ModbusCrc16 / ModbusFrame / ModbusMaster / ModbusValueDecoder / ModbusPointTable（不引用 WinForms）
├─ Models/                    SerialSettings 值对象（只读属性 + 构造校验）
├─ Common/                    HexConverter / AppConfig / SendHistory / CommandTableConfig
├─ docs/                      项目笔记与界面截图
└─ log4net.config             日志配置
```

**分层约定**：`Services/` 与 `Common/` 不引用 `System.Windows.Forms`，可脱离界面独立测试；只有 `SerialPortService` 允许 `new SerialPort()`，界面层不直接持有串口对象。

## 技术实现要点

- **接收线程模型**：`DataReceived` 在串口 IO 线程触发，回调内**只做 `ConcurrentQueue.Enqueue`**；UI 线程用 50ms 定时器批量出队刷新。界面刷新频率与数据量解耦——来 1000 包和来 1 包，界面都是每秒刷 20 次。
- **掉线检测**：USB 转串口被拔掉后 `SerialPort.IsOpen` **仍返回 true**，单靠它判断不出来。改为每秒核对 `SerialPort.GetPortNames()`，端口从系统列表消失即判定断开。
- **异常契约**：`OpenPort` / `Write` 均为 `void` 签名，失败抛**原始异常**（`UnauthorizedAccessException` / `IOException` / `TimeoutException` / `InvalidOperationException`），由界面按类型给出不同提示，而不是统一包装成一种异常。
- **HEX 解析**：支持空格、逗号、分号、短横线分隔与 `0x` 前缀，大小写混写；非法输入返回具体原因（如"HEX 字符个数必须为偶数，当前有 3 个"），不抛异常给用户。
- **GBK 编码**：.NET Core 起 GBK(936) 不在默认编码表内，需先 `Encoding.RegisterProvider(CodePagesEncodingProvider.Instance)`。
- **参数不可变**：`SerialSettings` 为只读值对象，构造时完成全部校验。串口参数只在 `Open()` 那一刻生效，打开后界面会锁定参数区，避免"界面显示与实际不符"。

## 配置与日志

| 内容 | 路径 |
| --- | --- |
| 界面参数 | `%AppData%\SerialDemo\config.json` |
| 发送历史 | `%AppData%\SerialDemo\send-history.json` |
| 指令扩展表 | `%AppData%\SerialDemo\commands.json` |
| 数据点表 | `%AppData%\SerialDemo\points.json` |
| 运行日志 | 程序目录 `Logs\SerialAssistant.log{日期}`，按日滚动，保留 30 天 |

配置文件损坏或缺失时会自动退回默认值，不会阻断程序启动。

## 开发进度

| 阶段 | 内容 | 状态 |
| --- | --- | --- |
| M0 | 工程改造：控制台 → WinForm | ✅ |
| M1 | 界面骨架布局 | ✅ |
| M2 | 端口管理（枚举 + 打开/关闭 + 状态栏） | ✅ |
| M3 | 收发闭环（发送、接收、显示格式、计数） | ✅ |
| M4 | 稳健性（掉线检测、高频优化、持久化） | ✅ |
| M5 | 协议帧解析 + 数据库入库 | ⏸ 未实施 |

M5 需要具体设备的协议规格（帧头、长度域、校验方式、字段定义）与可用的数据库实例，通用串口助手不依赖这些。接入真实设备时可在 `Protocols/` 下新增 `FrameParser`，直接消费 `DataReceived` 抛出的 `byte[]`，现有架构无需改动。

## 已知限制

- **接收功能未在真实设备回环下验证**：开发机仅有一个主板串口，无对端设备，收发链路已按队列模型实现但缺少真机回环测试
- ASCII 编码会把中文替换为 `?`，程序在发送前会弹窗提示
- UTF-8 / GBK 多字节字符跨包时可能被切开导致半个字符乱码，属字节流的固有现象，需要精确观察时请切换到 HEX 模式

## 许可

本项目暂未指定开源协议。如需引用、分发或用于商业项目，请先联系作者。

---

**延伸阅读**：[docs/上位机串口Demo-从0搭建.md](docs/上位机串口Demo-从0搭建.md) —— 包含选型对比、分层架构、线程模型、12 条踩坑清单与术语表。
