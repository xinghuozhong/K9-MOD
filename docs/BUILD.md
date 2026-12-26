# 本地构建与验证

以下命令从仓库根目录执行。示例路径可自行替换。所有游戏输入、还原脚本、引擎和生成目录都放到仓库外。首次运行先执行 `python -B check_repo.py`。

## 准备

- Windows x64、Python 3.10 或更高版本。直接使用 Python 标准库。不要用 `-O` 关闭打包断言。
- 自己合法取得的 0.03-fix4 干净游戏数据。已验证的 EXE SHA-256 为 `d17a4d9097cd302dd9500dfc0ae81e6913fb3802b4ee5cd8ca865d033255ef3f`。
- `$base` 是干净解包目录，根层有 project.binary、.godot、原始 .gdc 和 .gd.remap。不要用已安装的副本作输入。
- `$src` 是单独的本地脚本目录。原适配用 GDRE 2.7.4，还原结果必须匹配 [fix4-base.json](../fix4-base.json) 中 18 个 source 摘要和相对路径。不要把目录拍平，也不要手动转码。
- Godot 4.7.2 Windows x64 控制台版，保留同目录的引擎主程序。仅需构建时可跳过引擎测试步骤。

```powershell
$base = 'D:\K9-local\base'
$src = 'D:\K9-local\original-scripts'
$output = 'D:\K9-local\game-01'
$runtime = 'D:\K9-local\godot'
$engine = Join-Path $runtime 'Godot_v4.7.2-stable_win64_console.exe'
(Get-Content fix4-base.json -Raw | ConvertFrom-Json).scripts.PSObject.Properties.Name
python -B build_dev.py $base $src $output
python -B verify_dev.py $engine $output
```

输出目录必须尚不存在。构建器先校验输入和每个补丁结果，再复制到新目录并停用 18 个重定向。摘要错误通常来自游戏版本、还原工具、换行或目录层级差异。请核实来源，不要用当前错误文件的摘要覆盖基线。

验证器建立临时 Windows 用户数据目录，设置 APPDATA、LOCALAPPDATA 和 K9_TEST_SAVE，顺序跑 19 组检查。开头打印日志位置。不要在玩家环境直接运行单项存档脚本。手动启动开发副本可用 `& $engine --path $output`，请先备份自己的 K9 进度。

## 修改原版接入点

每个脚本有一个 `.k9patch`。行头 `@@ 起始偏移 删除行数` 使用原始脚本的零基行偏移，后面的每个 `+` 行表示插入内容。补丁不记录被删原文或未改上下文。合并只对摘要匹配的原始文件执行。

先成功构建，在本地输出中编辑对应脚本。例如编辑 `$output\factory\gate_rules.gd` 后运行以下命令。

```powershell
python -B refresh_patch.py $src $output factory/gate_rules.gd
python -B check_repo.py
git diff -- patches/factory/gate_rules.gd.k9patch fix4-base.json
python -B build_dev.py $base $src 'D:\K9-local\game-02'
python -B verify_dev.py $engine 'D:\K9-local\game-02'
```

脚本只重生成指定入口的改动与 patched 摘要。审阅新增行是否误带原文。普通 MOD 代码直接改仓库内的 `mods/k9/`，不用生成补丁。

## 构建 Windows 安装器

另需 .NET Framework 4.x 的 64 位 csc.exe，以及配套的 `Godot_v4.7.2-stable_win64.exe` 与 `Godot-LICENSE.txt`。引擎、开发目录路径避免逗号。构建目录和 ZIP 需使用新路径。

```powershell
$build = 'D:\K9-local\setup-01'
$archive = 'D:\K9-local\K9-local.zip'
python -B installer/build.py $base $output $runtime $build
python -B installer/package.py $build $archive
```

构建器检查完整 fix4 文件清单、引擎和补丁结果，从当前源码读取资源列表，无需旧版 ZIP。需要立绘时，先把有权使用的文件放到 `mods/k9/art/`，然后从头构建。默认源码不含图。不同素材集合的安装清单有差异，请用安装时的同一份安装器卸载。打包产物仅供本地验证，分发前请读 [权利说明](../NOTICE.md)。

新版安装包随附 LICENSE、NOTICE.md、ASSET_RIGHTS.md 与 Godot-LICENSE.txt。打包不会自动交付完整对应源码，请按[发布清单](RELEASE.md)另行核对。

QA.exe 不进玩家 ZIP。它只应在临时目录里使用。将游戏副本放在专用测试目录，目录内另建 QA-sandbox.txt。运行 `QA.exe install 游戏副本路径` 和 `QA.exe remove 独立安装目录` 会真实安装和卸载。请勿对玩家目录运行。
