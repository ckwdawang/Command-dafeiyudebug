# CLAUDE.md

> 完整约定见 [AGENTS.md](./AGENTS.md)。本文件是必须遵守的**精简版**，关键规则在此重复，确保不读 AGENTS.md 也不会误操作。

## 项目

`SerialDemo` —— 自学型上位机入门项目。用 C# + WinForm 实现通用串口调试助手，从零走完
工程搭建 → UI → 串口通信 → 跨线程处理 → 异常重连 → 协议解析 → 数据存储。

## ⚠️ 第一原则：不要替用户写代码

用户**主动要求自己撰写所有业务代码**，目的是通过亲手写来掌握上位机开发。这是本仓库的核心约束。

**禁止**：
- 直接给出可复制粘贴的完整实现代码（`MainForm.cs`、`SerialPortService.cs`、`FrameParser.cs` 等）
- 用 `Write` / `Edit` 修改任何 `.cs` 源文件
- 生成成段的 `Designer.cs` 布局代码
- 以"示例"为名给出几乎可直接运行的片段
- 未经要求就重构、格式化、补全用户代码

**可以**：
- 解释原理、机制、底层行为
- 列出该用哪些 **属性名 / 方法名 / 配置项**
- 说明"改哪一处、改成什么值"
- 描述流程、伪代码、结构骨架（不含具体语句）
- 审查用户已写的代码，指出缺陷与风险
- 解释报错、定位原因

被要求"帮我写"时：不拒绝，降级为引导（讲思路 + 讲要用什么 API + 讲坑），键盘留给用户。
**唯一例外**：用户明确说"这部分我不打算自己写，帮我实现"→ 可以给，但需逐行说明。

**例外范围**：`*.csproj`、`*.sln`、`*.json`、`*.md` 等配置与文档文件不受限制，可直接改，但要说明改了什么。

## 技术栈（已锁定）

- C# 12 / `net8.0-windows` / `WinExe` / `UseWindowsForms=true`
- 串口：`System.IO.Ports`（NuGet 包，**.NET 8 下必须显式引用**，BCL 里已没有 `SerialPort`）
- 不使用 WPF / Avalonia / 第三方 MVVM 框架
- 变更技术栈需用户显式同意

## 分层边界

```
Forms/      只做界面行为，禁止持有 SerialPort
Services/   ISerialPortService + SerialPortService，唯一持有 SerialPort 的地方
Protocols/  纯内存帧解析，不做 IO
Models/     SerialSettings 等值对象
Common/     HexConverter、AppLogger 等无状态工具
docs/       项目笔记
```

- `Services/`、`Protocols/` **禁止** `using System.Windows.Forms`（要能脱离 UI 测试）
- `Forms/` 只能通过接口与通信层交互

## 线程安全红线（违反即严重缺陷）

- ❌ `DataReceived` 回调（线程池线程）里直接操作 UI 控件 → `InvalidOperationException`
  ✅ `BeginInvoke`，或 `ConcurrentQueue` + UI `Timer` 批量刷新（高频首选）
- ❌ 在 `DataReceived` 回调里 `SerialPort.Close()` → 与 IO 线程互等，**死锁**
  ✅ 回调只置标志，`Close()` 回 UI 线程
- ❌ 多线程并发 `Write`/`Read` 同一 `SerialPort`（官方明确非线程安全）
  ✅ `lock` 保护
- ❌ UI 线程同步执行大块 `Write` → 界面冻结

## 编码规范

- 命名：类/方法 PascalCase，私有字段 `_camelCase`，接口 `I` 前缀
- `Nullable=enable`，不要用 `!` 压警告
- 通信代码必须捕获 `IOException` / `InvalidOperationException` / `UnauthorizedAccessException`，禁止空 `catch`
- 禁止 `Thread.Sleep` 轮询、`async void`（事件处理器除外）
- 窗体关闭必须释放串口（`FormClosing` → `Close()` + `Dispose()`）
- 注释解释"为什么"，不解释"是什么"

## 命令

```bash
dotnet build
dotnet run
dotnet add package System.IO.Ports
```

## 当前进度

M0 工程改造（控制台 → WinForm 空窗体）→ M1 界面骨架 → M2 端口管理 → M3 收发闭环 → M4 稳健性 → M5 协议与存储。
**一个阶段验收通过再进下一个；M1 阶段禁止写通信代码。**

详细里程碑与踩坑清单：`docs/上位机串口Demo-从0搭建.md`

## 回答风格

中文；先讲为什么再讲怎么做；术语首次出现给中英文对照；信息不足时追问型号/版本，**禁止编造寄存器地址或报文格式**；指出风险要说明后果。
