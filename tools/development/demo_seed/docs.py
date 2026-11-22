"""Plain document images (PNG) for fictitious companies and associations: no emblem, seal or card replica."""
import io
import random

from PIL import Image, ImageDraw, ImageFont

F = r"C:\Windows\Fonts"
REG = ImageFont.truetype(F + r"\times.ttf", 26)
BOLD = ImageFont.truetype(F + r"\timesbd.ttf", 28)
TITLE = ImageFont.truetype(F + r"\timesbd.ttf", 36)
SMALL = ImageFont.truetype(F + r"\timesi.ttf", 22)


def _page(lines, title, subtitle=None, w=1240, h=1000):
    img = Image.new("RGB", (w, h), (252, 251, 247))
    d = ImageDraw.Draw(img)
    d.rectangle([40, 40, w - 40, h - 40], outline=(60, 60, 60), width=3)
    y = 110
    for text, font in ((title, TITLE), (subtitle, SMALL)):
        if text:
            tw = d.textlength(text, font=font)
            d.text(((w - tw) / 2, y), text, font=font, fill=(20, 20, 20))
            y += 60
    y += 40
    for label, value in lines:
        if label is None:
            y += 20
            continue
        d.text((110, y), label, font=BOLD, fill=(20, 20, 20))
        x = 110 + d.textlength(label, font=BOLD) + 12
        words, line = str(value).split(), ""
        for word in words:
            trial = (line + " " + word).strip()
            if x + d.textlength(trial, font=REG) > w - 110:
                d.text((x, y), line, font=REG, fill=(30, 30, 30))
                y += 40
                x, line = 150, word
            else:
                line = trial
        d.text((x, y), line, font=REG, fill=(30, 30, 30))
        y += 50
    buf = io.BytesIO()
    img.save(buf, "PNG", optimize=True)
    return buf.getvalue()


def business_certificate(b):
    rng = random.Random(b["tax"])
    capital = rng.choice([2, 3, 5, 8, 10, 15, 20, 30, 50]) * 1_000_000_000
    return _page([
        ("Mã số doanh nghiệp:", b["tax"]),
        ("Đăng ký lần đầu:", b["founded"].strftime("%d/%m/%Y")),
        (None, None),
        ("1. Tên công ty viết bằng tiếng Việt:", b["legal"].upper()),
        ("Tên công ty viết tắt:", b["display"]),
        ("2. Địa chỉ trụ sở chính:", b["address"]),
        ("Điện thoại:", b["phone"]),
        ("3. Vốn điều lệ:", f"{capital:,.0f} đồng".replace(",", ".")),
        ("4. Người đại diện theo pháp luật:", b["owner"]),
        ("Chức danh:", "Giám đốc"),
    ], "GIẤY CHỨNG NHẬN ĐĂNG KÝ DOANH NGHIỆP", "Bản sao hồ sơ doanh nghiệp")


def representative_id(name, seed, address, role="Người đại diện theo pháp luật"):
    rng = random.Random(seed)
    number = "079" + f"{rng.randint(0, 999999999):09d}"
    dob = f"{rng.randint(1, 28):02d}/{rng.randint(1, 12):02d}/{rng.randint(1965, 1992)}"
    return _page([
        ("Họ và tên:", name.upper()),
        ("Số định danh cá nhân:", number),
        ("Ngày sinh:", dob),
        ("Quốc tịch:", "Việt Nam"),
        ("Nơi thường trú:", address),
        (None, None),
        ("Vai trò trong hồ sơ:", role),
    ], "THÔNG TIN CĂN CƯỚC CÔNG DÂN", "Bản chụp hai mặt kèm hồ sơ")


def association_decision(legal_name, address, president, seed):
    rng = random.Random(seed)
    no = f"{rng.randint(100, 4999)}/QĐ-UBND"
    year = rng.randint(2005, 2019)
    return _page([
        ("Số quyết định:", no),
        ("Năm ban hành:", str(year)),
        ("Tên hiệp hội:", legal_name),
        ("Trụ sở:", address),
        ("Chủ tịch hiệp hội:", president),
        ("Phạm vi hoạt động:", "Thành phố Hồ Chí Minh"),
    ], "QUYẾT ĐỊNH CHO PHÉP THÀNH LẬP HIỆP HỘI", "Bản sao hồ sơ pháp lý")
