# AppHouse · Windows 程序屋

<img align="right" src="assets/preview.png" alt="AppHouse 图标" width="88">

AppHouse 是一个 macOS Launchpad 风格的 Windows 应用启动器。它把你挑选的应用快捷方式放在圆角毛玻璃面板里，支持名称、中文拼音和拼音首字母搜索。可以直接从开始菜单打开，也可以把它放进 Nexus Dock。

**[下载最新版](https://github.com/helloalbert2010/apphouse-windows/releases/latest)** · [管理应用](#管理应用) · [接入 Nexus](#接入-nexus)

## 安装

支持 **Windows 11 x64**，使用系统的 **.NET Framework 4.8 或更高的 4.x 版本**。安装到当前 Windows 用户，无需管理员权限，也无需安装 Nexus 或 Wallpaper Engine。

1. 打开 [GitHub Releases](https://github.com/helloalbert2010/apphouse-windows/releases/latest)，在 **Assets** 下下载 `AppHouse-<版本>-win-x64.zip`。GitHub 自动生成的 **Source code** 压缩包不包含可直接安装的程序。
2. 右键单击 ZIP，选择 **全部解压缩**。打开解压后的文件夹，双击 **Install.cmd**。
3. 安装完成后，打开 Windows **开始**菜单，搜索并打开 **AppHouse**。
4. 第一次打开时，点击右上角 **⋯ → 打开应用文件夹**，把你要显示的快捷方式复制进去。默认应用文件夹是 `%LOCALAPPDATA%\AppHouse\Apps`。

## 管理应用

用右上角 **⋯ → 打开应用文件夹** 找到当前使用的文件夹。里面的快捷方式就是程序屋显示的内容。

| 操作 | 做法 |
| --- | --- |
| 添加桌面快捷方式 | 将桌面上已有的快捷方式（`.lnk`）复制到应用文件夹。 |
| 添加已安装的应用 | 在开始菜单搜索应用，右键选择 **打开文件位置**，再复制找到的快捷方式。没有这个选项时，按 `Win + R` 输入 `shell:AppsFolder`，右键单击应用并选择 **创建快捷方式**，同意放到桌面后再复制。 |
| 添加网页 | 在应用文件夹内右键选择 **新建 → 快捷方式**，输入完整的网址。也可以复制已有的互联网快捷方式（`.url`）。 |
| 修改名称 | 在资源管理器中重命名快捷方式。名称过长时，网格会显示省略号，鼠标停在图标上可看全名。 |
| 移除应用 | 删除应用文件夹里的快捷方式即可。对应的应用会保留在电脑上。 |
| 使用现有文件夹 | 选择 **⋯ → 选择应用文件夹…**。AppHouse 会读取里面的快捷方式和普通子文件夹，保留文件原位。通过 **恢复默认文件夹** 可切回默认位置。 |

文件变化通常会自动反映到面板里。也可以按 `F5` 或在菜单里点 **刷新应用**。图标按名称排序，目前没有拖动排序功能。

### 浏览和搜索

- 默认的图标网格每行最多显示 7 个应用。屏幕空间充足时，可看到四行完整图标和第五行的一部分。滚动即可查看其余应用。
- 打开后可以直接输入应用名称、中文拼音或拼音首字母。点击图标，或用方向键选择后按 `Enter` 打开。
- 按 `Ctrl + L` 全选搜索框里的文字，按 `Esc` 关闭面板。右上角菜单可以切换 **图标网格** 和 **列表**。

## 接入 Nexus

Nexus 是可选的。安装程序不会修改现有的程序坞。

1. 按 `Win + R`，输入 `%LOCALAPPDATA%\Programs\AppHouse` 并回车。
2. 将里面的 **AppHouse.lnk** 拖到 Nexus 程序坞。Windows 可能只显示名称 **AppHouse**，可通过快捷方式箭头或文件属性识别。
3. 点击新图标测试。若要替换以前的文件夹入口，确认新入口能正常打开后，就可以在 Nexus 中移除旧图标。原来的文件夹会保留。

也可以通过 Nexus 的项目属性手动指定命令和图标。在资源管理器打开安装文件夹后复制实际文件路径。命令选 **AppHouse.exe**，图标选同目录中的 **AppHouse.ico**。

## 升级和卸载

- **升级**时先关闭 AppHouse，再下载并解压新版本，双击其中的 `Install.cmd`。安装路径保持不变，原有的应用文件夹、快捷方式和视图设置都会保留。
- **卸载**时先关闭 AppHouse，再进入 `%LOCALAPPDATA%\Programs\AppHouse`，双击 `Uninstall.cmd`。卸载会移除程序和开始菜单入口，保留应用文件夹与设置。如果手动添加了 Nexus 图标，也可在 Nexus 里移除。

## 毛玻璃与隐私

启用 Windows 透明效果时，AppHouse 在面板打开前取样一次它将覆盖的屏幕区域，并在内存中缩小和模糊画面。画面不会写入文件或由 AppHouse 上传。动态壁纸会在下次打开时重新取样。

要关闭取样，请在 Windows **设置 → 个性化 → 颜色** 中关闭 **透明效果**。AppHouse 会在重新打开后使用实色背景。Windows 高对比度模式使用系统背景色。

## 常见问题

| 问题 | 检查方法 |
| --- | --- |
| 安装报缺少文件 | 确认下载的是 Releases 中的 Windows 安装包，并解压了整个 ZIP。请从解压后的文件夹运行 `Install.cmd`。 |
| Windows 提示无法验证发布者 | 当前安装包未进行代码签名。请确认 ZIP 来自本项目的 GitHub Releases 页面。受组织安全策略管理的设备请联系管理员。 |
| 安装或卸载提示程序正在运行 | 关闭程序屋面板后再重试。 |
| 开始菜单里找不到 AppHouse | 确认安装提示成功。在资源管理器地址栏输入 `%LOCALAPPDATA%\Programs\AppHouse`，可直接双击其中的 `AppHouse.exe`。 |
| 面板为空或缺少某个应用 | 检查 **打开应用文件夹** 指向的位置和里面的快捷方式。清空搜索框，再按 `F5`。如果选择了外接硬盘或网络位置，也要确认该位置已连接。 |
| 点击图标无法打开应用 | 先在资源管理器里双击同一快捷方式。如果也打不开，请重新为目标应用创建快捷方式。 |
| 想反馈问题 | 在 [GitHub Issues](https://github.com/helloalbert2010/apphouse-windows/issues) 附上 Windows 版本、AppHouse 版本和复现步骤。公开截图前请遮住私人应用和文件。 |

## 从源码构建

在 Windows 11 x64 上，用 Windows PowerShell 克隆、构建并运行

```powershell
git clone https://github.com/helloalbert2010/apphouse-windows.git
Set-Location apphouse-windows
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\build.ps1
.\bin\AppHouse.exe
```

构建脚本使用 .NET Framework 自带的 C# 编译器和 WPF 组件。输出为 `bin\AppHouse.exe` 和 `bin\AppHouse.ico`。安装和卸载脚本位于 [`public/`](public/)。

`package.ps1` 会在 `dist/` 生成安装 ZIP 和校验文件。运行 `test-package.ps1` 可在临时目录验证安装、升级、快捷方式和卸载。测试保留用户数据，并且不会改动当前用户的开始菜单或 Nexus。

如果想校验下载，可在 PowerShell 中运行 `Get-FileHash .\AppHouse-1.2.1-win-x64.zip`（按实际下载的文件名填写），然后与 Releases 里同名 `.sha256` 文件的第一列比较。

## English quick start

AppHouse is a Launchpad-style Windows 11 x64 app launcher with a frosted panel and search. Download the Windows ZIP in [Releases](https://github.com/helloalbert2010/apphouse-windows/releases/latest), extract it, and run `Install.cmd`. Open **AppHouse** from Start. Copy shortcuts into `%LOCALAPPDATA%\AppHouse\Apps`, or use the top-right menu to choose an existing folder. The app interface is in Simplified Chinese.

Nexus is optional. To pin AppHouse to your dock, drag `%LOCALAPPDATA%\Programs\AppHouse\AppHouse.lnk` to Nexus. To uninstall, close AppHouse and run `Uninstall.cmd` in the installed folder.
