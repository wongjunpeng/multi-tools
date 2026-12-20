# multi-tools

个人效率工具箱，收集为办公和日常生活制作的小工具。每个工具都可以独立使用。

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
