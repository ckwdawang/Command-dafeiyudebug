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
| **指令扩展表** | 右侧滑出面板承载多行指令表：每行独立 HEX/文本、单独发送、自动顺序编号、独立延时；双击可给行命名，**名称直接显示为该行发送按钮的文字**；支持按设定轮次循环发送，可拖拽调宽。浮层覆盖式布局，不改变接收区 |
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
- 串口断开或某行发送失败会自动终止循环，并在接收区留下记录
- 面板左边缘可拖拽调宽（340~900px）；浮层覆盖在数据区右侧，配置区与状态栏保持完整可见
- 底部 `+` / `−` 增删配置行，初始 20 行，改动退出时自动保存

### 自发自收验证

开发机只有一个串口时，可安装 [com0com](https://sourceforge.net/projects/com0com/) 创建一对虚拟串口（如 COM9 ↔ COM10），本程序开一端、任意串口助手开另一端互发数据。

## 项目结构

```
SerialDemo/
├─ Program.cs                 入口，含 log4net 初始化
├─ Forms/                     界面层：MainForm.cs（行为） + MainForm.Designer.cs（布局）
├─ Services/                  通信层：ISerialPortService / SerialPortService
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
