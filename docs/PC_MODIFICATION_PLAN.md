# PC 端（MFAAvalonia × MBCCtools）同步改造与视觉改版实施方案

> 本文档面向审阅与 Codex 实施交付。内容完全基于当前本地仓库实测与源码审计整理，包含明确的目标文件、精确行号、核心设计约束、防踩坑红线、分阶段实施顺序与自动化验收清单。

---

## 一、文档元信息与范围边界

### 1.1 适用仓库与当前基线
- **主改造仓库（PC 桌面端）**：`D:\a-maa-dev\MFAAvalonia`
  - 当前分支与基线：`master` (`aa410d12`)，已合入上游 `MaaXYZ/MFAAvalonia` `v2.16.6` (`8646e0c3`)；截至 `2026-12-08` 上游 `master` 无更新提交。
  - 已具备能力：独立抽卡记录页（统计 / 期望 UP 率 / 导出海报 & Excel）、独立仓库盘点页（分类展示 / 历史快照对比 / 快照重命名与删除）、`AppModeHelper.IsMbccTools` 模式、`AppPaths` 开发源码动态挂载。
- **联动共享层（Python Agent / Pipeline / 发布脚本）**：`D:\a-maa-dev\MBCCtools`
  - 文档中明确标注归属 `[MBCCtools]` 的改动，需要与手机端（`MaaFwApp`）保持双端协议与行为一致。
- **参照基线（手机端）**：`D:\a-maa-dev\MaaFwApp`（已完成 `upstream/main` `1736e50` 同步，本地提交 `0ed8451`）。

### 1.2 明确不做范围（Red Lines）
1. **不引入 Win32 原生控制器适配**：《无期迷途》无原生 PC 桌面版，PC 端统一通过安卓模拟器 `ADB` 控制器运行（`MBCCtools/interface.json` 仅保留 `安卓端 (Adb)`）。
2. **不破坏上游 `SukiUI` 测试契约**：`MFAAvalonia.Background.Tests/ScenicControlStyleTests.cs`（L68–97）直接断言原始 `SukiUI` Blue 主题下的 `CheckBox`/`RadioButton` 默认白色前景与 `ScenicBackgroundStyles.axaml` 中 `.scenic` `GlassCard.ScenicPanel` 的 `0.82` 透明度；精密工业风样式必须在 `MFAAvalonia` 应用层覆盖或通过独立样式类落地，不得直接改坏原始 `SukiUI` 控件测试断言。
3. **本阶段仅产出并审阅方案**：Codex 按 Phase 顺序分批实施并逐批运行测试。

---

## 二、Phase 0：核心差距与 P0 阻断问题总览

| 优先级 | 问题 / 改造项 | 影响范围 | 归属仓库 |
| :--- | :--- | :--- | :--- |
| **P0** | **`MaaProcessor.StartInternal` 重绑定导致抽卡与仓库采集完全失效** | 合并 `v2.16.6`（`7d9e7e3f`）后引入的阻断回归 | `MFAAvalonia` |
| **P0** | `GachaRecordsView` 写死 `agent/python/python.exe` 且未统一注入 `MBCC_DATA_DIR` | 环境不统一时无法调用脚本或读写数据路径分裂 | `MFAAvalonia` |
| **P0** | `agent/gacha_records.py` 导入 `agent.gacha._normalize_name` 静默失败 + 锁失败裸奔写入 | PC 导入 Excel 干员名清洗失效、并发锁极端情况失守 | `MBCCtools` |
| **P1** | 资源热更新误删 `agent/python/` 风险 + 缺少 `YYYYMMDD-HHmmss` / `resourceRevision` 进程内重载 | 热更新后损坏桌面端 Python 运行时、修改资源不生效 | `MFAAvalonia` |
| **P1** | 抽卡记录页体验对齐（残留 `.progress.json`、Banner 语义色、legacy 隐藏、XML 互通、头像缓存） | 状态误判、双端导入导出不互通、磁盘重复解码 | `MFAAvalonia` |
| **P1** | 仓库盘点页对齐（`run_id` 过滤自身、轮询耗时、Bitmap 释放、货币对比键与 Delta 徽标） | 自我对比、每 2s 全文读取、页切换内存泄漏 | `MFAAvalonia` |
| **P1** | `MBCCtools` 最新改动（夜莺助手 `NightingaleClickRow` + 灰烬之潮一键提交）PC 联调与打包适配 | 默认日常任务强依赖 Python Agent、`install.yml` 指向修正 | `MBCCtools` / `MFAAvalonia` |
| **P1/P2** | **Precision Industrial（精密极简工业风）UI 改版**（色板、深色 `OnPrimary` 对比度、去嵌套描边、布局与设置降噪） | 消除蓝色渐变漩涡底图、彩虹标题动画、LightGray 暗色白框、卡片套娃 | `MFAAvalonia` |

> **⚠️ P0 阻断回归细节（必须优先止血）**：
> 在 `MFAAvalonia/Extensions/MaaFW/MaaProcessor.cs:3648-3686` (`StartInternal`) 中，合入 `7d9e7e3f` 后的任务重绑定循环会按引用查找传入任务在 `ViewModel.TaskItemViewModels` 中的位置（`oldMatches.IndexOf(requested)`）。
> 但 `GachaRecordsView.OnCollect`（`GachaRecordsView.axaml.cs:612-623`）和 `InventoryView.OnCollect`（`InventoryView.axaml.cs:466-471`）均传入临时新构造的 `new DragItemViewModel(task)`，且 `MaaProcessor.LoadTasks`（L3329-3333）在桌面端已主动剔除了 `"抽卡记录"` 与 `"仓库识别"`。导致 `oldMatches.IndexOf(requested)` 永远返回 `-1`、`rebound` 永远为空，**当前桌面端点击「开始采集抽卡记录」或「开始仓库盘点」会立即以 0 个任务结束**，且即使重绑定成功也会丢失 `GachaRecordsView` 动态注入的 `PipelineOverride`。

---

## 三、Phase 1（P0）：核心运行链路修复与采集/数据契约加固

### 1.1 修复 `MaaProcessor.StartInternal` 合成独立任务执行（`MFAAvalonia`）
- **目标文件**：`MFAAvalonia/Extensions/MaaFW/MaaProcessor.cs`（`StartInternal`，L3648–3686；`LoadTasks`，L3329–3333）。
- **改造方案**：
  1. 在 `StartInternal` 中区分「队列内的常规任务」与「由工具页（抽卡/仓库）构造的合成独立任务」：
     - 仅当某个 `requested` 存在于 `currentTasks`（引用相等或 `ReferenceEquals` 命中队列项）且需要与刷新后的 `TaskItemViewModels` 对齐配置时，才执行 `fresh` 重绑定；
     - 对于不在 `currentTasks` 中的合成 `DragItemViewModel`（尤其是 `ignoreCheckedState == true` 且携带独立 `InterfaceItem` / `PipelineOverride` 的调用），**直接保留原始 `requested` 实例** 进入过滤与执行链，禁止因 `ViewModel.TaskItemViewModels` 中不存在或隐藏该任务而将其丢弃，也不得覆盖其自定义 `PipelineOverride`（如抽卡的 `archive`、`stop_on_known`、`report`）。
  2. 为 `MaaProcessor` 补充单元测试（放入 `MFAAvalonia.Core.Tests`）：
     - 验证 `LoadTasks` 隐藏 `"抽卡记录"`/`"仓库识别"` 时，合成任务 + `ignoreCheckedState: true` 不会被过滤成空队列；
     - 验证合成任务携带的自定义 `PipelineOverride` 完整保留到最终执行计划。

### 1.2 统一 Python 解释器解析与 `MBCC_DATA_DIR` 环境变量注入（`MFAAvalonia`）
- **目标文件**：
  - `MFAAvalonia/Extensions/MaaFW/AgentHelper.cs`（`ApplyPiEnvironmentVariables`，L597–609）
  - `MFAAvalonia/Views/Pages/GachaRecordsView.axaml.cs`（`Command()`，L214–241）
- **改造方案**：
  1. **注入 `MBCC_DATA_DIR`**：在 `AgentHelper.ApplyPiEnvironmentVariables` 中显式写入 `MBCC_DATA_DIR = Path.Combine(AppPaths.DataRoot, "data")`。防止用户 Windows 系统环境变量中存在历史残留 `MBCC_DATA_DIR`，导致 Python `agent/gacha.py` / `agent/inventory.py` 写入路径与桌面 UI 读取路径不一致。
  2. **统一 Python 解释器查找**：`GachaRecordsView.Command()` 不再硬编码只认 `Path.Combine(root, "agent", "python", "python.exe")`，抽取共享辅助方法按以下顺序解析：
     - 优先使用 `<AppPaths.DataRoot>\agent\python\python.exe`（发布版随包内置独立 Python）；
     - 若不存在（例如开发者本地挂载 `MBCCtools` 源码目录，或复用系统/venv Python），回退到 `interface.json` 同款的 `PATH` 中 `python`（支持 `MFA_PYTHON_EXECUTABLE` / `python.exe`）；
     - 同时向子进程显式注入 `MBCC_DATA_DIR` 环境变量；
     - 若两者皆不可用，向界面输出明确的中文指引错误而非隐晦的进程启动异常。

### 1.3 修复共享 Python 脚本隐患（`[MBCCtools]` 仓库）
- **目标文件**：
  - `MBCCtools/agent/gacha_records.py`（L62–74、L76–138、L634）
  - `MBCCtools/agent/gacha.py`（L105–126、L360–366、L797–800）
- **改造方案**：
  1. **修复 `_normalize_name` 导入失效（高优 Bug）**：
     `GachaRecordsView` 通过 `python.exe <root>/agent/gacha_records.py` 启动脚本，此时 Python 将 `sys.path[0]` 设为 `<root>/agent`，导致 `gacha_records.py:69` 的 `from agent.gacha import _normalize_name` 触发 `ModuleNotFoundError` 并被 `except Exception: pass` 静默吞掉，**PC 导入 Excel 时干员名清洗与 OCR 别名校正实际上从未执行**。应先确保项目根目录加入 `sys.path`（或兼容 `from gacha import _normalize_name`），禁止静默吞掉核心逻辑异常。
  2. **对齐 `canonical_key` 时间戳回退与别名表**：
     - 在 `gacha_records.py:65` 中补齐「数字片段拼接后若少于 6 位，回退按 `re.sub(r"[\s._T\-:]+", "", ts)` 规整」的逻辑，完全对齐 `agent/gacha.py:797-800` 与 `MaaFwApp/GachaStore.kt:48-49`；
     - 在 `agent/gacha.py:105-126` `OCR_NAME_ALIASES` 补齐 `"諾克斯": "诺克斯"`（与 `GachaStore.kt:31` 同步）；
     - 明确保持与手机端一致的去重/覆盖行为并补充单元测试（覆盖带 `-`/`.` 分隔的时间戳、繁简别名导入）。
  3. **收敛文件锁异常处理**：
     `gacha_records.py:106-112` 与 `gacha.py:360-366` 在 `msvcrt.locking` / `fcntl.lockf` 失败时不应该 `catch Exception` 后直接裸奔写 `.jsonl`。改为有限次短退避重试后抛出明确锁冲突错误，避免高并发写入破坏历史档案。

---

## 四、Phase 2（P1）：对齐手机端业务体验与安全资源热更新

### 2.1 抽卡记录页对齐（`MFAAvalonia`）
- **目标文件**：`MFAAvalonia/Views/Pages/GachaRecordsView.axaml`、`GachaRecordsView.axaml.cs`。
- **改造点**：
  1. **采集前清理过期 `.progress.json`**（对齐 `MaaFwApp` `8bd4b3e`）：在 `OnCollect` 启动前主动删除当前目标分类的旧 `.progress.json`，防止 Agent 启动前异常中止导致 UI 误读上一轮历史进度。
  2. **区分完成 / 部分完成 / 手动停止横幅色调**：保留 `92e160ec` 区分文案的同时，重构 `SetStatus`（L144–150）与 `StatusBanner`（L157–176），按 `Info` / `Success` / `Warning`（`partial`）/ `Error` 渲染对应语义色，不再出错时仍显示绿色成功框。
  3. **支持隐藏/移除 `legacy` 分类**：解除 `GachaRecordsView.axaml.cs:207, 571` 对 `_selectedCategoryId == "legacy"` 的删除按钮禁用，复用 `gacha_records.py:206, 225` 已支持的 `.gacha-legacy-hidden` 逻辑。
  4. **SpreadsheetML `.xml` 互通导入导出**：在导入/导出文件选择与 `gacha_records.py` 调用参数中支持 Android 端使用的 `.xml`（Excel SpreadsheetML），实现手机与电脑无缝互相迁档。
  5. **修复头像内存缓存与前置设备检查**：
     - 修复 `GachaRecordsView.axaml.cs:355-363` 在 `else if (avaBmp != null)` 中重复调用 `LoadSinnerAvatar(name)` 从磁盘重复解码的问题，直接复用已有缓存。
     - `OnCollect` 在启动前增加「是否已选择有效 ADB 设备（非空设备串/未缺失）」校验，提前给出友好提示。

### 2.2 仓库盘点页对齐（`MFAAvalonia`）
- **目标文件**：`MFAAvalonia/Helper/InventorySnapshot.cs`、`MFAAvalonia/Views/Pages/InventoryView.axaml`、`InventoryView.axaml.cs`、`tests/InventorySnapshot.Tests/`。
- **改造点**：
  1. **`run_id` 解析与自我对比排除**：在 `InventorySnapshot` 中解析 `run_id`，`ReloadHistorySelector`（`InventoryView.axaml.cs:304-309`）自动过滤与当前快照 `run_id` 同名的历史文件（`$currentRunId.json`），避免下拉列表出现「当前 vs 当前自己」。
  2. **历史快照元数据与健壮性增强**：
     - `InventoryHistory.ListEntries`（`InventorySnapshot.cs:209-217`）解析 `captured_at` 与 `status` 展示格式化时间与完整/部分状态，并自动跳过损坏的 JSON 文件；
     - 历史快照文件名校验从仅禁 `/ \ :` 收紧为安全正则 `[A-Za-z0-9_-]+\.json`（与 `InventoryStore.kt:155` 一致）；
     - 为 `latest.json` 及历史快照读取增加 **4 MB** 体积上限保护。
  3. **轮询性能与内存泄漏修复**：
     - `InventoryView.axaml.cs:85, 101-110, 163-164` 定时器轮询改为先比对 `File.GetLastWriteTimeUtc(latestPath)`，仅当修改时间戳变化时才读取解析 `latest.json`；
     - 对 `catalog.json` 按 `(path, mtime)` 做缓存；对物品图标建立缓存，并在控件 `Unloaded` 时释放不再持有的 `Bitmap`，消除频繁切换页面产生的 GDI/Skia 内存泄漏。
  4. **对比交互与语义归一化**：
     - `InventoryComparison.Compare`（`InventorySnapshot.cs:157`）对 `"异方晶"`、`"狄斯币"`、`"搜索令"`、`"都市搜索令"` 4 项核心资产使用与手机端 `InventoryComparison.kt:46-47` 一致的归一化键（`currency:<name>`），解决背包格位与顶栏货币统计冲突；
     - 在对比模式下，4 张核心资产 Bento 卡片（`CurrencyCards`）实时展示 `+/-delta` 增减徽标；
     - 重命名当前正在对比的历史快照（`OnConfirmRename`，L348–356）后，立即刷新 `ComparisonText` 展示新名称；
     - 修复 `InventoryView.axaml:89-94` `StatusBanner` 错误消息永远显示绿色背景的问题；
     - 在 `tests/InventorySnapshot.Tests` 补全 `run_id` 过滤、损坏 JSON 容错、4MB 限制、归一化货币键对比、Delta 计算等契约测试。

### 2.3 `MBCCtools` 资源热更新安全化与进程内 `resourceRevision` 重载（`MFAAvalonia`）
- **目标文件**：
  - `MFAAvalonia/Helper/VersionChecker.cs`（L356、L1106–1126、L1240–1243、L2680–2716、L3298–3317、L3587–3608）
  - `MFAAvalonia/ViewModels/UsersControls/Settings/VersionUpdateSettingsUserControlModel.cs`（L198、L226）
  - `MFAAvalonia/Extensions/MaaFW/MaaProcessor.cs`（`HasReusableMainTasker` L968–997、`ReloadInterfaceAndTasks` L2681–2737）
  - `MFAAvalonia/Helper/AppPaths.cs`（L95–120 清理重复分支死代码）
- **改造点**：
  1. **🔒 关键防损：热更新时保护 `agent/python/`**：
     `VersionChecker.cs:1106-1126` 当前会在 GitHub 资源更新前**清空 `AppPaths.AgentDirectory` 下全部文件**。而 `MBCCtools-resource.zip` 不包含内置 Python 运行时，一旦执行当前更新逻辑会把用户的 `agent/python/` 整目录删空。必须在清理 `agent/` 时显式豁免并保留 `agent/python/`（仅清理并覆盖除 `python/` 外的代理脚本文件）。
  2. **接入 `resource-manifest/resource-update.json` 与时间戳防降级**：
     - 在 `AppModeHelper.IsMbccTools` 下，将 `VersionUpdateSettingsUserControlModel` 默认更新源切换为 GitHub（索引 `0`，而非 MirrorChyan `1`）；
     - 扩展 `VersionChecker` 支持读取 `https://raw.githubusercontent.com/zhang2291/MBCCtools/resource-manifest/resource-update.json`（及 `.resource-version` 本地标记文件）、校验下载压缩包 SHA-256，并在版本比较（`TryCompareVersions`）中兼容 `YYYYMMDD-HHmmss` 时间戳（含前导零如 `20261022-010000`）与 `vX.Y.Z` 语义版本比较，严防仓库回滚或发布旧包时覆盖本地更新资源（逻辑对齐 `MaaFwApp/update/ResourceUpdate.kt`）；
     - 同时确保安装包/构建阶段或版本升级后清理过期的 `.resource-version` 时不会保留旧热更新覆盖。
  3. **进程内 `resourceRevision` 追踪与自动重载（对齐 `MaaFwApp` `5660117`）**：
     - 在 `MaaProcessor` 中增加轻量 `ComputeResourceRevision()`（基于 `.resource-version` 内容、`interface.json` mtime 及 `agent/*.py` 最大 mtime）；
     - 在 `HasReusableMainTasker`（L968–997）中对比当前 `_loadedResourceRevision` 与最新 `ComputeResourceRevision()`，若磁盘资源已变动则拒绝复用旧 `MaaTasker`，自动销毁 `MaaTasker` 与重启 Python `AgentServer`（`SetTasker` + `AgentHelper.KillAllAgents`）以加载最新管道与 Python 脚本；
     - 资源热更新落盘后优先在空闲时调用 `ReloadInterfaceAndTasks`（L2681–2737）完成进程内无感重载（更新 `TaskItemViewModels` 与 `.resource-version`），仅在框架本体（EXE / DLL）更新时才调用 `RestartApplicationAsync`。

---

## 五、Phase 3（P1/P2）：PC 端 UI 精密极简工业风（Precision Industrial）改版

### 3.1 精密工业风色彩与排印令牌（对齐手机端 `MaaFwApp/theme/Theme.kt`）

| 语义角色 | 浅色模式 `Titanium Silver` | 深色模式 `Anodized Dark Titanium` | 用途说明 |
| :--- | :--- | :--- | :--- |
| `PrecisionBackgroundBrush` | `#ECECEF` | `#09090B` | 应用主画布背景（无蓝调、无漩涡纹理） |
| `PrecisionSurfaceBrush` | `#FFFFFF` | `#151519` | 主卡片表面 |
| `PrecisionSurfaceLowBrush` | `#F5F5F7` | `#111115` | 嵌套子卡片、工具速览内部块 |
| `PrecisionSurfaceVariantBrush` | `#E4E4E8` | `#1E1E24` | 内凹分段滑块底座、胶囊标签、进度条底轨 |
| `PrecisionTextPrimaryBrush` | `#111113` | `#F4F4F5` | 一级标题与正文 |
| `PrecisionTextSecondaryBrush` | `#63636B` | `#91919B` | 副标题、辅助说明 |
| `PrecisionOutlineBrush` | `#D8D8DF` | `#27272F` | 常规分割线、控件边框 |
| `PrecisionCardBorderBrush` | 固体 `#BFD8D8DF` (`0.75px`) | **顶部金属高光渐变**：`#21FFFFFF` → `#0BFFFFFF` (`1px`) | 卡片外描边（模拟 CNC 阳极氧化倒角反光） |
| `PrecisionPrimaryBrush` | `#18181B` | `#F4F4F5` | 主操作按钮、激活态强调 |
| `PrecisionOnPrimaryBrush` | `#FAFAFA` | `#09090B` | **关键对比前景**：主按钮/选中胶囊内文字与图标 |
| `PrecisionSuccessContent/Bg` | `#059669` / `#D1FAE5` | `#34D399` / `#0A2E22` | 服务就绪、全部完成、连接正常 |
| `PrecisionWarningContent/Bg` | `#C26D0A` / `#FEF3C7` | `#FBBF24` / `#3B2608` | 部分完成、待完善提醒 |
| `PrecisionErrorContent/Bg` | `#DC2626` / `#FEE2E2` | `#F87171` / `#451215` | 错误、断连、停止按钮语义 |
| `PrecisionInfoContent/Bg` | `#0284C7` / `#E0F2FE` | `#38BDF8` / `#0C2D48` | 信息状态、增量高亮 |
| `PrecisionMonoFontFamily` | `Cascadia Mono, Consolas, JetBrains Mono, monospace` | 同左 | 耗时、FPS、日志时间戳、垫抽/库存数字（等宽防抖动） |

> **🚨 深色模式 `OnPrimary` 对比度红线（极易漏改）**：
> 精密工业风在深色下 `PrecisionPrimaryBrush` 为高亮钛白 `#F4F4F5`。所有使用主色做填充背景的位置 **严禁硬编码 `Foreground="White"` 或 `Fill="White"`**，必须全部替换为 `{DynamicResource PrecisionOnPrimaryBrush}`：
> - `TaskQueueView.axaml` 的开始/停止按钮（`TaskToggleBorder` / `TaskToggleBorder1`，L649、654、666 及紧凑工具栏副本）
> - `GachaRecordsView.axaml:44` 与 `InventoryView.axaml:31` 的 `Button.pill.active`
> - `MonitorView.axaml:136-138` 的 `LIVE` 徽标
> - `GuiSettingsUserControl.axaml:150` 的主题选中对勾
> - 应用层覆写的 `Button.Flat` 样式
> - 同时**不得破坏 `SukiUI/Theme/CheckBoxStyles.axaml` 原生模板对 `Blue` 主题测试的兼容**，否则 `MFAAvalonia.Background.Tests` 会失败。

### 3.2 主题基础设施与共享组件样式重构
1. **完善双主题字典与共享样式文件**：
   - 更新 `MFAAvalonia/Assets/Theme/LightTheme.axaml` 与 `DarkTheme.axaml`：补齐上表全部精密工业风画刷与渐变描边，并把 `ScenicCardBackground`（原 `#F4F7FC`/`#182435` 偏蓝）与 `ScenicChromeBackground` 调整为中性钛色调（`#F5F5F7` / `#141418`），保留 `.scenic` `GlassCard.ScenicPanel` 的 `0.82` 透明度不变以通过 `ScenicControlStyleTests`。
   - 新建 `MFAAvalonia/Assets/Style/PrecisionComponents.axaml`，在 `MFAAvalonia/App.axaml` 引入，统一沉淀以下复用样式类：
     - `Border.precision-card`（圆角 `14`，`PrecisionSurfaceBrush` + `PrecisionCardBorderBrush`）
     - `Border.precision-subcard`（圆角 `10`，`PrecisionSurfaceLowBrush`，**无外边框，杜绝套娃描边**）
     - `Border.precision-segmented`（内凹分段滑块底座，圆角 `10`，`PrecisionSurfaceVariantBrush`）+ `Button.seg-item` / `Button.seg-item.active`
     - `Button.pill` / `Button.pill.active`、`Button.tool`
     - `TextBlock.section-header`、`TextBlock.mono-kpi`、`Border.status-badge`
2. **去除默认蓝色漩涡着色器背景**：
   - 在 `GuiSettingsUserControlModel.cs` 中，当 `AppModeHelper.IsMbccTools` 且未开启自定义壁纸（`.scenic`）时，主画布使用纯正中性工业风底色（`#ECECEF` 浅色 / `#09090B` 深色），禁止 `SukiBackgroundStyle.GradientSoft` 默认渲染全屏蓝色漩涡 GPU Shader。

### 3.3 主窗口 Chrome 与各页面视觉精修
1. **`RootView.axaml` & `RootViewContent.axaml`（主框体与侧栏）**：
   - 移除 `RootView.axaml:58-132` 标题栏更新文字的 4 色 Google 彩虹无限循环渐变动画，改为简洁的语义胶囊徽标；
   - 清理 `RootViewContent.axaml:29-34` 死 CSS（`ToggleButton#ThemeModeToggle`）；
   - 统一 `Monitor` 菜单项图标族（改为与其余项一致的 `FluentIcon`）；
   - 在 `AppModeHelper.IsMbccTools` 下精简主侧栏：首屏重点聚焦 **主页（任务队列） / 抽卡记录 / 仓库资源 / 设置**，将开发者向的 `TaskManagerView`（同时顺手修复 `TaskManagerView.axaml:12,27,39` 引用不存在的 `SukiBackgroundBrush` 以及 `L92` `#22000000` 在暗色下不可见的问题）和 `ScreenshotView` 收拢或折叠到高级/开发模式开关下，避免日常使用界面臃肿。
2. **`InstanceContainerView.axaml` & `InstanceTabBar.axaml`（多开标签栏）**：
   - 当只有 1 个实例（且非开发/多开展开态）时自动收敛或隐藏 `InstanceTabBar`，消除「无边框标题栏 + 实例标签栏 + 顶部控制条」的三层堆叠冗余；
   - 将 `InstanceTabBar.axaml:296` 硬编码 `Fill="LimeGreen"` 替换为语义 `PrecisionSuccessContent` 状态点。
3. **`TaskQueueView.axaml` & `DashboardCard.axaml`（主页 / 任务控制台核心降噪）**：
   - **合并工具栏重复 XAML**：重构合并 `TopToolbarWide` 与 `TopToolbarCompact`（当前重复超过 320 行 XAML，且 `Idle` / `CurrentInstanceIdle` 绑定不一致），将资源/控制器/设备选择器与按钮基线统一收齐到 `32–34px` 紧凑高度；
   - **升级连接状态指示**：将不一致的 `11px`/`16px` 红绿原始 SVG 图标升级为带呼吸状态点与中文短状态的紧凑状态胶囊（已连接 / 未连接 / 重连）；
   - **移除浮夸动效**：取消 `TaskToggleBorder` 每 `1.8s` 一次的对角扫光（`TaskToggleShineLayer`）以及按钮悬停 `1.12x`/`1.2x` 缩放弹跳；
   - **去套娃边框与圆角收敛**：`DashboardCard` 圆角由 `20` 统一收敛至 `14`，`Margin`/`Padding` 更紧凑；移除 `LogCard` 内 `<ScrollViewer BorderBrush="LightGray">` 的硬编码白框，改为 `PrecisionSurfaceLowBrush` 微凹容器；
   - **等宽数据与交互细节**：任务行右侧耗时（`RunElapsedText` 拓宽至 `48–56px` 并配等宽字体，防止 `12m34s` 截断）、`LiveViewCard` 右上角 FPS 与状态胶囊、日志时间戳全部切至 `PrecisionMonoFontFamily`；去掉假装可点的 `IsHitTestVisible="False"` 齿轮包装并补充清晰的 hover/active 反馈；删除 `TaskQueueView.axaml:1687-1788` 遗留的 100 行注释掉的旧 Popup 代码。
4. **`GachaRecordsView.axaml` & `InventoryView.axaml`**：
   - 移除两页各自复制粘贴的 `Border.card`/`Button.pill`/`Button.tool` 内联样式，统一改用 `PrecisionComponents.axaml`；
   - `GachaRecordsView` 与 `GachaRecordsView.axaml.cs`（L25–34）：删除硬编码浅色 hex 与静态刷子（尤其是 `#3F7A5E`、`#A84944`、`#4B6FA8`、`#14808080`），改用深浅自适应的动态资源令牌；6 列 KPI 卡片改为自适应响应式布局（窄窗口自动折行 3×2，避免 `MinWidth=700` 下单卡只剩 `65px` 导致数字截断）；覆盖 `SukiUI/Theme/DataGridStyle.axaml` 与 `Expander.axaml` 的过大留白，使 10 连明细和抽卡表格紧凑易读；
   - `InventoryView` 与 `InventoryView.axaml.cs`（L21–29）：修复 `CurrencyCards` `UniformGrid` 右侧多余的 `8px` 不对称留白；物品数量标签改用 `PrecisionMonoFontFamily`；消除硬编码颜色并支持卡片对比增减徽标。
5. **`SettingsView.axaml` & 设置子控件降噪**：
   - 在 `AppModeHelper.IsMbccTools` 下：
     - 隐藏 `VersionUpdateSettingsUserControl.axaml` 中无用的 MirrorChyan CDK 购买/校验区与非 GitHub 更新源选项；
     - 隐藏 `AboutUserControl.axaml` 中已失效的「重新观看教程」卡片（`RootViewContent` 已禁用教程）及上游误导链接；
     - 隐藏 `GuiSettingsUserControl.axaml` 中与精密工业风冲突的炫彩 GPU 背景特效（`BackgroundStyle`、`BackgroundAnimations`、`BackgroundTransitions`）及彩虹自定义色板弹窗入口，仅保留简洁的「浅色（钛银）/ 深色（阳极暗钛）/ 跟随系统」、自定义壁纸（`.scenic`）与界面缩放。

---

## 六、Phase 4（P1）：`MBCCtools` 最新改动 PC 联调与打包适配

1. **兼容当前 `MBCCtools` 未提交改动（夜莺助手多行扫描 + 灰烬之潮一键提交）**
   - 涉及文件：`agent/nightingale.py`、`agent/main.py`、`agent/gacha.py`、`agent/inventory.py`、`resource/base/pipeline/夜莺助手快捷任务跳转.json`、`resource/base/pipeline/密盟.json`、`resource/base/pipeline/项目名.json`、`tests/test_nightingale_and_guild_war.py`。
   - **关键契约变化**：此前日常队列不怎么依赖 Python `AgentServer`，但更新后默认勾选的 **`夜莺助手快捷任务跳转`** 已强依赖 `agent/nightingale.py` 注册的 `@AgentServer.custom_action("NightingaleClickRow")`。
   - **PC 端必改项**：
     - 当 `interface.json` 声明了 `agent` 且启用队列中含有需要自定义动作的任务（尤其是 `夜莺助手快捷任务跳转`）时，PC 端必须在启动前探测 Python 可用性（优先 `agent/python/python.exe`，回退 `PATH` `python`）与 `AgentHelper` 启动状态；若缺少可用 Python 环境，应给出明确报错拦截而不是等待管道报模糊的 Custom Action 超时；
     - 检查 `MBCCtools/agent/main.py:6-12` 对 `MAAFW_BINARY_PATH` 的重定向：当开发者本机同时安装了 VSCode Maa Support 插件且其 MaaFramework DLL 版本与 `MFAAvalonia`（`Maa.Framework 5.10.0` / `Runtimes 5.14.3`）不一致时，可能触发加载冲突。建议增加版本匹配检查或环境变量开关保护，防止误覆盖发布版/开发版二进制路径。
2. **发布与安装脚本核查（`[MBCCtools]` 仓库）**
   - `MBCCtools/install.py:52-57`、`publish-resource.ps1:39` 与 `.github/workflows/publish-resource.yml:41` 均已完整纳入 `agent/`（会自动打包 `agent/nightingale.py`）。
   - `MBCCtools/.github/workflows/install.yml:83` 目前仍从上游 `MaaXYZ/MFAAvalonia` 拉取桌面端二进制，**不包含本仓库所有 MBCCtools 专属页面与修复**。若要打包发布完整整合包，应将其切换指向 `zhang2291/MFAAvalonia` Release 产物，并确保基础整合包中随附的 `agent/python/` 在后续资源热更新中不被覆盖删除。

---

## 七、Phase 5：Codex 实施顺序、编码约束与验收清单

### 5.1 推荐提交拆分子阶段（每步可独立回滚与回归）
1. **PR/Commit 1 — `[MFAAvalonia] P0 链路止血与环境统一`**：Phase 1.1（`MaaProcessor.StartInternal`）+ Phase 1.2（`AgentHelper` `MBCC_DATA_DIR` + `GachaRecordsView` Python 路径回退）+ `MFAAvalonia.Core.Tests` 回归单测。
2. **PR/Commit 2 — `[MBCCtools] 采集/锁与导入导出共享层加固`**：Phase 1.3（`gacha_records.py` 导包与时间戳、`gacha.py` 别名与锁安全）+ 验证夜莺助手与抽卡/仓库 Python 全部单测。
3. **PR/Commit 3 — `[MFAAvalonia] 抽卡/仓库业务对齐与安全热更新`**：Phase 2.1 + Phase 2.2 + Phase 2.3（`agent/python/` 保护、`resource-manifest`、进程内 `resourceRevision` 重载）+ `InventorySnapshot.Tests`。
4. **PR/Commit 4 — `[MFAAvalonia] Precision Industrial 工业风 UI 改版`**：Phase 3.1 + Phase 3.2 + Phase 3.3（双主题令牌、`OnPrimary` 对比度、共享样式、`RootView`/`TaskQueueView`/`GachaRecordsView`/`InventoryView`/`SettingsView` 精修）。

### 5.2 编码硬约束
- **Avalonia 编译期绑定**：`MFAAvalonia.csproj` 开启了 `<AvaloniaUseCompiledBindingsByDefault>true</AvaloniaUseCompiledBindingsByDefault>`。所有新增或修改的 `.axaml` 视图/模板必须准确声明 `x:DataType`（除非明确沿用既有 `x:CompileBindings="False"` 页面），禁止用错属性路径导致 XAML 编译失败。
- **文件编码与格式**：所有修改文件均须保持 **UTF-8 无 BOM**；任何 JSON（`interface.json` / `pipeline/*.json`）修改后必须通过语法校验。
- **禁止破坏现有测试前提**：保持 `SukiUI` 原始 Blue 主题和 `.scenic` `GlassCard.ScenicPanel` `Opacity="0.82"` 不被破坏。

### 5.3 自动化验收命令清单

#### A. `MFAAvalonia` 桌面端构建与全部 6 个测试工程
```powershell
cd D:\a-maa-dev\MFAAvalonia

# 1. 全量 XAML + C# 编译检查（验证 CompiledBindings）
dotnet build MFAAvalonia.Desktop/MFAAvalonia.Desktop.csproj -c Debug -p:Platform=x64
dotnet build MFAAvalonia.Desktop/MFAAvalonia.Desktop.csproj -c Release -p:Platform=x64

# 2. 全部单元测试与无头 UI/样式契约测试（全部必须 0 失败）
dotnet test MFAAvalonia.Core.Tests/MFAAvalonia.Core.Tests.csproj -c Release
dotnet test MFAAvalonia.Background.Tests/MFAAvalonia.Background.Tests.csproj -c Release
dotnet test MFAAvalonia.Controller.Tests/MFAAvalonia.Controller.Tests.csproj -c Release
dotnet test MFAAvalonia.OptionDefaults.Tests/MFAAvalonia.OptionDefaults.Tests.csproj -c Release
dotnet test Markdown.Avalonia.Html.Tests/Markdown.Avalonia.Html.Tests.csproj -c Release
dotnet run --project tests/InventorySnapshot.Tests/InventorySnapshot.Tests.csproj
```

#### B. `MBCCtools` 共享 Python 与资源完整性检查
```powershell
cd D:\a-maa-dev\MBCCtools
python -m unittest discover -s tests
python -m unittest tests/test_nightingale_and_guild_war.py
python tools/check_resource.py resource/base
```

### 5.4 桌面端实机/模拟器联调检查项
1. **日常与公会战（ADB 模拟器）**：勾选「夜莺助手快捷任务跳转」启动后，`AgentHelper` 成功拉起带 `NightingaleClickRow` 的 Python Agent；遇到灰烬之潮在首位时可正常向下翻行并完成捐赠与提交成绩。
2. **抽卡采集与档位互通**：在抽卡页点击开始采集可实际启动任务并实时刷新进度；中断时仅显示部分完成警告色横幅；`.xml`/`.xlsx`/海报导出正常；`legacy` 分类可隐藏；Excel 导入能正确归一化异形干员名与带分隔符时间戳。
3. **仓库盘点与对比**：开始盘点可实际启动；历史下拉列表不包含当前快照自身；对比时 4 个货币卡显示 `+/-delta` 且搜索令统计不重不漏；重命名当前对比快照后对比栏名称即时刷新。
4. **资源热更新与进程内重载**：触发 `MBCCtools` 资源热更新后 `agent/python/` 完好无损，`.resource-version` 正确更新且能拒绝旧时间戳包；更新后无需重启 EXE 即可让下一轮运行加载新 `MaaResource` 与 Python Agent。
5. **双主题与壁纸外观**：浅色（`#ECECEF`）与深色（`#09090B`）模式下无蓝色漩涡噪点、无彩虹渐变文字、无 `White` 前景淹没于钛白主色、无暗色下 `LightGray` 白框、卡片无多余嵌套边框；开启自定义 `.scenic` 壁纸时字体与面板对比度正常。

---

## 附：Codex 执行回执（实施完成后由 Codex 填写）
- **Windows x64 本地验收包（2026-12-10）**：`D:\a-maa-dev\MBCCtools\artifacts\desktop\MBCCtools-PC-win-x64-20261210-102100165.zip`。完整解压到新目录，运行 `Start-MBCCtools.cmd`。同目录提供 `.sha256` 文件。
- **实际修改范围**：MFAAvalonia 桌面任务启动、Agent 运行时、抽卡与仓库页面、应用层主题/设置、资源校验和重载。MBCCtools 共享档案处理、资源发布工作流，以及 `tools/build_local_gui.ps1` 和 `tools/copy_desktop_python.py`。
- **测试结果**：Windows x64 Release 自包含发布、最终 ZIP 哈希核对、解压后主窗口初始化、打包后的原生 Agent 握手和合成抽卡回放均通过。桌面 5 个自动化测试工程共 599 通过、2 跳过，仓库快照契约检查通过。Python 102 通过、1 跳过。
- **本轮仍待验收**：ADB 模拟器实际采集、真实资源下载及运行中更新、宽窄窗口与自定义壁纸的主界面观感。Fork 尚无正式桌面 Release；本地测试包使用当前 fork 源码编译。主任务工具栏的合并重构属于后续界面工作。
