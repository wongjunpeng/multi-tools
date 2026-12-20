"""Generate synthetic test documents, then independently read the tool's outputs."""
from pathlib import Path
import sys

from PIL import Image, ImageDraw
from pypdf import PdfReader, PdfWriter
from reportlab.pdfgen import canvas

root = Path(sys.argv[2])
names = ["01 项目方案", "02 预算明细", "03 实施计划", "04 设计附录"]


def create():
    root.mkdir()
    for k, name in enumerate(names):
        c = canvas.Canvas(str(root / (name + ".pdf")), pagesize=(450, 600), pageCompression=0)
        for page in range([5, 3, 4, 2][k]):
            c.setFillColor(["#0A716C", "#E99A52", "#4560A3", "#9C5C69"][k])
            c.rect(0, 0, 450, 600, stroke=0, fill=1)
            c.setFillColorRGB(1, 1, 1)
            c.setStrokeColorRGB(1, 1, 1)
            c.setFont("Helvetica-Bold", 22)
            c.drawString(28, 535, "PROJECT   /   STUDIO")
            c.setFont("Helvetica-Bold", 61)
            c.drawString(25, 440, ["Proposal", "Budget", "Timeline", "Design"][k])
            c.setFont("Helvetica", 18)
            c.drawString(29, 394, f"PAGE-{k+1}-{page+1}")
            c.saveState()
            c.translate(257, 62)
            c.rotate(12 + k * 15)
            for i in range(28):
                c.rotate(5)
                c.setLineWidth(3)
                c.rect(-175, -35, 350, 145)
            c.restoreState()
            c.showPage()
        c.save()
    image = Image.new("RGB", (1000, 700), "#165A70")
    draw = ImageDraw.Draw(image)
    for i in range(500):
        draw.ellipse((i, i//2, 999-i, 699-i//2), fill=(i % 255, 160, 140))
    image.save(root / "横版.jpg", quality=98)
    image = Image.new("RGBA", (400, 700), (0, 0, 0, 0))
    ImageDraw.Draw(image).rectangle((20, 20, 380, 500), fill="orange")
    image.save(root / "竖版.png")
    writer = PdfWriter()
    writer.add_blank_page(width=400, height=500)
    writer.encrypt("test")
    writer.write(root / "locked.pdf")
    c = canvas.Canvas(str(root / "form.pdf"))
    c.acroForm.textfield(name="Office", x=60, y=140)
    c.showPage()
    c.save()


def verify():
    def pdf(name):
        return PdfReader(root / (name + ".pdf"), strict=True).pages

    def labels(name):
        return [next(line for line in p.extract_text().splitlines() if line.startswith("PAGE-")) for p in pdf(name)]

    a, b = labels(names[0]), labels(names[1])
    assert labels("合并") == b + a
    assert labels("合并 (2)") == b + a
    assert labels("提取") == [a[i] for i in [4, 3, 2, 0, 0]]
    assert labels("删除") == a[::2]
    assert [p.rotation % 360 for p in pdf("旋转")] == [0, 270, 270, 0, 0]
    assert [p.rotation % 360 for p in pdf("整份")] == [90]*5
    for i in range(3):
        assert labels(f"拆分/拆分_{i+1:03d}") == a[i*2:i*2+2]
    assert labels("分组/分组_001") == a[:3]
    assert labels("分组/分组_002") == [a[4], a[1]]
    assert labels("无损") == a
    assert not (root / "重复压缩.pdf").exists()
    for name, orig in [("无损", names[0]), ("均衡", "图片"), ("更小", "图片")]:
        orig_bytes, new_bytes = [(root / (n+".pdf")).stat().st_size for n in (orig, name)]
        assert 0 < new_bytes < orig_bytes, name
        print(name, orig_bytes, new_bytes)
    for name in ["图片", "原图", "均衡", "更小"]:
        x, y = pdf(name)
        assert x.mediabox.width > x.mediabox.height
        assert y.mediabox.width < y.mediabox.height
        assert len(x.images) == len(y.images) == 1
        assert y.images[0].image.getpixel((0, 0)) == (255, 255, 255)
    assert pdf("原图")[0].mediabox.width == 750
    assert abs(float(pdf("图片")[0].mediabox.width) - 841.89) < 0.01
    assert not list(root.glob(".pdfbox-*"))
    print("Independent PDF checks passed.")


if __name__ == "__main__":
    {"create": create, "verify": verify}[sys.argv[1]]()
