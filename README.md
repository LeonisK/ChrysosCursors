# 逐火指针 · Chrysos Cursors

《崩坏：星穹铁道》翁法罗斯主题的 Windows 鼠标指针工具。13 位黄金裔各有 16 个静态表情，共 208 个独立动作。默认的「逐火同行」把 13 位角色放进同一套方案，输入文字时那刻夏批论文，移动时赛飞儿背着钱袋跑，忙碌时蝴蝶停在遐蝶鼻尖。

[下载 MSI 安装包](https://github.com/LeonisK/ChrysosCursors/releases/download/v1.0.6/ChrysosCursors-1.0.6.msi) · [下载便携版](https://github.com/LeonisK/ChrysosCursors/releases/download/v1.0.6/ChrysosCursors-1.0.6-portable.zip) · [全部版本与校验值](https://github.com/LeonisK/ChrysosCursors/releases)

![逐火同行桌面版，右侧是翁法罗斯双环星带和麦田](docs/preview.png)

## 使用

1. 在 Windows 10 或 11 上安装 MSI，或解压便携版后运行「逐火指针.exe」。需 .NET Framework 4.7.2 或更高版本。程序和安装包未签名。只想试用时，打开便携版内的「悬停试用.html」即可。
2. 选角色，将鼠标移到状态格里试用。右侧可以切换星空、浅色和深色背景。选好小、中、大后点击「应用到桌面」，已启用的方案可直接切换大小。成功保存到 Windows 后，关闭窗口仍然有效。
3. 点击「恢复原指针」还原之前的方案。安装版卸载时尝试恢复，便携版请先恢复再删除。备份和指针保存在 `%LOCALAPPDATA%\ChrysosCursors`。
4. 「导出指针包」包含 13 套单人方案与 1 套混搭方案，每个 CUR 文件带 32、48、64、96、128 和 256 像素六种分辨率。

**指针明暗**

把鼠标移到「原色、稍暗、较深、更深」上对比跟手指针。角色和符号一起调整，右侧大图保持原有明暗作为对照。已应用到桌面的方案点击档位会立即更新。其他角色可先试用，选好后点「应用到桌面」。导出包沿用所选档位。

**从旧版升级**

安装更新会保留当前桌面方案和备份。相较于 v1.0.4，人物放大约 15%，箭头缩小 30%。指针保留原有透明边缘，高光降低约 15%，加深了暗部线条，顶部角色栏保持原样。若已有 v1.0.4 或更早版本的指针在用，打开新版后点击一次「应用到桌面」即可使用新的比例和配色。

**临时使用**

如果 Windows 限制写入指针设置，可在提示中选择「仅本次使用」。程序会在内存里保存启用前的 16 个指针。点击「恢复原指针」或正常关闭窗口时，会逐个还原，保留你后来通过其他软件改动的指针。强制结束进程会丢失临时备份，此时可在 Windows 鼠标属性中重新应用原方案。

本软件与[圣巢指针](https://github.com/LeonisK/SilkCursors)使用不同的安装标识、目录、菜单项和备份。Windows 一次只启用一套指针。切换软件前建议先恢复原指针，避免备份引用后来被卸载的另一款软件。

## 黄金裔图鉴

按下图从上到下排列。点击姓名查看完整表情图。

[昔涟](art/Cyrene.png)、[白厄](art/Phainon.png)、[遐蝶](art/Castorice.png)、[阿格莱雅](art/Aglaea.png)、[缇宝](art/Tribbie.png)、[万敌](art/Mydei.png)、[那刻夏](art/Anaxa.png)、[赛飞儿](art/Cipher.png)、[风堇](art/Hyacine.png)、[海瑟音](art/Hysilens.png)、[刻律德菈](art/Cerydra.png)、[长夜月](art/Evernight.png)、[丹恒•腾荒](art/DanHeng.png)。最后一行为逐火同行。

![Windows 原生指针深浅背景测试](docs/cursors.png)

## 构建与验证

在 Windows PowerShell 中运行 `.\build.ps1`。脚本使用 .NET Framework 自带 C# 编译器、MakeCab 和 Windows Installer，从 art 下的透明底原画生成指针、应用及离线页。输出到 release 和 dist，同版本构建会覆盖已有产物。

构建会调用 Win32 加载并绘制全部 224 个文件，检查热点、六档分辨率及混搭映射，核对 1,248 张角色图的人物比例、透明度、高光和边缘，并检查符号对人物的遮挡范围，用模拟注册表验证切换、备份、回滚和卸载，并渲染全部方案。测试版将桌面写入替换为内存中的指针副本，验证点击恢复、关闭窗口、失败重试和保留其他软件的修改。可另用装有 Playwright 和 Edge 的 Node.js 环境运行 `node tests/browser.cjs` 检查离线页。

[美术分镜与提示词](art/PROMPTS.md) · [使用说明](src/使用说明.txt)

非官方同人软件。角色与相关知识产权归各自权利人。角色表情和场景使用 AI 辅助绘制，未附带官方原图。
