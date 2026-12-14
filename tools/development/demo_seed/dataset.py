"""Deterministic, realistic demo dataset: 30 associations and 100 numbered businesses (+ the kept personal accounts)."""
import random
from datetime import date

PASSWORD = "Test@12345"

# ---------------------------------------------------------------- associations (index 1..30)
# (legal name, short name, subdomain, district/address, focus industries, description)
ASSOCIATIONS = [
    ("Hiệp hội Doanh nghiệp Quận Tân Bình", "HHDN Tân Bình", "tanbinh", "Số 112 Cộng Hòa, Phường 4, Quận Tân Bình, TP. Hồ Chí Minh",
     "Kết nối doanh nghiệp sản xuất, thương mại và dịch vụ trên địa bàn Tân Bình; tổ chức xúc tiến thương mại và hỗ trợ pháp lý cho hội viên."),
    ("Hiệp hội Doanh nghiệp Hòa Bình", "HHDN Hòa Bình", "hoabinh", "Số 45 Hòa Bình, Phường Hòa Thạnh, Quận Tân Phú, TP. Hồ Chí Minh",
     "Cộng đồng doanh nghiệp vừa và nhỏ khu vực Tân Phú - Bình Tân, chú trọng bao bì, in ấn, logistics và phân phối."),
    ("Hiệp hội Doanh nghiệp Quận 1", "HHDN Quận 1", "quan1", "Số 26 Lê Thánh Tôn, Phường Bến Nghé, Quận 1, TP. Hồ Chí Minh",
     "Nơi gặp gỡ của doanh nghiệp dịch vụ, tài chính và thương mại tại trung tâm thành phố."),
    ("Hiệp hội Doanh nghiệp Quận 3", "HHDN Quận 3", "quan3", "Số 81 Võ Văn Tần, Phường Võ Thị Sáu, Quận 3, TP. Hồ Chí Minh",
     "Hỗ trợ hội viên phát triển thị trường, chuyển đổi số và đào tạo nguồn nhân lực."),
    ("Hiệp hội Doanh nghiệp Quận 7", "HHDN Quận 7", "quan7", "Số 15 Nguyễn Lương Bằng, Phường Tân Phú, Quận 7, TP. Hồ Chí Minh",
     "Kết nối doanh nghiệp khu Nam Sài Gòn với các khu chế xuất và cảng biển."),
    ("Hiệp hội Doanh nghiệp Quận Bình Thạnh", "HHDN Bình Thạnh", "binhthanh", "Số 208 Xô Viết Nghệ Tĩnh, Phường 21, Quận Bình Thạnh, TP. Hồ Chí Minh",
     "Đồng hành cùng doanh nghiệp thương mại, dịch vụ và khởi nghiệp sáng tạo."),
    ("Hiệp hội Doanh nghiệp Quận Gò Vấp", "HHDN Gò Vấp", "govap", "Số 330 Quang Trung, Phường 10, Quận Gò Vấp, TP. Hồ Chí Minh",
     "Tập hợp doanh nghiệp sản xuất nhỏ, thương mại và dịch vụ tiêu dùng."),
    ("Hiệp hội Doanh nghiệp Quận Phú Nhuận", "HHDN Phú Nhuận", "phunhuan", "Số 95 Phan Đăng Lưu, Phường 7, Quận Phú Nhuận, TP. Hồ Chí Minh",
     "Kết nối doanh nghiệp dịch vụ, ăn uống và bán lẻ."),
    ("Hiệp hội Doanh nghiệp Thành phố Thủ Đức", "HHDN Thủ Đức", "thuduc", "Số 2 Võ Văn Ngân, Phường Bình Thọ, TP. Thủ Đức, TP. Hồ Chí Minh",
     "Kết nối doanh nghiệp công nghệ cao, giáo dục và sản xuất tại TP. Thủ Đức."),
    ("Hiệp hội Doanh nghiệp Quận Bình Tân", "HHDN Bình Tân", "binhtan", "Số 640 Kinh Dương Vương, Phường An Lạc, Quận Bình Tân, TP. Hồ Chí Minh",
     "Đại diện doanh nghiệp sản xuất trong các khu công nghiệp Tân Tạo, Vĩnh Lộc."),
    ("Hiệp hội Doanh nghiệp Huyện Củ Chi", "HHDN Củ Chi", "cuchi", "Số 50 Tỉnh lộ 8, Thị trấn Củ Chi, Huyện Củ Chi, TP. Hồ Chí Minh",
     "Hỗ trợ doanh nghiệp nông nghiệp công nghệ cao và chế biến nông sản."),
    ("Hiệp hội Doanh nghiệp Huyện Hóc Môn", "HHDN Hóc Môn", "hocmon", "Số 12 Lý Thường Kiệt, Thị trấn Hóc Môn, Huyện Hóc Môn, TP. Hồ Chí Minh",
     "Kết nối doanh nghiệp sản xuất, kho vận vùng ven thành phố."),
    ("Hiệp hội Dệt may Thêu đan TP. Hồ Chí Minh", "Hiệp hội Dệt may", "detmay", "Số 39 Nguyễn Đình Chiểu, Phường Đa Kao, Quận 1, TP. Hồ Chí Minh",
     "Kết nối doanh nghiệp dệt, may mặc, thêu đan và phụ liệu ngành may."),
    ("Hiệp hội Chế biến Thực phẩm TP. Hồ Chí Minh", "Hiệp hội Thực phẩm", "thucpham", "Số 72 Nguyễn Thị Minh Khai, Phường 6, Quận 3, TP. Hồ Chí Minh",
     "Đồng hành cùng doanh nghiệp chế biến thực phẩm về an toàn thực phẩm và xuất khẩu."),
    ("Hiệp hội Logistics TP. Hồ Chí Minh", "Hiệp hội Logistics", "logistics", "Số 8 Nguyễn Tất Thành, Phường 12, Quận 4, TP. Hồ Chí Minh",
     "Kết nối doanh nghiệp vận tải, kho bãi, giao nhận và dịch vụ hải quan."),
    ("Hiệp hội Bao bì và In ấn Sài Gòn", "Hiệp hội Bao bì In", "baobi", "Số 155 Lũy Bán Bích, Phường Tân Thới Hòa, Quận Tân Phú, TP. Hồ Chí Minh",
     "Cộng đồng doanh nghiệp bao bì giấy, bao bì nhựa và in ấn công nghiệp."),
    ("Hiệp hội Cơ khí Chế tạo TP. Hồ Chí Minh", "Hiệp hội Cơ khí", "cokhi", "Số 220 Tân Kỳ Tân Quý, Phường Sơn Kỳ, Quận Tân Phú, TP. Hồ Chí Minh",
     "Kết nối doanh nghiệp cơ khí chính xác, chế tạo máy và công nghiệp hỗ trợ."),
    ("Hiệp hội Điện tử và Tự động hóa Sài Gòn", "Hiệp hội Điện tử", "dientu", "Số 60 Trường Sơn, Phường 2, Quận Tân Bình, TP. Hồ Chí Minh",
     "Doanh nghiệp điện, điện tử, thiết bị tự động hóa và giải pháp nhà máy thông minh."),
    ("Hiệp hội Phần mềm và Công nghệ Thông tin TP. Hồ Chí Minh", "Hiệp hội Phần mềm", "phanmem", "Số 123 Trương Định, Phường 9, Quận 3, TP. Hồ Chí Minh",
     "Kết nối doanh nghiệp phần mềm, dịch vụ CNTT và chuyển đổi số."),
    ("Hiệp hội Vật liệu Xây dựng Phía Nam", "Hiệp hội VLXD", "vlxd", "Số 99 Nguyễn Văn Linh, Phường Tân Thuận Tây, Quận 7, TP. Hồ Chí Minh",
     "Doanh nghiệp sản xuất và phân phối xi măng, sắt thép, gạch đá và vật liệu hoàn thiện."),
    ("Hiệp hội Gỗ và Nội thất Bình Dương - Sài Gòn", "Hiệp hội Gỗ Nội thất", "gonoithat", "Số 18 Quốc lộ 13, Phường Hiệp Bình Phước, TP. Thủ Đức, TP. Hồ Chí Minh",
     "Kết nối doanh nghiệp chế biến gỗ, sản xuất nội thất và xuất khẩu."),
    ("Hiệp hội Nhựa và Hóa chất TP. Hồ Chí Minh", "Hiệp hội Nhựa", "nhua", "Số 37 Kinh Dương Vương, Phường 12, Quận 6, TP. Hồ Chí Minh",
     "Doanh nghiệp sản xuất hạt nhựa, sản phẩm nhựa và hóa chất công nghiệp."),
    ("Hiệp hội Cà phê và Nông sản Việt", "Hiệp hội Cà phê", "caphe", "Số 5 Nam Kỳ Khởi Nghĩa, Phường Nguyễn Thái Bình, Quận 1, TP. Hồ Chí Minh",
     "Kết nối doanh nghiệp rang xay, chế biến và xuất khẩu cà phê, nông sản."),
    ("Hiệp hội Du lịch và Lữ hành Sài Gòn", "Hiệp hội Du lịch", "dulich", "Số 77 Đồng Khởi, Phường Bến Nghé, Quận 1, TP. Hồ Chí Minh",
     "Doanh nghiệp lữ hành, khách sạn, nhà hàng và dịch vụ sự kiện."),
    ("Hiệp hội Nữ Doanh nhân TP. Hồ Chí Minh", "Hội Nữ Doanh nhân", "nudoanhnhan", "Số 254 Nguyễn Đình Chiểu, Phường 6, Quận 3, TP. Hồ Chí Minh",
     "Cộng đồng nữ chủ doanh nghiệp chia sẻ kinh nghiệm quản trị và mở rộng hợp tác."),
    ("Hội Doanh nhân Trẻ TP. Hồ Chí Minh", "Hội Doanh nhân Trẻ", "doanhnhantre", "Số 160 Pasteur, Phường Võ Thị Sáu, Quận 3, TP. Hồ Chí Minh",
     "Kết nối doanh nhân trẻ, khởi nghiệp và đổi mới sáng tạo."),
    ("Hiệp hội Xuất nhập khẩu Sài Gòn", "Hiệp hội XNK", "xuatnhapkhau", "Số 31 Hàm Nghi, Phường Nguyễn Thái Bình, Quận 1, TP. Hồ Chí Minh",
     "Hỗ trợ doanh nghiệp về thủ tục xuất nhập khẩu, xúc tiến thị trường nước ngoài."),
    ("Hiệp hội Mỹ phẩm và Hàng tiêu dùng Việt", "Hiệp hội Hàng tiêu dùng", "hangtieudung", "Số 410 Lê Văn Sỹ, Phường 14, Quận 3, TP. Hồ Chí Minh",
     "Doanh nghiệp sản xuất và phân phối mỹ phẩm, hóa mỹ phẩm và hàng tiêu dùng nhanh."),
    ("Hiệp hội Năng lượng Sạch Phía Nam", "Hiệp hội Năng lượng", "nangluong", "Số 14 Phan Xích Long, Phường 3, Quận Phú Nhuận, TP. Hồ Chí Minh",
     "Kết nối doanh nghiệp điện mặt trời, tiết kiệm năng lượng và xử lý môi trường."),
    ("Hiệp hội Y tế và Dược phẩm TP. Hồ Chí Minh", "Hiệp hội Y Dược", "yduoc", "Số 201 Nguyễn Chí Thanh, Phường 12, Quận 5, TP. Hồ Chí Minh",
     "Doanh nghiệp dược phẩm, thiết bị y tế và dịch vụ chăm sóc sức khỏe."),
]
assert len(ASSOCIATIONS) == 30

AA_NAMES = ["Lưu Tiến Anh", "Trần Thị Hòa Bình", "Nguyễn Minh Khang", "Phạm Thu Hà", "Lê Quốc Bảo", "Võ Thị Ngọc Lan", "Đặng Văn Tùng",
            "Bùi Thị Mai", "Hoàng Gia Huy", "Ngô Thanh Tâm", "Trương Văn Lộc", "Đỗ Thị Hạnh", "Huỳnh Văn Phúc", "Phan Thị Kim Oanh",
            "Mai Xuân Trường", "Châu Ngọc Diệp", "Lý Hoàng Nam", "Dương Thị Thanh", "Tạ Minh Đức", "Cao Thị Bích", "Vũ Văn Hải",
            "Lâm Thị Thu", "Kiều Văn Sang", "Hồ Thị Thảo", "Tô Văn Thắng", "Quách Thị Yến", "La Văn Hiếu", "Trịnh Thị Nhung",
            "Đoàn Văn Khoa", "Thái Thị Hồng"]
STAFF_FIRST = ["Nguyễn", "Trần", "Lê", "Phạm", "Hoàng", "Huỳnh", "Phan", "Vũ", "Võ", "Đặng", "Bùi", "Đỗ", "Hồ", "Ngô", "Dương", "Lý"]
STAFF_MIDDLE = ["Văn", "Thị", "Minh", "Ngọc", "Thanh", "Hoàng", "Quốc", "Thu", "Gia", "Hữu", "Kim", "Đức"]
STAFF_LAST = ["An", "Bình", "Châu", "Dũng", "Giang", "Hà", "Hải", "Hiền", "Hùng", "Khánh", "Linh", "Long", "My", "Nam", "Nga",
              "Phong", "Quân", "Quyên", "Sơn", "Tài", "Thảo", "Trang", "Tuấn", "Vy", "Xuân", "Yến", "Duy", "Lộc", "Nhi", "Tín"]

# Staff roles: same five job profiles in every association (code, name, description, permissions)
STAFF_ROLES = [
    ("TRUYEN_THONG", "Truyền thông", "Soạn và đăng tin tức, gửi khảo sát, cập nhật nhận diện thương hiệu.",
     ["COMMUNITY_CONTENT_MANAGE", "COMMUNITY_CONTENT_READ", "COMMUNITY_SURVEY_MANAGE", "COMMUNITY_SURVEY_READ",
      "TENANT_BRANDING_READ", "TENANT_BRANDING_UPDATE", "TENANT_PROFILE_READ"]),
    ("SU_KIEN", "Điều phối sự kiện", "Tạo và vận hành sự kiện, check-in tại cửa, theo dõi danh sách tham dự.",
     ["COMMUNITY_EVENT_MANAGE", "COMMUNITY_EVENT_READ", "COMMUNITY_EVENT_ATTENDANCE_READ", "COMMUNITY_EVENT_CHECKIN",
      "COMMUNITY_CONTENT_READ"]),
    ("BIEU_QUYET", "Thư ký biểu quyết", "Chuẩn bị phiên biểu quyết, khảo sát lấy ý kiến hội viên và công bố kết quả.",
     ["COMMUNITY_VOTING_MANAGE", "COMMUNITY_VOTING_READ", "COMMUNITY_SURVEY_MANAGE", "COMMUNITY_SURVEY_READ", "COMMUNITY_CONTENT_READ"]),
    ("KE_TOAN", "Kế toán - báo cáo", "Theo dõi báo cáo hội viên, báo cáo tài chính, gói nền tảng và hạn mức sử dụng.",
     ["INSIGHTS_REPORT_READ", "INSIGHTS_FINANCIAL_READ", "INSIGHTS_EXPORT", "TENANT_SUBSCRIPTION_READ", "TENANT_USAGE_READ",
      "TENANT_QUOTA_READ"]),
    ("CHAM_SOC", "Chăm sóc hội viên", "Tiếp nhận yêu cầu hỗ trợ, theo dõi nhật ký hoạt động và hỗ trợ check-in.",
     ["TENANT_SUPPORT_READ", "TENANT_SUPPORT_CREATE", "INSIGHTS_REPORT_READ", "INSIGHTS_AUDIT_READ",
      "COMMUNITY_EVENT_READ", "COMMUNITY_EVENT_CHECKIN", "TENANT_PROFILE_READ"]),
]

# Membership packages (price 2,000 VND as requested); allowances per month
PACKAGES = [
    ("CO_BAN", "Hội viên Cơ bản", "Quyền lợi hội viên cơ bản: nhận bản tin, tham gia sự kiện, đăng tối đa 5 nhu cầu mua bán.", "YEARLY", 20, 10, 5, 5),
    ("TIEU_CHUAN", "Hội viên Tiêu chuẩn", "Thêm lượt kết nối và hẹn gặp đối tác, ưu tiên xuất hiện trong gợi ý ghép nối.", "YEARLY", 50, 30, 15, 10),
    ("VANG", "Hội viên Vàng", "Gói đầy đủ cho doanh nghiệp giao thương nhiều: hỏi đáp AI không giới hạn trong hạn mức hiệp hội.", "YEARLY", 100, 60, 30, 20),
    ("THANG", "Hội viên theo tháng", "Gói linh hoạt theo tháng dành cho doanh nghiệp mới tham gia.", "MONTHLY", 10, 5, 3, 3),
]

# ---------------------------------------------------------------- businesses
SURNAMES = ["Nguyễn", "Trần", "Lê", "Phạm", "Hoàng", "Huỳnh", "Phan", "Vũ", "Võ", "Đặng", "Bùi", "Đỗ", "Hồ", "Ngô", "Dương", "Lý",
            "Trương", "Mai", "Lâm", "Đoàn"]
MIDDLE = ["Văn", "Thị", "Minh", "Ngọc", "Thanh", "Hoàng", "Quốc", "Thu", "Gia", "Hữu", "Kim", "Đức", "Anh", "Bảo", "Xuân"]
GIVEN = ["An", "Bảo", "Cường", "Dung", "Đạt", "Giang", "Hà", "Hải", "Hạnh", "Hiếu", "Hòa", "Hùng", "Huy", "Khang", "Khoa", "Lan",
         "Linh", "Long", "Mai", "Minh", "Nam", "Ngân", "Nhân", "Phát", "Phúc", "Quang", "Quyên", "Sơn", "Tâm", "Thảo", "Thành",
         "Thịnh", "Thu", "Trí", "Trung", "Tú", "Tuấn", "Uyên", "Vinh", "Vy"]
STREETS = [("Cộng Hòa", "Phường 13", "Quận Tân Bình"), ("Lũy Bán Bích", "Phường Hòa Thạnh", "Quận Tân Phú"),
           ("Nguyễn Văn Linh", "Phường Tân Phong", "Quận 7"), ("Điện Biên Phủ", "Phường 25", "Quận Bình Thạnh"),
           ("Quang Trung", "Phường 11", "Quận Gò Vấp"), ("Phan Xích Long", "Phường 2", "Quận Phú Nhuận"),
           ("Kinh Dương Vương", "Phường An Lạc", "Quận Bình Tân"), ("Võ Văn Ngân", "Phường Linh Chiểu", "TP. Thủ Đức"),
           ("Nguyễn Thị Minh Khai", "Phường Bến Thành", "Quận 1"), ("Cách Mạng Tháng Tám", "Phường 10", "Quận 3"),
           ("Hùng Vương", "Phường 9", "Quận 5"), ("Hậu Giang", "Phường 11", "Quận 6"), ("Tân Kỳ Tân Quý", "Phường Sơn Kỳ", "Quận Tân Phú"),
           ("Trường Chinh", "Phường Tây Thạnh", "Quận Tân Phú"), ("Lê Văn Việt", "Phường Hiệp Phú", "TP. Thủ Đức"),
           ("Quốc lộ 22", "Xã Tân Thông Hội", "Huyện Củ Chi"), ("Tô Ký", "Xã Đông Thạnh", "Huyện Hóc Môn"),
           ("Huỳnh Tấn Phát", "Phường Tân Thuận Đông", "Quận 7"), ("Phạm Văn Đồng", "Phường Hiệp Bình Chánh", "TP. Thủ Đức"),
           ("Nguyễn Oanh", "Phường 17", "Quận Gò Vấp")]

# Business profiles: (brand, legal form, industry codes, description, offers (SELL), wants (BUY))
# offers / wants: (title, category code, unit code, quantity, price per unit VND, spec)
PROFILES = [
    ("Bao Bì Phương Nam", "TNHH", ["PACKAGING_PRINTING"], "Sản xuất thùng carton 3 lớp, 5 lớp và hộp giấy in offset cho ngành thực phẩm, điện tử.",
     [("Thùng carton 5 lớp in 2 màu", "PACKAGING_CARTON", "DVT-STD-CAI", 20000, 6500, "Kích thước 40x30x30 cm, sóng BC, in flexo 2 màu")],
     [("Giấy kraft cuộn định lượng 150gsm", "PACKAGING_PAPER", "DVT-STD-KG", 15000, 14500, "Khổ 1,4 m, độ ẩm dưới 8%")]),
    ("Giấy Kraft Sài Gòn", "Cổ phần", ["PACKAGING_PRINTING", "MANUFACTURING"], "Sản xuất giấy kraft cuộn và túi giấy kraft cho bán lẻ, chuỗi cà phê.",
     [("Giấy kraft cuộn 150gsm", "PACKAGING_PAPER", "DVT-STD-KG", 30000, 14000, "Khổ 1,2-1,6 m, giao theo cuộn 500 kg"),
      ("Túi giấy kraft quai xoắn", "PACKAGING_PAPER", "DVT-STD-CAI", 50000, 1800, "Kích thước 25x11x32 cm, in logo 1 màu")],
     [("Mực in gốc nước cho bao bì", "CHEMICAL_PLASTIC_CHEMICALS", "DVT-STD-KG", 800, 95000, "Đạt chuẩn tiếp xúc thực phẩm")]),
    ("In Ấn Kỹ Thuật Số Việt Thành", "TNHH", ["PACKAGING_PRINTING", "MARKETING_MEDIA"], "In catalogue, tem nhãn decal, ấn phẩm quảng cáo số lượng nhỏ đến lớn.",
     [("In catalogue 24 trang khổ A4", "PACKAGING_PRINTING", "DVT-STD-CAI", 3000, 18000, "Giấy couche 150gsm, cán màng mờ"),
      ("Tem nhãn decal sản phẩm", "PACKAGING_PRINTING", "DVT-STD-ROLL", 500, 120000, "Decal giấy, cuộn 1.000 tem, bế theo yêu cầu")],
     [("Giấy couche 150gsm", "PACKAGING_PAPER", "DVT-STD-REAM", 400, 950000, "Khổ 65x86 cm")]),
    ("Logistics Đông Nam", "TNHH", ["LOGISTICS"], "Vận tải hàng nội thành và liên tỉnh, kho ngoại quan và khai báo hải quan.",
     [("Vận chuyển container 40 feet Cát Lái - Bình Dương", "LOGISTICS_TRANSPORT", "DVT-STD-TRIP", 60, 4200000, "Bao gồm nâng hạ, giao trong ngày"),
      ("Cho thuê kho lưu trữ hàng khô", "LOGISTICS_WAREHOUSE", "DVT-STD-M2", 2000, 95000, "Kho Tân Phú, có kệ selective, PCCC đầy đủ")],
     [("Pallet nhựa 1200x1000", "CHEMICAL_PLASTIC_PLASTIC", "DVT-STD-CAI", 600, 380000, "Tải tĩnh 4 tấn, dùng cho kho")]),
    ("Vận Tải Hưng Thịnh", "TNHH", ["LOGISTICS"], "Đội xe tải 1,5-15 tấn giao hàng nội thành và các tỉnh miền Tây.",
     [("Xe tải 5 tấn giao hàng nội thành", "LOGISTICS_TRANSPORT", "DVT-STD-TRIP", 120, 1500000, "Có xe nâng tay, giao giờ hành chính")],
     [("Thuê kho trung chuyển gần Quốc lộ 1A", "LOGISTICS_WAREHOUSE", "DVT-STD-M2", 500, 90000, "Thời hạn 12 tháng")]),
    ("Thực Phẩm Sạch Hồng Phát", "TNHH", ["FOOD_PROCESSING"], "Chế biến thực phẩm đông lạnh, chả giò, há cảo cung cấp cho siêu thị và bếp ăn.",
     [("Chả giò rế tôm thịt đông lạnh", "FOOD_PROCESSED", "DVT-STD-KG", 3000, 145000, "Đóng gói 500 g, bảo quản -18°C")],
     [("Khay nhựa PET đựng thực phẩm", "PACKAGING_PLASTIC", "DVT-STD-CAI", 40000, 1200, "Khay 2 ngăn có nắp, an toàn thực phẩm"),
      ("Gạo tấm thơm cho bếp ăn công nghiệp", "FOOD_GRAIN", "DVT-STD-KG", 8000, 13500, "Tấm 2/3, độ ẩm dưới 14%")]),
    ("Gạo Miền Tây Phú Lộc", "Cổ phần", ["FOOD_PROCESSING", "AGRICULTURE_FISHERY"], "Thu mua, xay xát và phân phối gạo thơm, gạo tấm cho bếp ăn công nghiệp.",
     [("Gạo tấm thơm cho bếp ăn công nghiệp", "FOOD_GRAIN", "DVT-STD-KG", 50000, 13000, "Tấm 2/3, bao 25 kg"),
      ("Gạo ST25 đóng túi 5 kg", "FOOD_GRAIN", "DVT-STD-BAG", 4000, 165000, "Gạo vụ mới, bao bì in thương hiệu")],
     [("Bao PP dệt 25 kg in 2 màu", "PACKAGING_PLASTIC", "DVT-STD-CAI", 30000, 3200, "Có lớp tráng PE chống ẩm")]),
    ("Cà Phê Rang Xay Đất Đỏ", "TNHH", ["FOOD_PROCESSING"], "Rang xay cà phê Robusta, Arabica cho quán và chuỗi cửa hàng.",
     [("Cà phê Robusta rang mộc", "FOOD_COFFEE", "DVT-STD-KG", 2000, 210000, "Rang medium, đóng gói van một chiều 1 kg")],
     [("Túi giấy kraft có van đựng cà phê", "PACKAGING_PAPER", "DVT-STD-CAI", 20000, 4200, "Túi đáy bằng 1 kg, có zip"),
      ("Cà phê nhân Robusta loại 1", "FOOD_COFFEE", "DVT-STD-KG", 10000, 120000, "Sàng 18, độ ẩm dưới 12,5%")]),
    ("Nông Sản Xanh Củ Chi", "Hợp tác xã", ["AGRICULTURE_FISHERY"], "Trồng rau thủy canh, rau ăn lá đạt VietGAP cung cấp cho bếp ăn và siêu thị.",
     [("Rau ăn lá VietGAP", "FOOD_FRUIT", "DVT-STD-KG", 6000, 32000, "Giao hằng ngày, đóng gói 500 g")],
     [("Sọt nhựa vận chuyển rau củ", "CHEMICAL_PLASTIC_PLASTIC", "DVT-STD-CAI", 1500, 85000, "Sọt có lỗ thoáng, chồng được")]),
    ("May Mặc Thành Công Việt", "Cổ phần", ["TEXTILE_GARMENT"], "Gia công đồng phục công sở, áo thun quảng cáo, đồng phục nhà máy.",
     [("Đồng phục công nhân vải kaki", "TEXTILE_GARMENT", "DVT-STD-SET", 3000, 260000, "Kaki 65/35, thêu logo"),
      ("Áo thun cổ tròn in logo", "TEXTILE_GARMENT", "DVT-STD-CAI", 5000, 75000, "Cotton 100%, 4 chiều")],
     [("Vải kaki 65/35 khổ 1,6 m", "TEXTILE_FABRIC", "DVT-STD-M", 12000, 48000, "Màu xanh đen, xanh dương, xám")]),
    ("Vải Sợi Tân Tiến", "TNHH", ["TEXTILE_GARMENT", "IMPORT_EXPORT"], "Nhập khẩu và phân phối vải kaki, vải cotton cho xưởng may.",
     [("Vải kaki 65/35 khổ 1,6 m", "TEXTILE_FABRIC", "DVT-STD-M", 50000, 45000, "Hàng có sẵn 6 màu"),
      ("Vải cotton 4 chiều", "TEXTILE_FABRIC", "DVT-STD-KG", 8000, 165000, "Định lượng 220gsm")],
     [("Vận chuyển container 40 feet Cát Lái - Bình Dương", "LOGISTICS_TRANSPORT", "DVT-STD-TRIP", 20, 4500000, "Hàng nhập khẩu, giao kho")]),
    ("Giày Da Sài Gòn Xanh", "TNHH", ["TEXTILE_GARMENT"], "Sản xuất giày da công sở, giày bảo hộ cho nhà máy.",
     [("Giày bảo hộ lao động mũi thép", "TEXTILE_SHOES", "DVT-STD-PAIR", 2000, 420000, "Đế PU chống trượt, size 38-44")],
     [("Da bò thuộc dày 1,8 mm", "TEXTILE_FABRIC", "DVT-STD-M2", 1500, 520000, "Màu đen và nâu")]),
    ("Thép Xây Dựng Nam Việt", "Cổ phần", ["CONSTRUCTION", "WHOLESALE_RETAIL"], "Phân phối thép cuộn, thép thanh vằn cho công trình dân dụng và nhà xưởng.",
     [("Thép thanh vằn D16 CB400", "CONSTRUCTION_STEEL", "DVT-30F0D8F754A94C43B5CE40A24777C5A5", 300, 15200000, "Cây 11,7 m, có chứng chỉ CO-CQ")],
     [("Vận chuyển thép bằng xe 15 tấn", "LOGISTICS_TRANSPORT", "DVT-STD-TRIP", 40, 2800000, "Giao công trình nội thành")]),
    ("Xi Măng Gạch Đá Phước Thành", "TNHH", ["CONSTRUCTION"], "Cung cấp xi măng, gạch không nung, đá xây dựng cho công trình.",
     [("Gạch không nung 4 lỗ", "CONSTRUCTION_BRICKS", "DVT-STD-CAI", 200000, 1450, "Kích thước 8x8x18 cm, mác 75"),
      ("Xi măng PCB40 bao 50 kg", "CONSTRUCTION_CEMENT", "DVT-STD-SACK", 6000, 88000, "Giao tại công trình")],
     [("Pallet gỗ thông 1100x1100", "CONSTRUCTION_FINISHING", "DVT-STD-CAI", 1500, 160000, "Gỗ đã hấp sấy")]),
    ("Nội Thất Gỗ Minh Long", "TNHH", ["FURNITURE_WOOD"], "Thiết kế và sản xuất nội thất văn phòng, nội thất căn hộ từ gỗ công nghiệp.",
     [("Bàn làm việc gỗ MDF chống ẩm", "CONSTRUCTION_FINISHING", "DVT-STD-CAI", 800, 1850000, "Kích thước 1,4x0,7 m, phủ melamine")],
     [("Ván MDF chống ẩm 18 mm", "CONSTRUCTION_FINISHING", "DVT-STD-PANEL", 3000, 420000, "Khổ 1,22x2,44 m")]),
    ("Ván Gỗ Công Nghiệp An Cường Phát", "Cổ phần", ["FURNITURE_WOOD", "MANUFACTURING"], "Sản xuất ván MDF, ván dăm phủ melamine.",
     [("Ván MDF chống ẩm 18 mm", "CONSTRUCTION_FINISHING", "DVT-STD-PANEL", 20000, 395000, "Khổ 1,22x2,44 m, lõi xanh")],
     [("Keo dán gỗ urê formaldehyde", "CHEMICAL_PLASTIC_CHEMICALS", "DVT-STD-KG", 20000, 18500, "Hàm lượng rắn 55%")]),
    ("Nhựa Kỹ Thuật Đại Phong", "TNHH", ["CHEMICAL_PLASTIC", "MANUFACTURING"], "Ép phun linh kiện nhựa kỹ thuật, pallet nhựa, sọt nhựa.",
     [("Pallet nhựa 1200x1000", "CHEMICAL_PLASTIC_PLASTIC", "DVT-STD-CAI", 3000, 360000, "Tải tĩnh 4 tấn, nhựa HDPE nguyên sinh"),
      ("Sọt nhựa vận chuyển rau củ", "CHEMICAL_PLASTIC_PLASTIC", "DVT-STD-CAI", 5000, 78000, "Kích thước 60x40x30 cm")],
     [("Hạt nhựa HDPE nguyên sinh", "CHEMICAL_PLASTIC_RESIN", "DVT-30F0D8F754A94C43B5CE40A24777C5A5", 60, 32000000, "MFI 8, dạng ép phun")]),
    ("Hạt Nhựa Thái Dương", "TNHH", ["CHEMICAL_PLASTIC", "IMPORT_EXPORT"], "Nhập khẩu và phân phối hạt nhựa PP, PE, HDPE.",
     [("Hạt nhựa HDPE nguyên sinh", "CHEMICAL_PLASTIC_RESIN", "DVT-30F0D8F754A94C43B5CE40A24777C5A5", 200, 30500000, "Xuất xứ Thái Lan, bao 25 kg"),
      ("Hạt nhựa PP homo", "CHEMICAL_PLASTIC_RESIN", "DVT-30F0D8F754A94C43B5CE40A24777C5A5", 150, 29000000, "Dùng cho bao dệt, ép phun")],
     [("Dịch vụ khai báo hải quan hàng nhập", "LOGISTICS_CUSTOMS", "DVT-STD-TIMES", 60, 1200000, "Trọn gói tờ khai luồng xanh, vàng")]),
    ("Hóa Chất Công Nghiệp Hoàng Gia", "Cổ phần", ["CHEMICAL_PLASTIC"], "Phân phối hóa chất công nghiệp, hóa chất tẩy rửa cho nhà máy và khách sạn.",
     [("Nước rửa chén công nghiệp", "CHEMICAL_PLASTIC_CLEANING", "DVT-STD-JERRYCAN", 2000, 165000, "Can 20 lít"),
      ("Keo dán gỗ urê formaldehyde", "CHEMICAL_PLASTIC_CHEMICALS", "DVT-STD-KG", 40000, 17800, "Phuy 220 kg")],
     [("Can nhựa HDPE 20 lít", "CHEMICAL_PLASTIC_PLASTIC", "DVT-STD-CAI", 5000, 32000, "Có nắp chống rò")]),
    ("Cơ Khí Chính Xác Tân Phát", "TNHH", ["MECHANICAL"], "Gia công CNC, phay tiện chi tiết máy, khuôn mẫu theo bản vẽ.",
     [("Gia công chi tiết CNC theo bản vẽ", "MECHANICAL_PARTS", "DVT-STD-CAI", 2000, 250000, "Thép S45C, nhôm 6061, dung sai 0,01 mm")],
     [("Thép tấm S45C dày 20 mm", "MECHANICAL_METAL", "DVT-STD-KG", 6000, 28000, "Có chứng chỉ vật liệu")]),
    ("Máy Đóng Gói Việt Nhật", "Cổ phần", ["MECHANICAL", "ELECTRONICS"], "Chế tạo máy đóng gói, máy chiết rót, băng tải cho ngành thực phẩm.",
     [("Máy đóng gói túi tự động", "MECHANICAL_MACHINES", "DVT-STD-CAI", 30, 185000000, "Công suất 40 túi/phút, inox 304"),
      ("Băng tải inox thực phẩm", "MECHANICAL_MACHINES", "DVT-STD-M", 300, 6500000, "Rộng 400 mm, motor giảm tốc")],
     [("Cảm biến quang công nghiệp", "ELECTRONICS_AUTOMATION", "DVT-STD-CAI", 400, 650000, "Ngõ ra PNP, khoảng cách 30 cm")]),
    ("Thiết Bị Tự Động Hóa Sao Mai", "TNHH", ["ELECTRONICS"], "Phân phối PLC, biến tần, cảm biến và tích hợp hệ thống tự động hóa nhà máy.",
     [("Cảm biến quang công nghiệp", "ELECTRONICS_AUTOMATION", "DVT-STD-CAI", 2000, 620000, "Hàng chính hãng, bảo hành 12 tháng"),
      ("Tủ điện điều khiển PLC", "ELECTRONICS_AUTOMATION", "DVT-STD-SET", 40, 45000000, "Thiết kế theo yêu cầu dây chuyền")],
     [("Dây cáp điện CVV 3x2,5", "ELECTRONICS_CABLES", "DVT-STD-M", 10000, 32000, "Cáp đồng, vỏ PVC")]),
    ("Dây Cáp Điện Phú Thọ", "Cổ phần", ["ELECTRONICS", "MANUFACTURING"], "Sản xuất dây cáp điện dân dụng và công nghiệp.",
     [("Dây cáp điện CVV 3x2,5", "ELECTRONICS_CABLES", "DVT-STD-M", 100000, 30500, "Đạt TCVN 5935"),
      ("Cáp điện lực CXV 4x16", "ELECTRONICS_CABLES", "DVT-STD-M", 20000, 245000, "Ruột đồng, cách điện XLPE")],
     [("Đồng thanh nguyên liệu", "MECHANICAL_METAL", "DVT-30F0D8F754A94C43B5CE40A24777C5A5", 40, 235000000, "Đồng 99,9%")]),
    ("Điện Mặt Trời Ánh Dương", "TNHH", ["ENERGY_ENVIRONMENT", "ELECTRONICS"], "Thiết kế, lắp đặt điện mặt trời áp mái cho nhà xưởng và hộ kinh doanh.",
     [("Lắp đặt điện mặt trời áp mái nhà xưởng", "ELECTRONICS_APPLIANCES", "DVT-STD-KWH", 500, 9500000, "Trọn gói theo kWp, bảo hành 10 năm")],
     [("Dây cáp điện CVV 3x2,5", "ELECTRONICS_CABLES", "DVT-STD-M", 5000, 31000, "Cáp đồng, giao công trình")]),
    ("Phần Mềm Quản Lý Kho Smartstock", "Cổ phần", ["IT_SOFTWARE"], "Phát triển phần mềm quản lý kho, bán hàng đa kênh cho doanh nghiệp vừa và nhỏ.",
     [("Phần mềm quản lý kho theo năm", "BUSINESS_SERVICE_SOFTWARE", "DVT-STD-YEAR", 200, 12000000, "Không giới hạn mã hàng, 5 người dùng")],
     [("Dịch vụ kế toán thuế trọn gói", "BUSINESS_SERVICE_ACCOUNTING", "DVT-STD-MONTH", 12, 3500000, "Doanh nghiệp dưới 50 hóa đơn/tháng")]),
    ("Công Nghệ Thiên Minh", "TNHH", ["IT_SOFTWARE"], "Thiết kế website, ứng dụng di động và giải pháp chuyển đổi số.",
     [("Thiết kế website doanh nghiệp", "BUSINESS_SERVICE_SOFTWARE", "DVT-STD-SET", 50, 25000000, "Giao diện chuẩn SEO, quản trị nội dung"),
      ("Bảo trì hệ thống CNTT theo tháng", "BUSINESS_SERVICE_SOFTWARE", "DVT-STD-MONTH", 120, 4500000, "Hỗ trợ tại chỗ trong 4 giờ")],
     [("Chiến dịch quảng cáo mạng xã hội", "BUSINESS_SERVICE_MARKETING", "DVT-STD-MONTH", 6, 15000000, "Fanpage và quảng cáo tìm kiếm")]),
    ("Kế Toán Thuế Minh Bạch", "TNHH", ["ACCOUNTING_LEGAL"], "Dịch vụ kế toán, báo cáo thuế, quyết toán và tư vấn thành lập doanh nghiệp.",
     [("Dịch vụ kế toán thuế trọn gói", "BUSINESS_SERVICE_ACCOUNTING", "DVT-STD-MONTH", 300, 3000000, "Báo cáo thuế, sổ sách, BHXH")],
     [("Phần mềm quản lý kho theo năm", "BUSINESS_SERVICE_SOFTWARE", "DVT-STD-YEAR", 1, 12000000, "Dùng cho khách hàng thương mại")]),
    ("Luật Doanh Nghiệp Việt Tín", "Công ty Luật TNHH", ["ACCOUNTING_LEGAL"], "Tư vấn pháp lý doanh nghiệp, hợp đồng thương mại, sở hữu trí tuệ.",
     [("Tư vấn pháp lý hợp đồng thương mại", "BUSINESS_SERVICE_CONSULTING", "DVT-STD-HOUR", 400, 1200000, "Luật sư có kinh nghiệm thương mại quốc tế")],
     [("In catalogue 24 trang khổ A4", "PACKAGING_PRINTING", "DVT-STD-CAI", 1000, 20000, "Giới thiệu dịch vụ")]),
    ("Truyền Thông Sáng Tạo Lửa Việt", "TNHH", ["MARKETING_MEDIA"], "Quản lý fanpage, chạy quảng cáo, sản xuất video giới thiệu doanh nghiệp.",
     [("Chiến dịch quảng cáo mạng xã hội", "BUSINESS_SERVICE_MARKETING", "DVT-STD-MONTH", 60, 14000000, "Bao gồm nội dung và ngân sách tối thiểu"),
      ("Sản xuất video giới thiệu doanh nghiệp", "BUSINESS_SERVICE_MARKETING", "DVT-STD-SET", 30, 35000000, "Thời lượng 2-3 phút, quay flycam")],
     [("Áo thun cổ tròn in logo", "TEXTILE_GARMENT", "DVT-STD-CAI", 500, 80000, "Đồng phục sự kiện")]),
    ("Khách Sạn Hoa Sen Sài Gòn", "Cổ phần", ["HOSPITALITY_TOURISM"], "Khách sạn 4 sao trung tâm Quận 1, nhận tổ chức hội nghị và tiệc doanh nghiệp.",
     [("Phòng hội nghị 200 khách", "BUSINESS_SERVICE_CONSULTING", "DVT-STD-DAY", 100, 45000000, "Bao gồm âm thanh, máy chiếu, tiệc trà")],
     [("Nước rửa chén công nghiệp", "CHEMICAL_PLASTIC_CLEANING", "DVT-STD-JERRYCAN", 200, 170000, "Can 20 lít, giao hằng tháng"),
      ("Rau ăn lá VietGAP", "FOOD_FRUIT", "DVT-STD-KG", 2000, 33000, "Giao bếp nhà hàng mỗi sáng")]),
    ("Du Lịch Lữ Hành Hành Trang Việt", "TNHH", ["HOSPITALITY_TOURISM"], "Tổ chức tour du lịch, team building và hội nghị khách hàng cho doanh nghiệp.",
     [("Tour team building Vũng Tàu 2 ngày", "BUSINESS_SERVICE_CONSULTING", "DVT-STD-SET", 40, 2200000, "Giá theo khách, đoàn từ 30 người")],
     [("Áo thun cổ tròn in logo", "TEXTILE_GARMENT", "DVT-STD-CAI", 1500, 78000, "Áo đoàn team building")]),
    ("Dược Phẩm An Khang", "Cổ phần", ["HEALTHCARE_PHARMA"], "Phân phối dược phẩm, thực phẩm chức năng và vật tư y tế cho nhà thuốc.",
     [("Khẩu trang y tế 4 lớp", "OTHER_OTHER", "DVT-STD-BOX", 20000, 38000, "Hộp 50 cái, đạt ISO 13485")],
     [("Vận chuyển hàng lạnh nội thành", "LOGISTICS_TRANSPORT", "DVT-STD-TRIP", 200, 900000, "Xe lạnh 2-8°C")]),
    ("Mỹ Phẩm Thiên Nhiên Lam Hà", "TNHH", ["COSMETICS_CONSUMER"], "Sản xuất mỹ phẩm thiên nhiên, dầu gội thảo dược, sữa tắm.",
     [("Dầu gội thảo dược chai 500 ml", "OTHER_OTHER", "DVT-STD-BOTTLE", 10000, 95000, "Bồ kết, hà thủ ô, không paraben")],
     [("Chai nhựa PET 500 ml", "PACKAGING_PLASTIC", "DVT-STD-CAI", 30000, 3800, "Có vòi nhấn")]),
    ("Bao Bì Nhựa Tân Hưng", "TNHH", ["PACKAGING_PRINTING", "CHEMICAL_PLASTIC"], "Sản xuất chai lọ PET, khay nhựa định hình, bao PP dệt.",
     [("Chai nhựa PET 500 ml", "PACKAGING_PLASTIC", "DVT-STD-CAI", 200000, 3500, "Thổi theo khuôn có sẵn hoặc đặt khuôn"),
      ("Khay nhựa PET đựng thực phẩm", "PACKAGING_PLASTIC", "DVT-STD-CAI", 300000, 1100, "Khay 2 ngăn có nắp"),
      ("Bao PP dệt 25 kg in 2 màu", "PACKAGING_PLASTIC", "DVT-STD-CAI", 100000, 3000, "Có lớp tráng PE")],
     [("Hạt nhựa PP homo", "CHEMICAL_PLASTIC_RESIN", "DVT-30F0D8F754A94C43B5CE40A24777C5A5", 30, 29500000, "Giao kho Tân Phú")]),
    ("Đào Tạo Kỹ Năng Nhân Việt", "TNHH", ["EDUCATION_TRAINING", "HR_SERVICES"], "Đào tạo kỹ năng quản lý, bán hàng, an toàn lao động cho doanh nghiệp.",
     [("Khóa đào tạo kỹ năng quản lý cấp trung", "BUSINESS_SERVICE_CONSULTING", "DVT-STD-SET", 30, 28000000, "3 ngày, tối đa 30 học viên")],
     [("Phòng hội nghị 200 khách", "BUSINESS_SERVICE_CONSULTING", "DVT-STD-DAY", 6, 40000000, "Tổ chức hội thảo đào tạo")]),
    ("Nhân Lực Toàn Cầu Á Châu", "TNHH", ["HR_SERVICES"], "Cung ứng lao động thời vụ, tuyển dụng nhân sự cho nhà máy và kho vận.",
     [("Cung ứng lao động thời vụ cho kho", "BUSINESS_SERVICE_CONSULTING", "DVT-STD-MONTH", 100, 8500000, "Giá theo người/tháng")],
     [("Đồng phục công nhân vải kaki", "TEXTILE_GARMENT", "DVT-STD-SET", 400, 250000, "Cấp phát cho lao động thời vụ")]),
    ("Xuất Nhập Khẩu Hưng Phát", "TNHH", ["IMPORT_EXPORT", "WHOLESALE_RETAIL"], "Ủy thác xuất nhập khẩu, khai báo hải quan, tìm nguồn hàng quốc tế.",
     [("Dịch vụ khai báo hải quan hàng nhập", "LOGISTICS_CUSTOMS", "DVT-STD-TIMES", 500, 1100000, "Có chữ ký số, theo dõi luồng"),
      ("Đóng gói và hoàn tất đơn hàng xuất khẩu", "LOGISTICS_FULFILLMENT", "DVT-STD-PALLET", 800, 450000, "Đóng pallet, quấn màng, dán nhãn")],
     [("Thùng carton 5 lớp in 2 màu", "PACKAGING_CARTON", "DVT-STD-CAI", 8000, 7000, "Thùng xuất khẩu chịu lực")]),
    ("Siêu Thị Sỉ Lẻ Phúc An", "Cổ phần", ["WHOLESALE_RETAIL"], "Chuỗi cửa hàng tiện lợi và phân phối sỉ hàng tiêu dùng.",
     [("Phân phối sỉ hàng tiêu dùng nhanh", "OTHER_OTHER", "DVT-STD-CARTON", 3000, 450000, "Giao các cửa hàng tạp hóa nội thành")],
     [("Gạo ST25 đóng túi 5 kg", "FOOD_GRAIN", "DVT-STD-BAG", 1500, 160000, "Nhập theo tháng"),
      ("Dầu gội thảo dược chai 500 ml", "OTHER_OTHER", "DVT-STD-BOTTLE", 2000, 98000, "Bán tại chuỗi cửa hàng")]),
    ("Bất Động Sản Công Nghiệp Long Hậu", "Cổ phần", ["REAL_ESTATE"], "Cho thuê nhà xưởng xây sẵn, kho bãi tại khu công nghiệp phía Nam.",
     [("Cho thuê nhà xưởng xây sẵn", "LOGISTICS_WAREHOUSE", "DVT-STD-M2", 10000, 105000, "Giá theo m²/tháng, có văn phòng")],
     [("Lắp đặt điện mặt trời áp mái nhà xưởng", "ELECTRONICS_APPLIANCES", "DVT-STD-KWH", 300, 9200000, "Lắp cho nhà xưởng cho thuê")]),
    ("Tài Chính Bảo Hiểm Phú Gia", "Cổ phần", ["FINANCE_BANKING"], "Đại lý bảo hiểm tài sản, bảo hiểm hàng hóa và tư vấn tài chính doanh nghiệp.",
     [("Bảo hiểm hàng hóa vận chuyển nội địa", "BUSINESS_SERVICE_CONSULTING", "DVT-STD-YEAR", 100, 18000000, "Phí theo giá trị hàng hóa")],
     [("Thiết kế website doanh nghiệp", "BUSINESS_SERVICE_SOFTWARE", "DVT-STD-SET", 1, 30000000, "Có cổng tư vấn trực tuyến")]),
    ("Môi Trường Xanh Đông Á", "TNHH", ["ENERGY_ENVIRONMENT"], "Thu gom, xử lý chất thải công nghiệp và tư vấn hồ sơ môi trường.",
     [("Thu gom chất thải công nghiệp", "BUSINESS_SERVICE_CONSULTING", "DVT-30F0D8F754A94C43B5CE40A24777C5A5", 500, 2500000, "Có giấy phép xử lý chất thải")],
     [("Xe tải 5 tấn giao hàng nội thành", "LOGISTICS_TRANSPORT", "DVT-STD-TRIP", 60, 1600000, "Chở chất thải đã đóng gói")]),
]
LEGAL_PREFIX = {"TNHH": "Công ty TNHH", "Cổ phần": "Công ty Cổ phần", "Hợp tác xã": "Hợp tác xã", "Công ty Luật TNHH": "Công ty Luật TNHH"}


def _tax_ids(seed=77, count=120):
    """Tax IDs the authority could issue: the 10th digit checks the first nine (weights 31..3, 10 - sum mod 11)."""
    rng, seen = random.Random(seed), []
    while len(seen) < count:
        body = "03" + f"{rng.randint(0, 9999999):07d}"
        check = 10 - sum(w * int(d) for w, d in zip((31, 29, 23, 19, 17, 13, 7, 5, 3), body)) % 11
        t = body + str(check)
        if check < 10 and t not in seen:
            seen.append(t)
    return seen


TAX_IDS = _tax_ids()
ASSOCIATION_TAX_IDS = _tax_ids(seed=1307, count=100)  # one per association, unique among associations


def _name(rng):
    return f"{rng.choice(SURNAMES)} {rng.choice(MIDDLE)} {rng.choice(GIVEN)}"


def business(n):
    """Business number n (1..100): account + company + posts. Deterministic."""
    rng = random.Random(1000 + n)
    prof = PROFILES[(n - 1) % len(PROFILES)]
    round_ = (n - 1) // len(PROFILES)
    brand, form, industries, desc, offers, wants = prof
    suffix = ""
    if round_:
        for s in [[" Gia Định", " Đại Việt"], [" Phương Đông", " Toàn Cầu"]][round_ - 1]:
            if not any(w in brand.split() for w in s.split()):
                suffix = s
                break
    display = brand + suffix
    legal = f"{LEGAL_PREFIX[form]} {display}"
    owner = _name(rng)
    street = rng.choice(STREETS)
    address = f"Số {rng.randint(5, 480)} {street[0]}, {street[1]}, {street[2]}, TP. Hồ Chí Minh"
    tax = TAX_IDS[n - 1]
    phone = rng.choice(["090", "091", "093", "097", "098", "070", "077", "079", "083", "085", "036", "038"]) + f"{rng.randint(0, 9999999):07d}"
    return {
        "n": n, "email": f"b{n}@gmail.com", "owner": owner, "phone": phone, "display": display, "legal": legal, "tax": tax,
        "address": address, "founded": date(2008 + (n * 3) % 15, 1 + n % 12, 1 + (n * 5) % 27), "industries": industries,
        "description": f"{desc} Trụ sở tại {street[2]}, TP. Hồ Chí Minh; phục vụ khách hàng doanh nghiệp trên toàn quốc.",
        "offers": offers, "wants": wants,
    }


# b101-b105: the five businesses that were personal accounts in the source database (same companies, numbered e-mails).
PERSONAL = [
    ("Thương mại Dịch vụ Minh Phát", "TNHH", ["WHOLESALE_RETAIL"], "Phân phối sỉ hàng tiêu dùng, văn phòng phẩm và thiết bị gia dụng cho cửa hàng bán lẻ.",
     [("Văn phòng phẩm cho doanh nghiệp", "OTHER_OTHER", "DVT-STD-CARTON", 800, 650000, "Giấy A4, bút, bìa hồ sơ; giao trong ngày tại nội thành")],
     [("Thùng carton 5 lớp in 2 màu", "PACKAGING_CARTON", "DVT-STD-CAI", 5000, 6800, "Thùng đóng hàng phân phối")]),
    ("Thương mại An Việt", "TNHH", ["IMPORT_EXPORT"], "Ủy thác xuất nhập khẩu, tìm nguồn hàng nguyên liệu và hàng tiêu dùng từ châu Á.",
     [("Dịch vụ ủy thác nhập khẩu hàng tiêu dùng", "LOGISTICS_CUSTOMS", "DVT-STD-TIMES", 120, 2500000, "Trọn gói thủ tục, kiểm tra chuyên ngành")],
     [("Vận chuyển container 40 feet Cát Lái - Bình Dương", "LOGISTICS_TRANSPORT", "DVT-STD-TRIP", 30, 4300000, "Hàng nhập, giao kho khách")]),
    ("Giải pháp Bao bì Tân Phước", "TNHH", ["PACKAGING_PRINTING"], "Cung cấp giải pháp bao bì giấy, hộp carton in offset cho doanh nghiệp thực phẩm và mỹ phẩm.",
     [("Hộp carton in offset đựng thiết bị", "PACKAGING_CARTON", "DVT-STD-CAI", 10000, 8200, "Kích thước theo yêu cầu, có lớp chống ẩm")],
     [("Phần mềm quản lý kho theo năm", "BUSINESS_SERVICE_SOFTWARE", "DVT-STD-YEAR", 1, 12000000, "Quản lý đơn hàng cho xưởng in")]),
    ("Nông sản Hòa Lợi", "Cổ phần", ["AGRICULTURE_FISHERY"], "Thu mua, sơ chế và phân phối nông sản sạch từ các hợp tác xã miền Tây.",
     [("Trái cây sấy dẻo đóng túi", "FOOD_FRUIT", "DVT-STD-KG", 3000, 180000, "Xoài, mít sấy dẻo, túi 500 g")],
     [("Túi giấy kraft có van đựng cà phê", "PACKAGING_PAPER", "DVT-STD-CAI", 10000, 4300, "Đựng nông sản sấy")]),
    ("Công nghệ Số Biz Việt", "TNHH", ["IT_SOFTWARE"], "Phát triển phần mềm quản trị doanh nghiệp và nền tảng kết nối giao thương B2B.",
     [("Phần mềm quản lý bán hàng đa kênh", "BUSINESS_SERVICE_SOFTWARE", "DVT-STD-YEAR", 100, 15000000, "Đồng bộ sàn thương mại điện tử, 10 người dùng")],
     [("Hộp carton in offset đựng thiết bị", "PACKAGING_CARTON", "DVT-STD-CAI", 2000, 8500, "30x22x8 cm, có lớp chống ẩm")]),
]


def business_any(n):
    """b1..b100 from the generated profiles, b101..b105 from PERSONAL."""
    if n <= 100:
        return business(n)
    brand, form, industries, desc, offers, wants = PERSONAL[n - 101]
    rng = random.Random(7000 + n)
    street = rng.choice(STREETS)
    return {"n": n, "email": f"b{n}@gmail.com", "owner": ["Lưu Tấn Anh", "Tống Giang", "Lưu Thanh Phước", "Hoàng Minh Lợi", "Lưu Tiến Anh"][n - 101],
            "phone": rng.choice(["090", "091", "093", "097"]) + f"{rng.randint(0, 9999999):07d}", "display": brand,
            "legal": f"{LEGAL_PREFIX[form]} {brand}", "tax": TAX_IDS[100 + n - 101],
            "address": f"Số {rng.randint(5, 480)} {street[0]}, {street[1]}, {street[2]}, TP. Hồ Chí Minh",
            "founded": date(2012 + n - 101, 3, 10), "industries": industries,
            "description": desc + " Trụ sở tại TP. Hồ Chí Minh, phục vụ khách hàng doanh nghiệp trên toàn quốc.", "offers": offers, "wants": wants}


BUSINESS_NUMBERS = list(range(1, 106))


def staff_name(assoc_index, k):
    rng = random.Random(5000 + assoc_index * 10 + k)
    return f"{rng.choice(STAFF_FIRST)} {rng.choice(STAFF_MIDDLE)} {rng.choice(STAFF_LAST)}"


def assoc_phone(i):
    return f"028{(38000000 + i * 104729) % 100000000:08d}"[:11]


def assoc_phone(i):  # 10 digits starting with 0 (platform rule)
    rng = random.Random(9000 + i)
    return rng.choice(["090", "091", "093", "094", "096", "097", "098"]) + f"{rng.randint(0, 9999999):07d}"
