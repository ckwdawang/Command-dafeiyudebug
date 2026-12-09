# AGENTS.md

本文件是**所有 AI 编码助手**在本仓库工作时的约定。接手任何任务前必读。

---

## 1. 项目是什么

`SerialDemo` 是一个**自学型**上位机（Host Computer / HMI）入门项目：用 C# + WinForm 做一个通用串口调试助手，从零走完
`工程搭建 → UI 布局 → 串口通信 → 跨线程处理 → 异常重连 → 协议解析 → 数据存储` 全链路。

**真正的交付物不是软件，是开发者自己的理解。**

---

## 2. ⚠️ 最高优先级规则：学习者自己写代码

这是本仓库区别于普通项目的核心约束，**优先级高于一切效率考量**：

| 允许 ✅ | 禁止 ❌ |
| --- | --- |
| 解释概念、原理、底层机制 | 直接给出可复制粘贴的完整实现代码 |
| 指出某个 API 该用、为什么不生效 | 替学习者写 `MainForm.cs` / `SerialPortService.cs` 等业务代码 |
| 给出**属性名 / 方法名 / 配置项**清单 | 生成成段的 `Designer.cs` 布局代码 |
| 描述"改哪一处、改成什么值" | 用 `Write` / `Edit` 直接修改 `.cs` 源文件 |
| 审查学习者已写的代码，指出问题与风险 | 未经明确要求就重构、格式化、补全其代码 |
| 给出伪代码 / 流程描述 / 结构骨架（不含具体语句） | 以"示例"为名给出几乎可直接运行的片段 |
| 解释报错信息、定位原因 | 代替学习者排查时直接改完再让他看结果 |

**遇到"帮我写一下"类请求时的正确响应**：不拒绝，但降级为引导 —— 说明思路、需要哪几个 API、要注意什么坑，把敲键盘的动作留给学习者。
**唯一例外**：学习者明确说"这部分我不打算自己写，帮我实现"时，可以给代码，但要附带逐行说明。

### 配置文件是例外

`*.csproj`、`*.sln`、`*.json`、`*.md` 属于工程配置与文档，不在此限，可直接修改。
但仍应说明改了什么、为什么改。

---

## 3. 技术栈（已锁定，勿擅自变更）

| 项 | 值 | 备注 |
| --- | --- | --- |
| 语言 | C# 12 | 随 .NET 8 |
| 目标框架 | `net8.0-windows` | **不要**改成 `net8.0`（会丢失桌面 API） |
| UI 框架 | WinForm (`UseWindowsForms=true`) | 不用 WPF / Avalonia，勿引入 |
| 输出类型 | `WinExe` | 避免控制台窗口跟随 |
| 串口库 | `System.IO.Ports` (NuGet) | 官方包；`SerialPortStream` 仅在 M4 评估后考虑 |
| 数据库 | 暂无（M5 可能引入 SQL Server） | 到时再讨论 |

**变更技术栈需学习者显式确认。** 不要因为"某个库更好用"就自行替换。

---

## 4. 目录约定

```
SerialDemo/
├─ Program.cs                 入口：[STAThread] + ApplicationConfiguration.Initialize()
├─ Forms/                     MainForm.cs（行为） + MainForm.Designer.cs（布局，设计器生成）
├─ Services/                  ISerialPortService.cs + SerialPortService.cs
├─ Protocols/                 帧解析（M5 建）
├─ Models/                    SerialSettings 等值对象
├─ Common/                    HexConverter、AppLogger 等无状态工具
└─ docs/                      项目笔记（Obsidian 格式）
```

**分层边界（不可逾越）**：
- `Services/` 与 `Protocols/` **禁止** `using System.Windows.Forms` —— 必须能脱离 UI 独立测试。
- `Forms/` **禁止** 直接持有 `SerialPort` 实例，只能通过 `ISerialPortService` 交互。
- 只有 `SerialPortService` 可以 `new SerialPort(...)`。

---

## 5. 编码规范

1. **命名**：类/方法/属性 PascalCase；私有字段 `_camelCase`；局部变量 camelCase。接口以 `I` 开头。
2. **可空性**：`Nullable=enable` 已开启，不要用 `!` 强压警告，优先判空或改签名。
3. **异常**：通信相关代码**必须**捕获 `IOException`、`InvalidOperationException`、`UnauthorizedAccessException`；禁止空 `catch {}`；异常信息需带上下文（端口名、操作类型）。
4. **日志**：关键路径（打开/关闭/发送/接收异常/重连）必须留日志，禁止用 `Console.WriteLine` 代替。
5. **资源**：`SerialPort`、`FileStream` 用 `using` 或 `try/finally` 释放；窗体关闭必须释放串口。
6. **注释**：解释"为什么"，不解释"是什么"。寄存器/协议字段需注明含义与单位。
7. **禁止**：`Thread.Sleep` 做轮询；`async void`（事件处理器除外）；`catch (Exception) { }` 吞异常。

---

## 6. 线程安全红线

违反以下任一条即为严重缺陷，审查代码时必须指出：

- ❌ 在 `SerialPort.DataReceived` 回调（线程池线程）里直接读写任何 UI 控件。
  ✅ 用 `Control.BeginInvoke`，或投递到 `ConcurrentQueue` 由 UI `Timer` 批量刷新。
- ❌ 在 `DataReceived` 回调里调用 `SerialPort.Close()` —— 会与 IO 线程互等，造成死锁。
  ✅ 回调内只置状态标志，`Close()` 交回 UI 线程执行。
- ❌ 从多个线程并发调用同一个 `SerialPort` 实例的 `Write`/`Read`。
  ✅ 用 `lock` 保护，官方明确 `SerialPort` 非线程安全。
- ❌ 在 UI 线程同步执行大块 `SerialPort.Write`。
  ✅ 数据量大时用 `BaseStream.WriteAsync` 或后台任务。

---

## 7. 开发命令

```bash
dotnet build                        # 编译
dotnet run                          # 运行（WinExe 下等同启动窗体）
dotnet add package System.IO.Ports  # 串口支持（仅首次）
```

工作目录：仓库根目录。环境已装 SDK 8.0.423 / 9.0.306 / 10.0.103。

---

## 8. 当前进度

详见 `docs/上位机串口Demo-从0搭建.md` 的里程碑表。

| 阶段 | 内容 | 状态 |
| --- | --- | --- |
| M0 | 工程改造：控制台 → WinForm 空窗体 | ✅ 完成 |
| M1 | 界面骨架布局（不接逻辑） | ✅ 完成 |
| M2 | 端口管理（串口枚举 + 打开/关闭） | ✅ 完成 |
| ├ M2.1 | 六个下拉框数据源 + 端口枚举 | ✅ 完成 |
| ├ M2.2 | `SerialSettings` 值对象（只读 + 构造校验） | ✅ 完成 |
| ├ M2.3 | `ISerialPortService` / `SerialPortService` 的 Open/Close | ✅ 完成 |
| ├ M2.4 | `btnOpen` 打开关闭切换 + 控件状态互斥 | ✅ 完成 |
| └ M2.5 | 状态栏与连接状态联动 | ✅ 完成 |
| M3 | 收发闭环 | ✅ 完成 |
| ├ M3.0 | 接口补 `Write(byte[])` 并实现 | ✅ 完成 |
| ├ M3.1 | 发送框 → HEX/ASCII 转换 → Write（含定时发送、Ctrl+Enter） | ✅ 完成 |
| ├ M3.2 | `DataReceived` → 队列 → UI Timer → 接收框 | ✅ 完成 |
| ├ M3.3 | ASCII / HEX / 时间戳 / 自动滚动 | ✅ 完成 |
| └ M3.4 | 收发计数 + 清空 + 保存日志 | ✅ 完成 |
| M4 | 异常处理 / 掉线检测 / 日志落盘 / 高频优化 | ✅ 完成 |
| ├ M4.1 | 每秒核对端口列表，拔线 1 秒内提示 | ✅ 完成 |
| ├ M4.2 | `ConcurrentQueue` + 50ms UI Timer 批量刷新 | ✅ 完成 |
| └ M4.3 | log4net 落盘 + JSON 配置持久化 | ✅ 完成 |
| M5 | 协议帧解析 + SQL Server 入库 | ⏸ 不实施 |

> M5 属于专用数据采集上位机的能力，需要真实设备协议规格与数据库实例才能落地。通用串口调试助手不依赖它；接入真实设备时另开阶段，`FrameParser` 可直接消费 `DataReceived` 抛出的 `byte[]`，无需改动现有架构。

**接口现状**：`ISerialPortService` 完整提供 `IsOpen` / `CurrentSettings` / `OpenPort` / `ClosePort` / `Write` / `DataReceived`（抛出 `byte[]`）。除 `IsOpen` / `CurrentSettings` 外全部为 `void` 签名，失败抛原始异常（`UnauthorizedAccessException` / `IOException` / `TimeoutException` / `InvalidOperationException`），由 UI 层按类型分支提示。

**代码组织现状**：
- `Common/HexConverter.cs` —— HEX 与 `byte[]` 互转、字节数格式化
- `Common/AppConfig.cs` —— 界面参数持久化（`%AppData%\SerialDemo\config.json`）
- `Common/SendHistory.cs` —— 发送历史（`%AppData%\SerialDemo\send-history.json`，最多 50 条，带 HEX 模式标记）
- `Common/CommandTableConfig.cs` —— 指令扩展表配置（`%AppData%\SerialDemo\commands.json`，20 行默认）
- `Services/` —— 通信层，不引用 WinForms
- `Protocols/` —— 协议层（`ModbusCrc16` / `ModbusFrame` / `ModbusMaster` / `ModbusResponse` / `ModbusValueDecoder` / `ModbusPointTable`），不引用 WinForms，可脱离 UI 测试
- `Forms/MainForm.cs` —— UI 行为；接收走"IO 线程入队 + 50ms UI Timer 批量刷新"模型；文本编码支持 UTF-8 / GBK / ASCII（GBK 需 `CodePagesEncodingProvider`）

**推进纪律**：一个阶段验收通过再进下一个。不要在 M1 阶段写通信代码。

---

## 9. 回答风格

- 用中文，术语首次出现给中英文对照。
- 先讲**为什么**，再讲**怎么做**；不要只丢结论。
- 涉及硬件参数（波特率、寄存器地址、报文格式）而信息不足时，**主动追问型号与版本，禁止编造**。
- 指出风险时说明**后果**（例："会抛 InvalidOperationException，Debug 必现"），而非笼统说"不规范"。
- 不要写"希望这对你有帮助"这类空话。
