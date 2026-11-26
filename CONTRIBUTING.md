# Contributing to DeskVolt

欢迎提交 PR 适配更多无线外设或改进界面体验！

## 开发环境要求
- Windows 10 / 11（自带 .NET Framework 4.8 与 `csc.exe`）
- 严格遵循 **C# 5 语法**（`/langversion:5`），不要使用 `?.`、`$""`、`nameof`、`=>` 表达式体等 C# 6+ 语法
- 零外部 NuGet 依赖、禁止引入 `System.Windows.Forms.dll`、禁止加入后台网络请求

## 新增外设协议规范
1. 在 `src/Protocols/` 下新增独立协议类（继承 `HidProtocol`）并在 `ProtocolBase.cs` 的 `ProtocolRegistry` 中注册。
2. 仅使用只读电量查询指令，确保超时有界、不卡死扫描线程、不强行唤醒休眠设备。
3. 在 `src/Tests/SelfTest.cs` 中补充对应的报文构造与解析单元测试。
4. 提交前运行：
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\build.ps1
   ```
   确保 0 错误 0 警告且 `--selftest` 全部通过。
