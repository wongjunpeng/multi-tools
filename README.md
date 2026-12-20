# multi-tools

个人效率工具箱，收集为办公和日常生活制作的小工具。每个工具都可以独立使用。

**[随手贴](#随手贴-v10)** 把图片或文字置顶参考　·　**[随手截](#随手截-v10)** 框选屏幕区域并复制或保存

## 随手贴 v1.0

在报销单旁贴一张车票，再把聊天里的项目编号贴成便签。切换窗口时，两份资料仍留在眼前，可以边看边填。每张贴图都能独立移动、缩放、调节不透明度或收起。

**[直接下载 QuickPin.exe（Windows x64，62 KB）](https://github.com/wongjunpeng/multi-tools/releases/download/quick-pin-v1.0/QuickPin.exe)** · [发布说明与 SHA-256 校验值](https://github.com/wongjunpeng/multi-tools/releases/tag/quick-pin-v1.0) · [使用与构建说明](quick-pin/README.md)

适用于 Windows 10 / 11 x64，需要 .NET Framework 4.8 或兼容版本。免安装，EXE 未做数字签名。

![随手贴的图片操作条、车票贴图和黄色文字贴悬浮在示例差旅报销单上](docs/images/quick-pin-v1.0.png)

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
