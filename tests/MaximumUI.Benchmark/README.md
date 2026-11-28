# MaximumUI 独立程序集基准

此项目不加入解决方案，也不会复制到插件发布目录。它通过显式 `MaximumUiAssembly` 路径加载要测量的真实 DLL；基准源码对两次构建相同。`UseFixedApi=true` 额外启用修复版本的实际 `ViewBuildSchedule` 和 `LayoutCache`，未复制两者的实现。程序集命名为 `MaximumUI.Tests` 是为了使用库已有的测试友元权限。

需要 .NET SDK 9。先分别构建原始和修复版本的 `MaximumUI.dll`，保留在两个独立目录；构建当前 `src/MaximumUI.Tests/MaximumUI.Tests.csproj` 可同时准备真实 UnityEngine 编译引用。也可显式传入 `UnityEngineAssembly` 路径。

下面的 DLL 路径须替换为本机绝对路径；不同的 `BenchmarkVariant` 保留各自的输出和中间文件，避免将同名程序集混在一个进程内。

```sh
dotnet build src/MaximumUI.Tests/MaximumUI.Tests.csproj -c Release

dotnet build tests/MaximumUI.Benchmark/MaximumUI.Benchmark.csproj -c Release -p:MaximumUiAssembly=/absolute/path/to/baseline/MaximumUI.dll -p:BenchmarkVariant=baseline
dotnet bin/Release/MaximumUI.Benchmark/baseline/MaximumUI.Tests.dll

dotnet build tests/MaximumUI.Benchmark/MaximumUI.Benchmark.csproj -c Release -p:MaximumUiAssembly=/absolute/path/to/fixed/MaximumUI.dll -p:UseFixedApi=true -p:BenchmarkVariant=fixed
dotnet bin/Release/MaximumUI.Benchmark/fixed/MaximumUI.Tests.dll
```

场景：1000 个 Label、150 帧、每帧 2 个 GUI 事件；每种模式先预热 3 次（每次 25 帧），再测量 5 次并输出中位耗时。

另新增高刷新多窗口查询基准：1 / 8 / 16 个独立 `UiQueryStore`，每窗口 1024 项，240 帧且每帧模拟两个 IMGUI 事件；提前填充池和身份缓存，采样 3 次取中位耗时及线程分配字节。该微基准可对比 512 项上限时期的分配回归，但不代表 Unity 实际渲染或 GPU 帧率。每次运行都断言控件数量、末行路径、树构建次数和布局次数。分配量来自 `GC.GetAllocatedBytesForCurrentThread()`，不含建立测量对象之前的分配。

| 模式 | 行为 |
|---|---|
| `mode=0` | 每次事件重新构建树并布局；原始 DLL 与修复 DLL 都可运行 |
| `mode=1` | 修复版本默认每帧构建一次，相邻事件复用布局 |
| `mode=2` | 修复版本按需构建；没有状态变化的整个测量期间只构建一次 |

2026-10-23，.NET 9.0.319，在独立工作树构建原始 `17f2d36` DLL 并使用相同源运行的记录：

| DLL / 模式 | 树构建 / 布局 | 中位耗时（ms） | 线程分配（字节） |
|---|---:|---:|---:|
| 原始 / 每事件 | 300 / 300 | 40.626 | 126,662,440 |
| 修复 / 每事件 | 300 / 300 | 44.431 | 126,662,440 |
| 修复 / 每帧 | 150 / 150 | 19.913 | 63,338,576 |
| 修复 / 按需空闲 | 1 / 1 | 0.133 | 422,432 |

收益来自减少重复构建与布局，表中没有证据表明单次布局吞吐变快。按需模式适用于通过 `SetState` / `MarkDirty` 显式失效的视图。基准不执行 Unity 原生绘制、输入分发或游戏逻辑，不能转换为游戏 FPS，也没有验证 GPU 开销。

`python scripts/test.py --benchmark` 是另一种用途：它执行全部回归测试，并在**同一修复后程序集**中比较三种调度策略。该命令不会自动构建或加载历史 DLL；它的输出不能称为直接版本前后对比。本项目则用于独立 DLL 对比，保留独立预热和中位数测量。

## 多窗口生产路径对比与 SDK 签名

`--stress output.csv` 使用同一份基准源分别链接两个版本的真实 `MaximumUI.dll`。每个场景有 1、8、16 个独立窗口，预热两次后采样五次，输出中位数、最小值、最大值及线程托管分配中位数；同名 JSON 还保留五次原始采样和环境/测量范围。建立控件、缓存预热、JIT 与显式 GC 均在计时之外；`renderer_layout_new_tree` 与 `modal_retained_unrelated_tree` 明确把场景本身需要的新树构建纳入计时。CSV 的 `iterations` 是实际循环次数，不能把不同场景的总耗时当成同一帧的占用或相加后换算 FPS。

扩展场景需要两个版本都使用 `-p:UseFixedApi=true` 构建，并拥有当前使用的内部接口（本轮基线为 `e92bdce`）。不带此属性时仍保留历史每事件基准，可链接缺少新内部接口的早期版本；不能用早期 `17f2d36` DLL 运行新的 `--stress` 场景。

| 场景 | 实际被测生产路径 |
| --- | --- |
| `query_record` / `query_record_lookup` | 1024 项查询登记；后者每次登记后立即查询同一项，覆盖中途读取索引。 |
| `navigation_register` / `navigation_walk_4_cycles` | 1024 项导航登记和四次完整焦点循环。 |
| `modal_retained_no_dialog` / `modal_retained_unrelated_tree` | 无对话框的保留树检查；后者每个事件先构建不相连的新子树。 |
| `modal_retained_dialog_at_end` | 1024 个普通控件之后保留一个可见对话框，检查缓存的成功子树路径。 |
| `layout_retained_idle` / `renderer_layout_remeasure` / `renderer_layout_new_tree` | 每窗口 256 项的缓存命中、已有控件重测、重新构建控件后重测。 |
| `draw_reused_mixed` / `draw_reused_polyline` | 渲染器私有 `DrawList` 的 1024 个混合命令或闭合折线。 |
| `widget_paint_reused` | 真实 `WidgetPainter` 向私有可复用 DrawList 输出 256 个控件。 |
| `input_focused_hover` | 真实 `InputDispatcher` 保持第 1024 项焦点和鼠标捕获后分发移动事件。 |
| `mount_route_idle` | 实际挂载输入路由，覆盖多窗口可见顺序。 |
| `state_ids_keyed` / `state_ids_key_path_suffix` | 每窗口 1024 项的实际 `RenderContext.StateId`；后者混用 Key/Path 身份并在四种后缀之间切换。 |
| `state_ids_saturated_4096` | 每窗口 4096 个稳定 Key，超过 2048 项缓存上限，检查顺序遍历时的饱和退化。 |

普通场景为 120 帧 × 每帧 2 个逻辑事件；绘制场景只执行 120 次，模拟每帧一次 Repaint。重测/新树场景执行 60 次；挂载路由执行 24,000 次以避免短采样误差；导航循环执行 4,096 次。每个场景断言控件数量、路径、焦点或输入归属，没有复制生产实现来替代测量。

内部布局复用仅供 `ImguiRenderer` 使用，基准在初始化阶段反射选择与被测渲染器一致的 `LayoutCache(LayoutEngine, bool)` 私有模式；旧 DLL 没有此构造函数时采用其原有的公开模式。计时循环不使用反射。公开 `LayoutCache` 的快照语义由回归测试另外验证。

例如已分别构建 `baseline` 和 `optimized` 两个输出目录后：

```sh
DOTNET_TieredCompilation=0 dotnet bin/Release/MaximumUI.Benchmark/baseline/MaximumUI.Tests.dll --stress baseline.csv
DOTNET_TieredCompilation=0 dotnet bin/Release/MaximumUI.Benchmark/optimized/MaximumUI.Tests.dll --stress optimized.csv

# 可选第三个参数按场景名称筛选，用于检查具体回退；例如 navigation 或 modal。
DOTNET_TieredCompilation=0 dotnet bin/Release/MaximumUI.Benchmark/optimized/MaximumUI.Tests.dll --stress navigation.csv navigation

# 导出稳定排序的公开/受保护类型、成员、参数、泛型约束和枚举常量。
dotnet bin/Release/MaximumUI.Benchmark/baseline/MaximumUI.Tests.dll --api baseline-api.txt
dotnet bin/Release/MaximumUI.Benchmark/optimized/MaximumUI.Tests.dll --api optimized-api.txt
diff -u baseline-api.txt optimized-api.txt
```

本次对比固定关闭 .NET 分层编译，两个进程使用相同 SDK、相同环境与相同源，并避免同时构建或运行其他基准。极短的缓存命中场景只应观察分配和数量级，不能从不足 0.1ms 的差值推导可靠百分比。SDK 签名导出包含程序集身份、成员访问级别、返回/参数类型、默认值、自定义修饰符和泛型约束；它不以私有字段或编译器生成实现变化判断 API 不兼容。

这些结果只覆盖生产代码的托管部分。Unity 原生 GUI、真实字体、GPU、游戏负载和 Unity Mono/JIT 不在 .NET 9 宿主中；必须另做游戏内帧耗时、输入、滚动和模态验收，不能声称这里测得游戏帧率。
