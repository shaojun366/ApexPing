# ApexPing

把 Apex 的信号轮盘带到 Windows 桌面。本机离线运行，支持透明置顶信号、音效、图片表情和系统托盘。

![ApexPing 界面](docs/settings.png)

## 运行

解压 `ApexPing-0.2.1-win-x64.zip`，双击 `ApexPing.exe`。开发目录中的程序位于 `dist\ApexPing\ApexPing.exe`。

- Windows 10 / 11，64 位；需要 .NET Framework 4.8（较新的 Windows 系统一般已内置）。
- 不需要 Node.js、Python、管理员权限或联网。
- 本地构建没有代码签名。
- 关闭设置窗口会收起到托盘；右键托盘图标 → **退出** 才会结束程序。

## 操作

| 操作 | 默认按键 |
| --- | --- |
| 标记「前往这里」 | 单击鼠标中键 |
| 标记「发现敌人」 | 快速双击鼠标中键 |
| 打开信号轮盘 | 按住鼠标中键；移动选择，松开发送 |
| 打开表情轮盘 | 按住 F8；移动选择，松开发送 |
| 取消 | Esc、右键，或移回起点中心再松开 |
| 暂停 / 恢复 | Ctrl + Alt + P |
| 打开设置 | 单击托盘图标 |

轻点判定为 220 ms 内松开。双击判定为两次释放间隔不超过 320 ms，位置相差不超过 32 个逻辑像素；第二次点击会把刚才的位置标记替换为敌人标记。按住约 140 ms 或开始移动后显示轮盘。中心取消区半径为 83 个逻辑像素，与内圆边界一致，随轮盘大小设置缩放。手势最长 15 秒。

信号键可选中键、Alt + 中键、鼠标侧键 4 / 5、F6、F7；表情键可选 F8、F9 或关闭。其他修饰键组合保留给系统。默认中键会取代其他应用的中键行为，使用自动滚动或中键关闭标签时，可改为 Alt + 中键或先暂停。

若默认暂停快捷键注册失败，依次尝试 **Ctrl + Alt + Shift + P**、**Ctrl + Shift + F10**；界面会显示实际使用的快捷键。均失败时仍可使用托盘或窗口中的暂停按钮。

## 轮盘与 Apex 的对应关系

布局依据 [EA 官方 Arsenal 更新说明及轮盘参考图](https://www.ea.com/technology/news/arsenal-patch-notes)。这是对该官方参考布局的桌面实现，不宣称跟随每次游戏更新自动同步。

| 方向 | 信号 | 官方图中名称 |
| --- | --- | --- |
| 上 | 避开这里 | Avoid |
| 右上 | 敌人声音 | Enemy Audio |
| 右 | 搜索物资 | Looting |
| 右下 | 进攻这里 | Attack |
| 下 | 在此集合 | Regroup |
| 左下 | 防守这里 | Defend |
| 左 | 观察这里 | Watching |
| 左上 | 敌人活动 | Enemy Activity |

「前往这里」与「发现敌人」通过单击 / 双击发送，不占用上述八个扇区。图标使用 WPF 矢量代码按官方参考形状重绘，**不是游戏原始贴图**；内置声音是合成提示音，**不是游戏语音或原声**。

## 表情、声音和设置

![角色语音设置](docs/voices.png)

- **图片表情**：8 个位置可分别导入 PNG、JPG、BMP、GIF，每张不超过 10 MB。GIF 仅显示首帧；不支持动态表情和 WebP。
- **角色语音**：偏好设置顶部的「角色语音」可一键切换整套中文语音，包含轮盘 8 项、单击标记与双击报敌，共 10 种信号；立即生效并自动保存。可选择「内置提示音」恢复合成音效。
- **音量**：拖动滑块立即影响当前播放。0.2.1 修复了新文件首次播放可能过响的问题：先静音加载，加载完成后重新应用音量，再播放；快速切换时取消旧文件的待播放请求。
- **本机语音库**：当前本地版本附有从本机游戏中文资源提取的 28 位角色语音，共 280 条，格式为 48 kHz / 16 位 / 单声道 PCM WAV。源码仓库不含这些本地游戏素材。
- **自定义声音**：选择信号后可试听、导入 WAV 或让此项使用提示音。单独修改时会切换至「自定义音效」，其余 9 项保留当前角色的声音；之后切换角色再返回「自定义音效」，仍可恢复这些设置。音量和静音对所有模式统一生效。
- **显示**：信号大小、轮盘大小、停留时间，以及保留最后一个信号。
- **行为**：全屏自动暂停默认开启；登录 Windows 时启动默认关闭。
- **存储**：`%APPDATA%\ApexPing\settings.json`，自定义素材复制到同目录下的 `images` / `sounds`。整套角色语音从程序旁的 `voice-packs` 读取，请保留该文件夹；缺失或损坏的语音包会跳过或回退到提示音。替换和恢复默认不会删除旧素材文件。
- **旧版迁移**：首次启动 ApexPing 时，若新目录尚无设置，会从 `%APPDATA%\ApexPing` 复制设置和已导入的图片、声音，并更新素材路径；旧数据保留。已有的登录启动项也会更新。使用 `--data-dir` 时不执行迁移。
- **故障恢复**：设置写入采用临时文件与原子替换，上一份设置保存为 `.bak`。损坏设置会备份为 `settings.invalid-*.json` 后使用默认值。
- **卸载**：先关闭登录启动，再从托盘退出，删除程序目录即可。需要清空个人设置时再删除 `%APPDATA%\ApexPing`。

## 录屏、全屏与多显示器

叠加层位于普通桌面窗口之上，点击穿透，不主动抢走当前程序焦点。每个显示器各有一个叠加窗口，使用屏幕物理坐标和每屏 DPI 换算；显示器插拔时重建。屏幕边缘的轮盘会向内避让，选择方向仍以鼠标按下位置为起点。

- 录制 / 共享时选择 **整个显示器** 或 **显示器采集**。单窗口共享、游戏采集和部分捕获实现可能不含透明叠加层；需在使用的录制软件中确认。
- 默认在前台程序占满显示器时暂停触发；若需要在无边框全屏应用上使用，可关闭此设置。
- 独占全屏、UAC 安全桌面、锁屏和部分管理员窗口不保证可用。
- 锁屏会暂停；解锁后手动恢复。
- 不与好友联网，不读游戏数据，不注入游戏，不发送遥测。只是本机桌面工具。

## 从源码构建

在 Windows PowerShell / PowerShell 中执行：

```powershell
.\build.ps1 -Test -Package
```

使用 Windows 的 .NET Framework C# 编译器，**无需下载 NuGet 包或安装 .NET SDK**。若本地存在 `voice-packs/all-legends-zh-CN/catalog.json`，构建时会一并复制该语音库到程序旁的 `voice-packs` 文件夹；没有语音库也可以构建运行，使用内置提示音或自行导入 WAV。输出：

```text
dist/ApexPing/ApexPing.exe
dist/ApexPing/ApexPing.exe.config
dist/ApexPing-0.2.1-win-x64.zip
```

`.\run.ps1` 会在首次运行前自动构建。也可以通过 Visual Studio 打开 `src\ApexPing.csproj`（需要 .NET Framework 4.8 开发组件）。

### 验证

`build.ps1 -Test` 会验证首播与重播音量一致、异步加载期间的音量更改、快速切换及取消播放，并用静音 WAV 检查真实 WPF 播放器；还会验证角色语音切换、10 种信号映射、选择持久化、单项修改保留其余语音，以及缺失 / 损坏语音包的回退。它执行的核心检查，包含扇区边界、取消、双击判定、配置归一化、损坏文件恢复、原子保存、更名迁移、旧声音设置迁移和导入限制；另运行输入线程与真实定时器的回归检查，覆盖持续按住、松开、取消、暂停和 15 秒超时，约需 20 秒。输入检查直接送入回调，不向其他应用注入按键。

真实桌面自检：

```powershell
$process = Start-Process .\dist\ApexPing\ApexPing.exe -ArgumentList '--smoke-test --data-dir .test-data\smoke' -PassThru
$process.WaitForExit()
Get-Content .test-data\smoke\smoke-test.txt
```

自检实际创建 WPF 窗口、安装原生钩子、检查透明层原生样式和焦点，执行轮盘发送 / 取消 / 暂停 / 双击替换，并输出界面截图。它不替代真实鼠标手势、混合 DPI 多屏、音频试听和 OBS 等外部软件的验收。`--data-dir` 用于隔离测试设置；`--tray` 隐藏启动。

## 项目结构

```text
src/Core.cs            信号定义、方向算法和设置持久化
src/InputService.cs    独立线程的鼠标 / 键盘钩子与手势生命周期
src/Native.cs          Win32 接口
src/Overlay.cs         多屏透明窗口、动画、单击 / 双击发送
src/Artwork.cs         图标、轮盘绘制和图片读取
src/SettingsWindow.cs  中文设置界面
src/AudioService.cs    合成 WAV 和 WPF 音频适配
src/AudioPlayback.cs   静音加载、音量同步和异步播放生命周期
src/VoicePacks.cs      角色语音库、信号映射和自定义音效切换
src/Program.cs         启动、单实例、快捷键、托盘和生命周期
src/SmokeTest.cs       真实 WPF / Win32 自检
tests/CoreTests.cs     不依赖第三方测试框架的核心检查
tests/InputTests.cs    输入线程与定时器的持续按住回归检查
tests/VoicePackTests.cs 角色切换、配置兼容、信号映射和损坏语音包容错
tests/AudioTests.cs    首播音量、重复播放、快速切换、取消与真实 WPF 静音播放
```

## 参考与声明

桌面交互创意参考 [darrenprx/lolPing](https://github.com/darrenprx/lolPing)。本项目独立实现，未复制该项目的代码或游戏素材。Apex 轮盘视觉参考 [EA 官方图片](https://media.contentapi.ea.com/content/dam/apex-legends/common/articles/arsenal-patch-notes/apex-legends-arsenal-patch-notes-asset-05.png.adapt.1920w.png)，详细对照见 [docs/references.md](docs/references.md)。

项目代码采用 MIT 许可证。Apex Legends 及相关标识属于 EA / Respawn Entertainment；本项目是非官方桌面工具，与其无关联，也未获其认可。游戏名称、商标及第三方素材不因本项目代码许可证而重新授权。
