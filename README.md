# MFAAvalonia（个人 Fork）

本仓库是 [MaaXYZ/MFAAvalonia](https://github.com/MaaXYZ/MFAAvalonia) 的个人 Fork。

- 原仓库：`MaaXYZ/MFAAvalonia`
- 当前 Fork：`zhang2291/MFAAvalonia`
- 用途：作为 MBCCtools 的 Windows 桌面 GUI，提供日常任务、仓库资源、抽卡记录和任务管理。Pipeline 编辑统一使用 VSCode 插件。
- 本仓库仅用于个人设备、本地构建与测试，不代表上游官方版本。
- LICENSE 与原作者/贡献者版权信息按上游保留。

## 构建

环境：Windows 10/11、.NET 10 SDK。

```powershell
cd D:\a-maa-dev\MFAAvalonia
dotnet restore
dotnet publish .\MFAAvalonia.Desktop\MFAAvalonia.Desktop.csproj -c Release -r win-x64
```

当前 Windows x64 publish 输出通常位于：

```text
D:\a-maa-dev\MFAAvalonia\bin\AnyCPU\Release\win-x64\publish
```

需要可分发的 Windows x64 测试包时，在 MBCCtools 根目录运行 `pwsh -File .\tools\build_local_gui.ps1`。脚本从同级源码重新发布桌面程序，并组装 Python、识别资源和启动脚本。

## 更新上游

```powershell
git fetch upstream
git merge upstream\master
```

如上游默认分支发生变化，请以实际分支名为准。个人修改提交到 `origin`，上游仓库保留为 `upstream`。

## License

本项目许可证沿用上游，详见 `LICENSE`。
