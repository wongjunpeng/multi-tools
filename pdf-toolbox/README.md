# 随手 PDF 工具箱 v1.1

离线整理合同、扫描件、报销材料和项目文档。适用于 Windows 10 / 11 x64，需要 .NET Framework 4.8 或兼容版本。程序未做数字签名。

## 使用

1. 从 [GitHub Releases](https://github.com/wongjunpeng/multi-tools/releases/tag/pdf-toolbox-v1.1) 下载 ZIP，**完整解压**。保留同级的 `engine` 目录，双击 `PdfToolbox.exe`。仅「Word 转 PDF」需要已安装并激活的桌面版 Microsoft Word。无需安装 Python 或其他 PDF 软件。
2. 在左侧选工具。拖入文件或按 `Ctrl + O`。点击 PDF 或图片的文件名或缩略图预览原件，左右方向键翻页，`Esc` 返回。合并和图片转 PDF 支持多选，其余操作每次处理一份文档。
3. 确认右侧设置、名称和保存位置后，点击底部按钮。默认使用首次添加文件的目录，本次运行中沿用所选位置。重名自动加编号，原件不覆盖。点击「清空」只移除列表中的文件。

| 工具 | 操作方法 |
| --- | --- |
| 合并 PDF | 添加至少两份 PDF，用 ↑ 和 ↓ 调整顺序。 |
| 拆分 PDF | 输入每份页数，或选择按页码分组。输入 `1-3; 5,7` 会输出两份文档，分别包含第 1 至 3 页和第 5、7 页。结果放进新文件夹。 |
| 旋转页面 | 选择右转 90°、180° 或左转 90°。输入 `2,4-6` 只转指定页，留空旋转整份。 |
| 提取页面 | 输入 `5-3,1,1` 会依次导出第 5、4、3、1、1 页。 |
| 删除页面 | 填写要移除的页码，至少保留一页。 |
| 压缩 PDF | 先试「无损」。含照片或扫描图的文件可选「均衡」或「更小」，可能损失图片细节。保留现有文字层，未缩小时不生成副本。 |
| 图片转 PDF | JPG、PNG、BMP、GIF、TIFF 每个文件一页。可选 A4 自动横竖版或按图片比例排版，等比居中，可留白边。 |
| Word 转 PDF | 选择一份可信的 DOC 或 DOCX。开始转换时调用本机 Word，以只读方式打开，按打印质量导出整份 PDF。默认沿用原文件名。 |
| PDF 转图片 | 选 PNG 或 JPG，分辨率可选 96、150（默认）、300 dpi。页码留空导出全部，或输入 `3,1-2` 依次导出第 3、1、2 页。下方缩略图每组预览六张。新文件夹中的图片按导出顺序从 001 编号。 |

页码按文件实际顺序从 1 开始，包含封面。支持中文逗号和分号。导出时先在目标目录暂存并核对 PDF 结构和页数，成功后再移至最终位置。文件在本机处理，工具不会将内容上传到服务器。

## 使用边界

- Word 文档不提供内置预览。转换时禁用自动化宏，不显示修订标记。请先在本机确认字体和分页，避免使用受密码保护、依赖外部内容或处于受保护视图的文件。取消会在当前 Word 调用完成后生效。未检测到桌面版 Word 时，其余工具仍可用。
- PDF 转图片使用 Windows PDF 组件，单页输出上限为 4000 万像素，任一边不超过 16384 像素。页面过大时可降低分辨率。PNG 适合文字和线条，JPG 适合照片。导出的图片没有可选择的文字层。
- 请使用未加密、未签名的普通 PDF。检测到加密、签名字段或文件结构警告时停止处理。合并、拆分、提取和删除不处理交互表单，文档级书签、附件、元数据和跨页链接可能丢失。删页不适合用于敏感信息脱密。
- 压缩效果取决于源文件，无法指定最终大小。没有 OCR 功能。预览依赖 Windows PDF 组件，预览失败时可使用本机阅读器核对文件。
- 图片只取首帧，透明区域填白，以高质量 JPEG 写入。单张上限为 8000 万像素，任一边不超过 32768 像素。按图片比例排版采用 96 dpi，超长纸张会缩放。大批量任务建议分批操作。
- 请选择可写、空间充足的目标目录。若提示路径过长，可缩短文件名和目录层级。退出后可删除解压目录卸载。

## 构建和测试

在 Windows x64 上进入本目录。构建脚本复用 .NET Framework 自带的 C# 编译器、WPF、System.Drawing 和系统 WinMetadata，无需安装 Visual Studio 或 Windows SDK。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

首次运行下载 [QPDF 12.4.3 MinGW x64](https://github.com/qpdf/qpdf/releases/download/v12.4.3/qpdf-12.4.3-mingw64.zip) 至 `.deps/qpdf.zip`，也可以提前将该文件放在这个路径。脚本校验 SHA-256 为 `a57bcfb65b55586401a53a70a723c5ab831cbfcd88333ed230e401ba10b885fb`。产物是 `dist/PdfToolbox/` 整个目录。QPDF 采用 Apache-2.0，随附组件的来源及许可见 [licenses/NOTICE.txt](licenses/NOTICE.txt)。

可选测试使用本目录的独立 Python 环境。测试用 ReportLab、python-docx 和 Pillow 创建示例，运行 C# 引擎与 WPF 界面检查，再用 pypdf 和 Pillow 独立复核页序、旋转、图像和文字。需在支持 Windows PDF 预览的桌面会话中运行，样本和截图保存在 `build/samples-*`。未安装桌面版 Word 时跳过两种 Word 格式的实际导出测试。

```powershell
python -m venv .venv
.\.venv\Scripts\python.exe -m pip install -r tests\requirements.txt
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test
```
