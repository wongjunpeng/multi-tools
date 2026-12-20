# multi-tools

个人效率工具箱，收集为办公和日常生活制作的小工具。每个工具都可以独立使用。

**[随手 PDF](#随手-pdf-工具箱-v11)** 离线整理文档　·　**[随手贴](#随手贴-v11)** 把图片或文字置顶参考　·　**[随手截](#随手截-v10)** 框选屏幕区域并复制或保存

## 随手 PDF 工具箱 v1.1

把发票照片转成 PDF，和报销单合并，再压缩成便于发送的附件。也可以拆分合同、旋转扫反的页面、提取指定页或删除空白页。全部在本机处理，结果另存，重名自动编号。

**[直接下载 PdfToolbox-v1.1-win-x64.zip（Windows x64，4.69 MiB）](https://github.com/wongjunpeng/multi-tools/releases/download/pdf-toolbox-v1.1/PdfToolbox-v1.1-win-x64.zip)** · [发布说明与 SHA-256 校验值](https://github.com/wongjunpeng/multi-tools/releases/tag/pdf-toolbox-v1.1) · [使用与构建说明](pdf-toolbox/README.md)

适用于 Windows 10 / 11 x64，需要 .NET Framework 4.8 或兼容版本。免安装，程序未做数字签名。

### v1.1 新增两项转换工具

- **Word 转 PDF**　通过本机 Word 将可信的 DOC、DOCX 文档按打印质量导出。仅此功能需要安装并激活桌面版 Microsoft Word。
- **PDF 转图片**　按页导出 PNG 或 JPG，支持 96、150、300 dpi。留空导出全部，输入 `1,3-5,2` 可按指定顺序预览和保存五张图片。

![随手 PDF 工具箱在 PDF 转图片界面按第 1、3、4、5、2 页的顺序预览五张 300 dpi PNG](docs/images/pdf-toolbox-v1.1.png)

### 第一次整理文档

1. **完整解压 ZIP**，保留 `engine` 文件夹，双击 `PdfToolbox.exe`。
2. 在左侧选工具，拖入文件或按 **Ctrl + O**。点击 PDF 或图片预览，左右键翻页，按 **Esc** 返回。合并时可用上下箭头调整顺序。
3. 设置页码和保存位置，再点击开始。例如提取时输入 `1,3-5`，将导出第 1、3、4、5 页。

请使用未加密、未签名的普通 PDF。压缩默认保留画质，选「均衡」或「更小」可能损失图片细节。文件没有变小时会跳过导出。

## 随手贴 v1.1

在报销单旁贴一张车票，再把聊天里的项目编号贴成便签。切换窗口时，两份资料仍留在眼前，可以边看边填。每张贴图都能独立移动、缩放、调节不透明度或收起。

**[直接下载 QuickPin.exe（Windows x64，64 KB）](https://github.com/wongjunpeng/multi-tools/releases/download/quick-pin-v1.1/QuickPin.exe)** · [发布说明与 SHA-256 校验值](https://github.com/wongjunpeng/multi-tools/releases/tag/quick-pin-v1.1) · [使用与构建说明](quick-pin/README.md)

适用于 Windows 10 / 11 x64，需要 .NET Framework 4.8 或兼容版本。免安装，EXE 未做数字签名。

v1.1 加入高光边框和柔和投影。即使取消选中，也能看清贴图与下层窗口的边界。投影区域仍可直接点击。

![随手贴的薄荷青车票边框、暖色文字贴和柔和投影，背景为示例差旅报销单](docs/images/quick-pin-v1.1.png)

### 第一次贴图

1. 双击 `QuickPin.exe`，程序在系统托盘待命。
2. 复制图片或文字，也可以用随手截框选后按 **Enter** 复制。
3. 把鼠标移到要放置贴图的位置，按 **Ctrl + Alt + V**。若快捷键冲突，可单击托盘图标贴出，右键更改快捷键。

### 让贴图不挡事

- **看清细节**　滚轮缩放图片，双击还原。按住 Ctrl 滚动可调整不透明度。文字贴支持自动换行和滚动阅读。
- **点击下方窗口**　右键贴图，选择「鼠标穿透」，即可直接操作下方的输入框。点击「退出穿透」恢复。
- **腾出空间**　拖到屏幕左侧或右侧，看到「松开收起」后松手。点击侧边标签即可找回。右键托盘图标还可以隐藏或显示全部贴图。

随手贴仅在主动贴出时读取剪贴板，不联网、不自动保存贴图。关闭贴图或退出程序后，内容无法恢复。

## 随手截 v1.0

随手截是一款免安装的 Windows 区域截图工具。想把表格中的几行数据发给同事时，框选需要的部分，双击复制，就能直接粘贴到聊天框或文档里。也可以把选区另存为 PNG。

**[直接下载 QuickSnip.exe（46 KB）](https://github.com/wongjunpeng/multi-tools/releases/download/v1.0/QuickSnip.exe)** · [发布说明与 SHA-256 校验值](https://github.com/wongjunpeng/multi-tools/releases/tag/v1.0) · [使用与构建说明](quick-snip/README.md)

适用于 Windows 10 / 11 x64，需要 .NET Framework 4.8 或兼容版本。EXE 未做数字签名。

![随手截框选示例表格中的四行任务，显示选区尺寸、调整手柄和取消、保存、复制按钮](docs/images/quick-snip-v1.0.png)

### 第一次截图

1. 双击 `QuickSnip.exe` 启动，程序会在系统托盘待命。
2. 按 **Ctrl + Alt + A** 或单击托盘图标，拖动鼠标框选区域。若快捷键已被占用，右键托盘图标即可更改。
3. 双击框内或按 **Enter** 复制，再按 **Ctrl + V** 粘贴。要保存为 PNG，按 **Ctrl + S**。按 **Esc** 或单击右键可取消截图。

### 精确调整选区

- **起点选偏了**　拖动时按住空格平移整个选区，松开空格继续拉伸。
- **边缘差几个像素**　拖动四边或四角调整大小。方向键每次平移 1 像素，按住 Shift 则每次平移 10 像素。
- **使用多台显示器**　可在任一屏幕上框选，单次截图限于一块屏幕。

随手截不上传截图、不自动存图，也不保存截图历史。复制后的图片由 Windows 剪贴板管理。
